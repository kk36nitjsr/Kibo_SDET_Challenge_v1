# Task 6 — Test Observability & Diagnostics

## Goal
Make test failures easy to diagnose in CI without re-running them.

---

## Files Changed

### `src/Kibo.TestingFramework/KiboApiClient.cs` — observability features in `SendAsync`

### `tests/Kibo.LegacyTests/OrderPerformanceTests.cs` — CREATED (demonstrates timing + correlation)

---

## Three Observability Capabilities Added

### 1. Request/Response Logging

**What:** When `enableLogging = true` (or `KIBO_LOGGING=1` env var), `KiboApiClient`
captures the full HTTP request (method, URL, headers, body) and response (status code,
headers, body) for every API call.

**Available on:** `ApiResponse<T>.RequestLog` and `ApiResponse<T>.ResponseLog`

**How to enable:**
```csharp
// Per-client: constructor parameter
var client = new KiboApiClient(enableLogging: true);

// Per environment: without code changes
KIBO_LOGGING=1 dotnet test
```

**Why off by default:** Logging serialises request/response bodies as strings on every call.
In normal CI runs with hundreds of tests, this overhead adds up. Off by default keeps the
happy path fast; on for debug runs where you need to diagnose a failure.

**Demonstrated in test:**
```csharp
// OrderPerformanceTests.cs — CreateOrder_ResponseTime_ShouldBeUnder500ms
// Failure message includes RequestLog and ResponseLog for immediate diagnosis.
Assert.True(
    response.ElapsedMs < 500,
    $"Order creation took {response.ElapsedMs}ms.\n" +
    $"--- Request ---\n{response.RequestLog}\n" +
    $"--- Response ---\n{response.ResponseLog}");
```

---

### 2. Timing Capture (always active)

**What:** A `Stopwatch` is started before every `SendAsync` call and stopped after the
response is received. The elapsed milliseconds are always available as `ApiResponse<T>.ElapsedMs`.

**Always on — why:** Timing capture costs essentially nothing (a few clock reads per call).
Making it always active means tests can optionally assert on performance without any
extra setup or flag. Not activating it "when you need it" avoids the "Heisenberg" problem
where enabling monitoring changes behaviour.

**Demonstrated in test:**
```csharp
// OrderPerformanceTests.cs
Assert.True(response.ElapsedMs < 500,
    $"Order creation took {response.ElapsedMs}ms — expected under 500ms.");
```

---

### 3. Correlation ID

**What:** When `enableCorrelation = true` (or `KIBO_CORRELATION=1` env var), a `Guid`
is generated per request and sent as the `x-correlation-id` HTTP header. The same value
is returned in `ApiResponse<T>.CorrelationId`.

**Why:** In CI, multiple test runs and retries produce interleaved server logs. Without
a correlation ID, you cannot tell which log line belongs to which test. With correlation,
you grep for the ID and see exactly what the server did for that specific test request.

**How to enable:**
```csharp
var client = new KiboApiClient(enableCorrelation: true);
```

**Demonstrated in test:**
```csharp
// OrderPerformanceTests.cs — CreateOrder_WithCorrelation_CorrelationIdIsPopulated
Assert.False(string.IsNullOrWhiteSpace(response.CorrelationId));
Assert.True(Guid.TryParse(response.CorrelationId, out _));
```

---

## Summary: What Gets Exposed on Every Call

| Property | Always populated | Requires flag |
|----------|-----------------|---------------|
| `StatusCode` | Yes | — |
| `Data` (typed) | Yes | — |
| `RawBody` | Yes | — |
| `ElapsedMs` | **Yes** | — |
| `RequestLog` | No | `enableLogging = true` |
| `ResponseLog` | No | `enableLogging = true` |
| `CorrelationId` | No | `enableCorrelation = true` |
