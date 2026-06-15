# Task 4 — AI-Driven Edge Cases

## Goal
Use an LLM to identify blind spots in test coverage, then implement 5 edge-case tests.

---

## File Changed

### `tests/Kibo.LegacyTests/OrderEdgeCaseTests.cs` — CREATED

---

## Edge Cases Selected

An LLM (Claude) was prompted to analyse the two API endpoints and suggest destructive
test scenarios. 8 suggestions were produced; 5 were selected based on risk and relevance.
See `PROMPT_LOG.md` Prompt 4 for the full selection reasoning.

---

### Edge Case 1: SQL Injection in `x-kibo-tenant` Header

**Test:** `CreateOrder_WithSqlInjectionInTenantHeader_ShouldReturn401Or400`

**Risk:** The `x-kibo-tenant` header value is stored in `OrderStore` as the `TenantId`.
If the value reaches a SQL query or ORM filter without sanitisation, a crafted value like
`'; DROP TABLE Orders; --` can corrupt or destroy the data store.

**Expected:** `401` (invalid tenant format) or `400` (bad request), never `500`.

**Bug report (if API returns 500):**
The tenant header is not validated before use in storage. Fix: validate against an
allowlist pattern (`^[a-zA-Z0-9\-]+$`) and return 400 for non-matching values.

---

### Edge Case 2: Negative Unit Price

**Test:** `CreateOrder_WithNegativeUnitPrice_ShouldReturn400`

**Risk:** A negative `unitPrice` can produce negative order totals, confuse downstream
fulfilment services, or trigger payment gateway errors (negative charges).

**Expected:** `400 Bad Request` — the API should reject negative prices.

**Bug report (if API returns 201):**
No input validation on `LineItem.UnitPrice`. Fix: add `[Range(0.01, double.MaxValue)]`
data annotation on the LineItem model.

---

### Edge Case 3: Extremely Long `customerEmail`

**Test:** `CreateOrder_WithOverlongCustomerEmail_ShouldReturn400`

**Risk:** Without a length limit, attackers can send megabyte email addresses. Most
`varchar(255)` database columns silently truncate, causing data corruption. An email
of 300+ chars is also structurally invalid (RFC 5321 cap: 320 chars total).

**Expected:** `400 Bad Request`.

**Bug report (if API returns 201):**
Emails over 320 characters are stored without validation. Fix: add `[MaxLength(320)]`
on `Order.CustomerEmail` and return 400 with a clear message.

---

### Edge Case 4: Empty `lineItems` Array

**Test:** `CreateOrder_WithEmptyLineItems_ShouldReturn400`

**Risk:** An order with no items is semantically meaningless and cannot be fulfilled.
Without this check, the system accumulates empty orders that can confuse downstream
warehousing and fulfilment integrations.

**Expected:** `400 Bad Request`.

**Bug report (if API returns 201):**
The API accepts orders with zero line items. Fix: validate `lineItems.Count >= 1` in
the controller (or via `[MinLength(1)]` on the model) and return 400.

---

### Edge Case 5: Unicode Characters in `customerEmail`

**Test:** `CreateOrder_WithUnicodeEmail_ShouldReturn201Or400ButNever500`

**Risk:** Internationalised email addresses (RFC 6531 SMTPUTF8) are becoming common.
Many APIs accept them, but downstream storage and email delivery services often don't,
causing silent failures or unhandled exceptions at the charset boundary.

**Expected:** `201` (API supports Unicode emails) or `400` (API restricts to ASCII) — never `500`.

**Bug report (if API returns 500):**
A Unicode email address triggers an unhandled server exception. Fix: either explicitly
support Unicode with proper database collation, or add an ASCII-only validation rule
returning 400 with message "customerEmail must contain only ASCII characters".

---

## Implementation Notes

- Four of the five tests use the class-level `KiboApiClient` injected via
  `IClassFixture<KiboApiClient>`. Only `KiboApiClient_WithUnsafeTenantId_ThrowsArgumentException`
  constructs a client locally — it does not make any HTTP request. It asserts that the
  **client constructor** rejects an unsafe tenant ID before anything reaches the wire
  (CRLF injection / HTTP request smuggling prevention). See `REVIEW_FINDINGS.md` F-01.
- Each test uses `OrderBuilder` / `LineItemBuilder` for readable, type-safe construction.
- Each test includes an inline `BUG REPORT` comment so findings are actionable without
  a separate defect tracking step.
