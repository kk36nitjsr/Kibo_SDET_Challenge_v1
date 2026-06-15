# Task 2 — Fluent Data Builder

## Goal
One-line test data generation using a chainable fluent API.

---

## File Changed

### `src/Kibo.TestingFramework/OrderBuilder.cs` — CREATED

---

## Classes Added

### `OrderBuilder`

**Purpose:** Constructs valid `OrderRequest` objects with sensible defaults.

**Key design decisions:**

| Decision | Why |
|----------|-----|
| Default email uses `Guid.NewGuid()` suffix | Prevents state sharing between parallel tests if the API ever deduplicates by email |
| `WithItems(int count)` generates random items via `LineItemBuilder.Random()` | Tests that don't care about specific SKUs get zero-noise setup code |
| `WithLineItems(params LineItem[])` overload | Edge-case tests (Task 4) need specific invalid values like `unitPrice = -10` |
| `WithNoLineItems()` + `_forceEmptyItems` flag | `Build()` normally ensures at least one item as a safety net; this flag explicitly bypasses that for the empty-array edge case |
| `Build()` returns `OrderRequest` DTO, not raw JSON | Compile-time check on field names; serialisation handled once in `KiboApiClient` |

**Fluent usage examples:**
```csharp
// Zero-config — fully valid order with one random item
new OrderBuilder().Build()

// Specific customer, two items
new OrderBuilder().WithCustomerEmail("alice@example.com").WithItems(2).Build()

// Edge case: item with negative price
var badItem = new LineItemBuilder().WithUnitPrice(-10m).Build();
new OrderBuilder().WithLineItems(badItem).Build()

// Edge case: no items at all
new OrderBuilder().WithNoLineItems().Build()
```

---

### `LineItemBuilder`

**Purpose:** Constructs individual `LineItem` values.

**Key design decisions:**

| Decision | Why |
|----------|-----|
| `Random()` static factory creates a single `new System.Random()` instance | Avoids identical values when called repeatedly in rapid succession (same-millisecond seed issue) |
| `WithProductCode`, `WithQuantity`, `WithUnitPrice` all return `this` | Chainable for multi-field edge cases |

---

### DTOs: `OrderRequest`, `OrderResponse`, `LineItem`

**Why separate from `Kibo.MockApi.Models`:**

The API's internal models (`Kibo.MockApi.Models.Order`, `LineItem`) are production code.
Test projects referencing them would be coupled to the API's implementation details —
a rename of an internal property would break tests at compile time even if the HTTP API
contract was unchanged.

The DTOs in `Kibo.TestingFramework` represent the **HTTP API contract** (what JSON
the endpoint accepts and returns), which is stable. They change only when the API spec changes,
not when the implementation is refactored.

| DTO | Role |
|-----|------|
| `OrderRequest` | Payload for POST /v1/orders |
| `OrderResponse` | Typed response for both POST 201 and GET 200 |
| `LineItem` | Shared between request and response |
