# Task 3 — Resiliency & Polling

## Goal
Replace `Thread.Sleep()` with a smart polling utility.

---

## File Changed

### `src/Kibo.TestingFramework/Poller.cs` — CREATED

---

## The Problem

In the legacy `OrderTests.cs` (line 130):
```csharp
Thread.Sleep(6000); // wait 6 seconds and hope the API finished
```

The Kibo Mock API transitions order status `Pending → ReadyForFulfillment` after **5 seconds**.
The legacy test waited 6 seconds "for safety". Three problems:

| Problem | Impact |
|---------|--------|
| Always waits 6 full seconds | Wastes ~1 second per CI run (the transition takes ~5.01s) |
| If server is slow and takes 6.1s | Test fails with a useless assertion error, no context |
| Uses `Thread.Sleep` (blocking) | Blocks the OS thread, preventing xUnit from running other tests in parallel |

---

## The Fix: `Poller.WaitUntilAsync<T>`

```csharp
public static async Task<T> WaitUntilAsync<T>(
    Func<Task<T>> action,
    Func<T, bool> condition,
    TimeSpan? interval = null,   // default: 500ms
    TimeSpan? timeout  = null,   // default: 15s
    CancellationToken cancellationToken = default)
```

**How it works:**
1. Calls `action()` immediately
2. If `condition(result)` is true → returns result immediately
3. If not → `await Task.Delay(interval)` (non-blocking, releases the thread)
4. Repeat until condition is met or `timeout` elapses
5. On timeout → throws `TimeoutException` with last observed state in the message

**Usage in refactored `OrderTests.cs`:**
```csharp
var readyOrder = await Poller.WaitUntilAsync(
    action:    () => _client.GetOrderAsync<OrderResponse>(orderId),
    condition: r  => r.Data?.Status == "ReadyForFulfillment",
    interval:  TimeSpan.FromMilliseconds(500),
    timeout:   TimeSpan.FromSeconds(15)
);
```

---

## Key Design Decisions

| Decision | Why |
|----------|-----|
| Generic `Func<Task<T>>` action | Reusable for any async check — not just order status |
| Returns immediately when condition met | Eliminates the unnecessary 1-second wait vs `Thread.Sleep` |
| `await Task.Delay` instead of `Thread.Sleep` | Non-blocking — xUnit can schedule other tests during the wait |
| Swallows transient exceptions, records last | Server may be briefly unavailable right after order creation; retry is correct |
| TimeoutException includes `lastResult.ToString()` | CI failures are self-diagnosing — no need to re-run with extra logging |
| Deadline computed once as `DateTime.UtcNow + timeout` | Simpler than recalculating elapsed time on every loop iteration |
| Default interval: 500ms | Tight enough to return quickly (~5.01s after creation), not aggressive enough to hammer the API |
| Default timeout: 15s | Gives the 5s transition 3× margin for heavily loaded CI agents |
