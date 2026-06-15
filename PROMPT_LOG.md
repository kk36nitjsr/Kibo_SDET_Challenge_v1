# PROMPT_LOG.md — AI Usage Log

This file documents every significant AI interaction during the Kibo SDET Assessment,
per Task 5 requirements. Entries span Tasks 1–6, showing prompts, which tool was used,
and what was kept, modified, or rejected.

---

## Prompt 1 — Task 1 (Platform Shift): Anti-pattern identification

**Tool:** Claude (claude.ai)

**Prompt:**
> "Review this C# test class and list every anti-pattern related to HttpClient usage,
> URL hardcoding, test isolation, and CI/CD readiness. Be specific about which lines
> are problematic and why."
> [pasted OrderTests.cs]

**Outcome:**
Claude identified 5 of the 6 anti-patterns:
- `new HttpClient()` per test (no disposal, no reuse)
- Hardcoded base URL copy-pasted 4 times
- `x-kibo-tenant` header logic duplicated
- Raw inline JSON strings instead of typed builders
- `Thread.Sleep(6000)` (brittle/slow)

It missed: the use of `Assert.Contains("Pending", rawBody)` — string matching on
raw JSON is fragile and breaks if a field value elsewhere in the JSON contains "Pending".
Added that to the refactoring checklist manually.

**What I kept:** The full anti-pattern list as a refactoring checklist.
**What I added:** The raw JSON assertion fragility (item 6), and the IClassFixture
pattern suggestion (Claude mentioned it but I had to specify it explicitly in a follow-up).

---

## Prompt 2 — Task 1 (Platform Shift): KiboApiClient scaffold

**Tool:** Claude (claude.ai)

**Prompt:**
> "Generate a C# class called KiboApiClient for .NET 10 that wraps HttpClient.
> Requirements:
> - Base URL from KIBO_BASE_URL env var with fallback to http://localhost:5000
> - x-kibo-tenant header set once in the constructor, not per-request
> - PostAsync<T> and GetAsync<T> that return a typed wrapper (status code + deserialized body)
> - IDisposable implementation
> - All constructor params optional so xUnit IClassFixture can instantiate it"

**Outcome:**
Claude produced a clean skeleton covering all requirements. Three things I changed:
1. Added a `PropertyNamingPolicy = JsonNamingPolicy.CamelCase` option to the serializer
   so PascalCase C# property names serialize to camelCase JSON matching the API spec.
2. Wrapped the `JsonSerializer.Deserialize<T>` call in a try/catch for `JsonException`
   because 401 and 404 responses return non-JSON bodies and the generated code would throw.
3. Added `CreateOrderAsync<T>` and `GetOrderAsync<T>` as semantic convenience methods
   on top of the raw `PostAsync`/`GetAsync` — Claude omitted these and the test code
   read like implementation plumbing rather than test intent.

---

## Prompt 3 — Task 2 (Builder): OrderBuilder scaffold

**Tool:** Claude (claude.ai)

**Prompt:**
> "Generate a fluent builder for an OrderRequest class in C# with:
> - WithCustomerEmail(string)
> - WithItems(int count) — generates random line items
> - WithLineItems(params LineItem[]) — for specific items
> - WithNoLineItems() — for the empty-items edge case test
> - Build() returning a typed OrderRequest DTO
> Also generate a LineItemBuilder with Random() factory method.
> Include separate OrderRequest (for POST body) and OrderResponse (for GET response) DTOs
> rather than reusing the API's internal models."

**Outcome:**
Claude generated a solid builder matching the spec. Two adjustments I made:
1. The generated `WithItems()` used `new Random()` inside a lambda called per-item,
   producing identical random values on fast CPUs (same seed within the same millisecond).
   Changed to a single `var rnd = new System.Random()` instance created once per call.
2. The generated `Build()` method checked `_lineItems.Count > 0` and added a default
   item if false — but this meant `WithNoLineItems()` (which sets count to 0) would
   silently add an item anyway, breaking the empty-items edge case test. Fixed with the
   `_forceEmptyItems` flag.

---

## Prompt 4 — Task 4 (Edge Cases): Identify blind spots

**Tool:** Claude (claude.ai)

**Prompt:**
> "Given this API: POST /v1/orders (requires x-kibo-tenant header, accepts customerEmail
> and lineItems[]) and GET /v1/orders/{id}. Identify 5 destructive or edge-case test
> scenarios that the basic happy-path tests miss. For each, explain the risk if the
> API doesn't handle it and what HTTP status code the API SHOULD return."

