# Kibo SDET Challenge — Changes Summary

**Author:** Kajal  
**Date:** June 2026  
**Challenge folder:** `/Kibo-SDET-Challenge-20260520/`

---

## Overview

This folder documents every change made to the starter challenge codebase.
Each file below covers one task, listing what was changed, which files were affected,
and why the change was made.

---

## Files Changed / Created

| File | Action | Task |
|------|--------|------|
| `src/Kibo.TestingFramework/KiboApiClient.cs` | CREATED | Task 1, Task 6 |
| `src/Kibo.TestingFramework/OrderBuilder.cs` | CREATED | Task 2 |
| `src/Kibo.TestingFramework/Poller.cs` | CREATED | Task 3 |
| `src/Kibo.TestingFramework/Placeholder.cs` | EDITED (comment only) | — |
| `tests/Kibo.LegacyTests/OrderTests.cs` | FULLY REWRITTEN | Task 1, Task 3 |
| `tests/Kibo.LegacyTests/OrderEdgeCaseTests.cs` | CREATED | Task 4 |
| `tests/Kibo.LegacyTests/OrderPerformanceTests.cs` | CREATED | Task 6 |
| `tests/Kibo.LegacyTests/Kibo.LegacyTests.csproj` | EDITED | Task 1 |
| `PROMPT_LOG.md` | CREATED | Task 5 |

---

## Quick Anti-Pattern Summary (Task 1)

| Legacy Problem | Where | Fix Applied |
|----------------|-------|-------------|
| `new HttpClient()` per test method | OrderTests.cs (×4) | Shared via `IClassFixture<KiboApiClient>` |
| `"http://localhost:5000"` hardcoded | OrderTests.cs (×4) | `KIBO_BASE_URL` env var in KiboApiClient |
| `x-kibo-tenant` header copy-pasted | OrderTests.cs (×3) | Set once in KiboApiClient constructor |
| 10-line raw inline JSON strings | OrderTests.cs (×3) | `new OrderBuilder().WithItems(1).Build()` |
| `Thread.Sleep(6000)` | OrderTests.cs (×1) | `Poller.WaitUntilAsync(condition, timeout)` |
| `Assert.Contains("Pending", rawBody)` | OrderTests.cs (×1) | `Assert.Equal("Pending", response.Data.Status)` |

---

## Detailed Docs

| File | Covers |
|------|--------|
| [01_Task1_PlatformShift.md](01_Task1_PlatformShift.md) | KiboApiClient + OrderTests refactor |
| [02_Task2_OrderBuilder.md](02_Task2_OrderBuilder.md) | OrderBuilder + LineItemBuilder + DTOs |
| [03_Task3_Polling.md](03_Task3_Polling.md) | Poller.WaitUntilAsync |
| [04_Task4_EdgeCases.md](04_Task4_EdgeCases.md) | 5 edge-case tests + bug reports |
| [05_Task5_PromptLog.md](05_Task5_PromptLog.md) | AI usage documentation |
| [06_Task6_Observability.md](06_Task6_Observability.md) | Logging, timing, correlation |
