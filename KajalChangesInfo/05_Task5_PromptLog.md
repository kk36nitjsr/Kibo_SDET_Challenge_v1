# Task 5 — AI Prompt Log

## Goal
Document AI usage across all tasks — prompts, outcomes, what was kept/modified/rejected.

---

## File Created

### `PROMPT_LOG.md` (in repo root `/Kibo-SDET-Challenge-20260520/`)

---

## Summary of AI Usage

| Prompt # | Task | AI Tool | What it produced | Changes made before using |
|----------|------|---------|-----------------|--------------------------|
| 1 | Task 1 | Claude | Anti-pattern list for OrderTests.cs | Added 6th anti-pattern (raw JSON assertion) Claude missed |
| 2 | Task 1 | Claude | KiboApiClient skeleton | Added camelCase JSON policy, JsonException guard, semantic method names |
| 3 | Task 2 | Claude | OrderBuilder + LineItemBuilder scaffold | Fixed Random() seed issue; added `_forceEmptyItems` flag for `WithNoLineItems()` |
| 4 | Task 4 | Claude | 8 edge-case test scenarios | Selected 5 of 8; rejected 3 as not applicable to this mock API |
| 5 | Task 3 | Claude | Poller.WaitUntilAsync implementation | Changed elapsed time check to deadline-based calculation |
| 6 | Task 6 | Claude | DelegatingHandler vs Stopwatch comparison | Chose Stopwatch approach for simplicity in a test-only SDK |

---

## What "Using AI Effectively" Looked Like Here

1. **AI as a first draft, not a final answer.** Every generated class had at least one
   thing changed before committing — wrong defaults, missing edge cases in error handling,
   or design choices that didn't fit the specific constraints (test-only SDK, xUnit
   IClassFixture compatibility).

2. **Prompt specificity mattered.** Vague prompts ("make a builder") produced generic
   output. Specific prompts ("all constructor params optional so xUnit can instantiate
   with no args") produced output much closer to what was needed.

3. **AI was not used for what tests assert.** All assertion logic (what status codes
   to expect, what bug reports say, what thresholds to use for performance) was human
   decisions. AI's job was to produce the structural skeleton; the QA judgment calls
   were all manual.