**Outcome:**
Claude suggested 8 scenarios. I selected 5 with the highest risk/likelihood ratio:
1. SQL injection in x-kibo-tenant (selected — header injection is a top OWASP concern)
2. Negative unitPrice (selected — financial data corruption)
3. Extremely long customerEmail (selected — potential DB truncation / DoS)
4. Empty lineItems array (selected — semantic validation gap)
5. Unicode email address (selected — charset-related 500 risk)

**What I rejected:**
- "Missing customerEmail field" — the ASP.NET model binder returns 400 automatically for
  missing required properties; not interesting to test explicitly.
- "Duplicate order submission (idempotency)" — the API has no deduplication logic per spec,
  so duplicate orders returning 201 is correct behavior, not a bug.
- "Oversized payload (>10MB JSON)" — relevant for production APIs but outside the scope
  of a mock API running on localhost.

---

## Prompt 5 — Task 3 (Polling): Poller utility design

**Tool:** Claude (claude.ai)

**Prompt:**
> "Generate a generic C# async polling utility called Poller with a static WaitUntilAsync<T>
> method. It should:
> - Take Func<Task<T>> action and Func<T, bool> condition
> - Poll at a configurable interval (default 500ms) until condition is true or timeout expires
> - Return immediately when condition is met
> - On timeout, throw TimeoutException with the last observed result in the message
> - Swallow transient exceptions and include the last exception in the timeout message
> - Support CancellationToken"

**Outcome:**
Claude produced a correct implementation. One change I made:
The generated timeout check was `while (DateTime.UtcNow - start < timeout)` using
elapsed time since start, which can drift on CPU-bound machines. Changed to
`var deadline = DateTime.UtcNow + pollTimeout` computed once, then `while (DateTime.UtcNow < deadline)`
which is simpler and avoids the double subtraction on every loop iteration.

**What I kept as-is:** The exception-swallowing pattern with `lastException` tracking,
the `Task.Delay` for the interval, and the CancellationToken passthrough to `Task.Delay`.

---

## Prompt 6 — Task 6 (Observability): DelegatingHandler vs Stopwatch approach

**Tool:** Claude (claude.ai)

**Prompt:**
> "For a test framework's HttpClient wrapper, compare two approaches for capturing
> request/response logs and timing: (A) HttpMessageHandler / DelegatingHandler middleware,
> vs (B) manual Stopwatch + StringBuilder in a private SendAsync method.
> Which is better for a test SDK that is NOT used in production?"

**Outcome:**
Claude's recommendation was the DelegatingHandler approach for separation of concerns,
since it plugs into the HttpClient pipeline cleanly. However, for a test-only SDK,
the Stopwatch approach was recommended as simpler and avoids the complexity of registering
custom handlers, especially when the HttpClient is optionally injected (for unit testing
the client itself). I went with option B (Stopwatch in SendAsync) because:
- The test SDK has no production usage where pipeline separation matters
- Option B keeps all observability logic readable in one method
- The injected-HttpClient escape hatch (for unit testing KiboApiClient) works without
  any handler chain setup

---

## Prompt 7 — Task 1 (Platform Shift): BaseApiClient extraction + ClientConfig

**Tool:** Claude (claude.ai)

**Prompt:**
> "Extract all shared logic into the Kibo.TestingFramework project:
> - Create a base API client class that manages HttpClient lifecycle, base URL configuration,
>   default headers, and JSON serialization/deserialization.
> - Make the base URL configurable via environment variable, config file, or constructor parameter.
> - Keep KiboApiClient as a concrete subclass that adds Kibo-specific concerns only."

**Outcome:**
Claude proposed an abstract `BaseApiClient` with `SendAsync<T>` handling the full pipeline
(timing, optional logging, optional correlation ID, deserialization) and a `ClientConfig` class
reading `appsettings.test.json`. Two things I changed:

1. Claude placed `ApiResponse<T>` inside `KiboApiClient.cs`. Moved it to `BaseApiClient.cs`
   because any future subclass would need to reference it — keeping it in the subclass creates
   an upward dependency in the hierarchy.
2. Claude added `x-kibo-tenant` via `AddDefaultHeader` (unconditional). Rejected because
   the 401 test must POST *without* the tenant header. The per-request `includeTenant` flag
   in `KiboApiClient.PostAsync` was retained so opt-out stays explicit at the call site.

**What I kept as-is:** The three-tier URL resolution order (constructor → env var → config file →
hardcoded fallback), the `_enableLogging` / `_enableCorrelation` env-var overrides, and the
`ClientConfig` double-checked singleton pattern.

