# Task 1 — Platform Shift

## Goal
Eliminate duplication and build a reusable foundation.

---

## Files Changed

### 1. `src/Kibo.TestingFramework/KiboApiClient.cs` — CREATED

**What it does:**
Wraps a single `HttpClient` instance with:
- Base URL resolved from `KIBO_BASE_URL` environment variable (fallback: `http://localhost:5000`)
- `x-kibo-tenant` header set **once** in the constructor
- `CreateOrderAsync<T>` and `GetOrderAsync<T>` semantic methods
- Lower-level `PostAsync<T>` and `GetAsync<T>` for edge-case tests
- Strongly-typed `ApiResponse<T>` response wrapper (StatusCode + Data + RawBody)
- `IDisposable` for proper HttpClient lifecycle management

**Why created:**
The legacy `OrderTests.cs` called `new HttpClient()` in each of its 4 test methods:
```
Line 24  — CreateOrder_ReturnsSuccess
Line 60  — CreateOrder_WithoutTenantHeader_Returns401
Line 91  — GetOrder_AfterCreation_StatusBecomesReadyForFulfillment
Line 140 — GetOrder_WithInvalidId_Returns404
```
Each instance was never disposed (socket leak). Each copy-pasted `http://localhost:5000`
as a hardcoded string. The `x-kibo-tenant` header setup was duplicated on lines 30, 98, and 149.

**Key design decisions:**
- `IClassFixture<KiboApiClient>` compatibility: all constructor parameters are optional
  so xUnit can instantiate the class as a test fixture with no arguments.
- `includeTenant: false` flag on `PostAsync` to support the 401 test without creating
  a separate client with no headers.
- `PropertyNamingPolicy = JsonNamingPolicy.CamelCase` on serialization so PascalCase C#
  properties (`CustomerEmail`) produce camelCase JSON (`customerEmail`) matching the API.
- Safe deserialization catches `JsonException` because 401/404 responses return plain text
  bodies that would otherwise throw on `JsonSerializer.Deserialize<T>`.

---

### 2. `tests/Kibo.LegacyTests/OrderTests.cs` — FULLY REWRITTEN

**Before → After for each test:**

#### `CreateOrder_ReturnsSuccess`

Before:
```csharp
var client = new HttpClient();
var url = "http://localhost:5000/v1/orders";
client.DefaultRequestHeaders.Add("x-kibo-tenant", "tenant-abc-123");
var json = """{ "customerEmail": "john.doe@example.com", "lineItems": [...] }""";
var content = new StringContent(json, Encoding.UTF8, "application/json");
var response = await client.PostAsync(url, content);
Assert.Equal(HttpStatusCode.Created, response.StatusCode);
var body = await response.Content.ReadAsStringAsync();
Assert.Contains("Pending", body);
```

After:
```csharp
var order = new OrderBuilder().WithCustomerEmail("john.doe@example.com").WithItems(1).Build();
var response = await _client.CreateOrderAsync<OrderResponse>(order);
Assert.Equal(201, response.StatusCode);
Assert.Equal("Pending", response.Data.Status);
```

Lines reduced: 10 → 4. Anti-patterns eliminated: new HttpClient, hardcoded URL, inline JSON, string assertion.

---

#### `CreateOrder_WithoutTenantHeader_Returns401`

Before: A new `HttpClient` was created with no headers added. The intent was implicit.

After: `_client.CreateOrderAsync<OrderResponse>(order, includeTenant: false)` — explicit.

---

#### `GetOrder_AfterCreation_StatusBecomesReadyForFulfillment`

Before: `Thread.Sleep(6000)` — always waited 6 full seconds.

After: `Poller.WaitUntilAsync(action, condition)` — returns the moment status flips (~5.01s).
See `03_Task3_Polling.md` for full details.

---

#### `GetOrder_WithInvalidId_Returns404`

Before: New `HttpClient` + hardcoded URL + `$"http://localhost:5000/v1/orders/{Guid.NewGuid()}"`.

After: `_client.GetOrderAsync<OrderResponse>(Guid.NewGuid())` — one line, typed, no URL string.

---

### 3. `tests/Kibo.LegacyTests/Kibo.LegacyTests.csproj` — EDITED

Added `<ProjectReference>` to `Kibo.TestingFramework`:
```xml
<ItemGroup>
  <ProjectReference Include="..\..\src\Kibo.TestingFramework\Kibo.TestingFramework.csproj" />
</ItemGroup>
```

**Why:** The refactored tests use `KiboApiClient`, `OrderBuilder`, `Poller`, and `OrderResponse`
from `Kibo.TestingFramework`. Without this reference the project cannot compile.
Added as a ProjectReference (not NuGet) so live SDK changes are reflected immediately.