---

## Prompt 8 — Task 1 (Platform Shift): Test refactoring

**Tool:** Claude (claude.ai)

**Prompt:**
> "Refactor the legacy tests to use the new framework. The tests should be concise, readable,
> and free of duplication. Remove all inline HttpClient creation, hardcoded URLs, and
> copy-pasted header logic. Use IClassFixture for shared setup and the OrderBuilder for
> all test data creation."

**Outcome:**
Claude produced a clean `OrderTests.cs` with `IClassFixture<KiboApiClient>`. Two gaps it
introduced that I caught and fixed:

1. `OrderEdgeCaseTests` and `OrderPerformanceTests` still created `new KiboApiClient()` per
   test method, reintroducing the anti-pattern. Fixed by adding `IClassFixture<KiboApiClient>`
   to `OrderEdgeCaseTests` and an `ObservabilityFixture : KiboApiClient` subclass for
   `OrderPerformanceTests` (which needs `enableLogging: true, enableCorrelation: true`).
2. Two tests set a specific customer email that the test body never asserted on, creating
   misleading noise. Replaced with `new OrderBuilder().Build()` so only assertion-relevant
   data appears in the test.

**What I rejected:** Claude suggested extracting a shared `CreateValidOrder()` helper method
in a base test class. Rejected — the builder already makes each call a single line, so a
helper would add indirection without reducing duplication.

---

## Prompt 9 — Task 1/2/3/6: DRY + readability evaluation

**Tool:** Claude (claude.ai)

**Prompt:**
> "Evaluate all of the following in this project:
> - DRY principle applied effectively
> - Configuration is externalized (not hardcoded)
> - Client lifecycle is properly managed
> - Tests are readable and self-documenting"

**Outcome:**
Claude confirmed three of four criteria were fully met and identified two genuine gaps:

1. **DRY gap** — `KiboApiClient.PostAsync` and `GetAsync` both contained identical
   `if (includeTenant) request.Headers.TryAddWithoutValidation("x-kibo-tenant", _tenantId)`
   blocks. Fixed by extracting to `private void ApplyTenantHeader(HttpRequestMessage, bool)`.
2. **Readability gap** — irrelevant `.WithCustomerEmail(...)` calls in two tests that never
   asserted on the email value. Cleaned up per Prompt 8 outcome.

**What I kept:** All other findings (config externalized via `ClientConfig` + env vars,
lifecycle managed via `IClassFixture` + `IDisposable`, tests readable with named parameters
on `Poller.WaitUntilAsync`).

---

## Prompt 10 — Task 3 (Polling): Thread.Sleep replacement verification

**Tool:** Claude (claude.ai)

**Prompt:**
> "Verify that Thread.Sleep(6000) has been replaced with Poller.WaitUntilAsync in all test
> files and that no Thread.Sleep remains in any test body. Confirm the Poller implementation
> satisfies: configurable interval (default 500ms), configurable timeout (default 15s),
> immediate return on condition met, clear TimeoutException with last observed state, and
> generic Func<Task<T>> / Func<T, bool> signature."

**Outcome:**
All five requirements confirmed present. No `Thread.Sleep` in any test body. One cleanup
applied: the outer `Poller.cs` carried a large block comment header and inline `// CHANGE:`/
`// WHY:` process-history annotations from the initial draft. These were removed — the
implementation logic and a single useful technical note (swallowing transient exceptions)
were retained. History is preserved in this log and the task `.md` docs, not in the code.

---

## Prompt 11 — Task 2 (Builder): OrderBuilder requirements verification

**Tool:** Claude (claude.ai)

**Prompt:**
> "Check if the framework is using one-line test data generation fulfilling:
> - Sensible defaults (valid order with zero configuration)
> - Chainable / fluent API
> - Support for custom line items and random data generation
> - Placed in Kibo.TestingFramework"

**Outcome:**
All four requirements confirmed met. One improvement applied: `CreateOrder_ReturnsCreatedWithPendingStatus`
had used `new OrderBuilder().WithItems(1).Build()` — `.WithItems(1)` is redundant because
`Build()` already injects one random item when none are specified. Changed to
`new OrderBuilder().Build()` so the test itself serves as living proof that the zero-config
default works.

**What I rejected:** Removing `.WithItems(1)` from every test that uses it alongside other
builder calls (e.g. `.WithCustomerEmail(longEmail).WithItems(1).Build()`) — there the call
makes the intent explicit: the email is the variable, the items are deliberately generic.
The redundancy there aids readability.

---
