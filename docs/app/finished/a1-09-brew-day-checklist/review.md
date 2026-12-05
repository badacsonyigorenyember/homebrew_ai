# a1-09 · Review

## Round 1 · 2026-12-03 · 92a7a72

Checks: `dotnet build` ok (0 warnings) · `dotnet test` 20 passed · `npm run lint` ok ·
`npm run typecheck` ok · `npm test -- --run` 15 passed · `npm run build` ok (only Vite's
chunk-size advisory) · `prettier --check .` ok. The language servers were not run on their own
this round; build and typecheck report the same compiler errors (none). The pattern skills were
not run this round either.

Not reviewed: the `app/web/.husky/pre-commit` change on this branch, which Claude made on request
outside the ticket.

Tried on the running stack with batch 14 (Session IPA), and in the browser through a second Vite
server on port 5174, because the dev server on 5173 served a stale module (`does not provide an
export named 'BatchPage'`).

| AC | Met | How checked |
|---|---|---|
| AC1 | no | Ticking "Strike water salts" on `/batches/14` shows "Not Found" under the row, and the count stays at 0/14: the request goes to `/api/batchs/14/steps/100`, which is a 404 (#3) |
| AC2 | no | `curl -X PATCH …/14/steps/100 -d '{"done":false}'` answered `200` with `"doneAt":"2026-12-03T20:40:14.3026719Z"`: unticking sets a new time (#2) |
| AC3 | no | `GET /api/batches/999999` → 400; `PATCH /api/batches/13/steps/100` (a step of batch 14) → 400; `/batches/999999` shows "Loading..." through three retries, then "Something went wrong: Bad Request" (#1) |
| AC4 | not checked | Every tick fails because of #3, so the failed-tick path can't be told apart from a working one. The box did stay unticked and a message showed, but the message is `statusText` (#8) |
| AC5 | no | At 375 px the page is 1630 px wide (`scrollWidth`), and 1854 px wide at 1280: the steps are side by side (#4). The recipe is below the checklist (section tops 264 and 518 px), and the lowest row is 44 px high |

| # | Axis | Severity | Where | Finding | Why it matters | Learn more |
|---|---|---|---|---|---|---|
| 1 | Spec | must fix | `app/api/Features/Batches/BatchEndpoints.cs:236`, `:296` | Both "not found" answers use `StatusCodes.Status400BadRequest`, so an unknown batch or a step of another batch gives 400, not 404. The web client only turns a 404 into `null`, so the page throws, TanStack Query retries three times, and the page shows "Something went wrong: Bad Request" instead of "Batch not found". The `.ProducesProblem(404)` lines say 404 too. | AC3. 400 means "your request is malformed", 404 means "that thing does not exist"; a client decides what to do from the code. Lesson 2d and 3d. | [Status codes in minimal APIs](https://learn.microsoft.com/aspnet/core/fundamentals/minimal-apis/responses) |
| 2 | Spec | must fix | `BatchEndpoints.cs:299` | The `if` checks only that `Done` was sent, then always sets the time. `{"done":false}` sets a time, and `{}` clears it. Lesson 3e: inside that `if`, the value of `Done` chooses between now and `null`; when `Done` is absent nothing changes, which is what lets a1-10 send only a note. | AC2, and a1-10's request builds on this. | lesson 3e |
| 3 | Spec | must fix | `app/web/src/features/batches/api.ts:170` | The tick URL says `batchs`, the same typo `fetchBatch` had. Every tick is a 404. | AC1. Neither typecheck nor the tests can see a URL typo; only trying it in the browser does (lesson step 12). | lesson 6a |
| 4 | Spec | must fix | `app/web/src/features/batches/BrewDayChecklist.tsx:17` | `flex flex-colgap-2` has no space, so `flex-colgap-2` is not a class: the list is a flex row, the 14 steps sit side by side and the page scrolls sideways. | AC5. Tailwind ignores a class it does not know, without a warning; the browser's devtools show which classes apply. | lesson 10b |
| 5 | Standards | should fix | `app/web/src/features/batches/BatchRecipe.tsx:28` | `'flex, flex-col gap-1 text-sm'`: the comma makes the first class `flex,`, which does not exist, so the list is a plain block and `gap-1` does nothing. | Same silent-class trap as #4. | lesson 8b |
| 6 | Standards | should fix | `BatchRecipe.tsx:17` | The fallback `return` gives `item.usage` without the underscore replaced, so the page shows "Cascade dry_hop" (seen on `/batches/14`). | Text the user reads; lesson 8a replaces it in both cases. | lesson 8a |
| 7 | Standards | should fix | `BatchRecipe.tsx:53` | The heading reads "Yest". | Text the user reads. | lesson 8c |
| 8 | Standards | should fix | `api.ts:159`, `:179` | The new errors use `response.statusText` ("Not Found", "Bad Gateway"). Over HTTP/2 the status text is always empty, so the AC4 message would be blank there. Lesson 5c and 6a put the status code in a sentence: *Saving the step failed: 502*. | AC4's "shows a message" has to hold on every connection. | [MDN: Response.statusText](https://developer.mozilla.org/en-US/docs/Web/API/Response/statusText) |
| 9 | Standards | should fix | `BatchEndpoints.cs:70`, `:253` | `StyleName` is a `string` filled with `?? ""`, while the TypeScript type says `string \| null` and the page falls back with `styleName ?? styleCode`. An empty string is not `null`, so a style without a name shows "#1 ·  · date" instead of the code. Lesson 2b: `string?`, as in `BatchResponse`. | The C# record and its TypeScript mirror have to say the same thing about `null`. | lesson 2b |
| 10 | Standards | nice to have | `BatchEndpoints.cs:91`, `api.ts:108`, `:165`, `BrewDayChecklist.tsx:4` | Names: `GetBach` (`GetBatch`); `TicketStepRequest` / `ticketStep` (in this project a "ticket" is a work item, the action is a tick); the props type `BrewDayChecklist` has the component's own name (`BrewDayChecklistProps`, like the others). | Names are what the next reader searches for. | |
| 11 | Standards | nice to have | `api.ts:174` | The body is `JSON.stringify(request)`, so it also sends `stepId`, which is already in the URL and not in `UpdateStepRequest`. | The body says what the endpoint takes. | lesson 6a |
| 12 | Standards | nice to have | `app/web/src/features/batches/BatchPage.tsx:26` | The batch name's `<h1>` lost its `text-2xl font-semibold`, so it is smaller than the "Batch not found" heading. | Same heading style on every page. | lesson 11c |

Done well:
- The read query: `Include`/`ThenInclude`, the filtered and ordered steps `Include`, and
  `AsSplitQuery`, with `AsTracking()` exactly where the PATCH needs it.
- `StepItem`: the box shows `variables.done` while the request runs, is disabled meanwhile, and
  the cache is refreshed only `onSuccess`, so a failed tick falls back to the saved state.
- The count is derived from the steps rather than stored, and the rows measure 44 px at phone
  width (`min-h-11`).

Verdict: fixes needed

## Round 2 · 2026-12-05 · 792439f

Checks: `dotnet build` ok (0 warnings) · `dotnet test` 20 passed · `npm run lint` ok ·
`npm run typecheck` ok · `npm test -- --run` 15 passed · `npm run build` ok ·
`prettier --check .` ok.

Tried on the running stack: the API on 5080 (started 14:31, after the fixes) and the dev server
on 5173, with batches 13–15.

Round 1:

| # | Status |
|---|---|
| 1 | **still open** for the PATCH: `GET /api/batches/999999` now gives 404, but `BatchEndpoints.cs:296` still uses `Status400BadRequest` |
| 2 | fixed: `true` set 13:56:02Z, `{}` kept it, `false` cleared it |
| 3 | fixed |
| 4 | fixed |
| 5 | fixed |
| 6 | fixed: "Cascade dry hop" on `/batches/13` |
| 7 | fixed |
| 8 | fixed, but see #13 |
| 9 | fixed |
| 10 | fixed |
| 11 | fixed |
| 12 | fixed |

| AC | Met | How checked |
|---|---|---|
| AC1 | yes | On `/batches/13`, a click on the "Strike water salts" label ticked it, showed 02:56 PM and moved the count to 1/14; after a reload both were still there |
| AC2 | yes | Clicking again cleared the time and set the count back to 0/14 |
| AC3 | no | `/batches/999999` and `/batches/abc` show "Batch not found" straight away, but `PATCH /api/batches/13/steps/100` (a step of batch 14) still gives 400 (#1) |
| AC4 | yes | With the page's `fetch` answering every PATCH with 502, a click showed "Loading the step failed: 502" under the row, the box stayed unticked and the count stayed at 0/14 |
| AC5 | yes | At 375 px on `/batches/15`: `scrollWidth` 375, the recipe below the checklist (tops 272 and 1260 px), the lowest row 44 px. At 1280 px the recipe sits beside the checklist |

| # | Axis | Severity | Where | Finding | Why it matters | Learn more |
|---|---|---|---|---|---|---|
| 13 | Standards | should fix | `app/web/src/features/batches/api.ts:179` | The tick's error says "Loading the step failed", but the request saves the step. | The person reading it on brew day should learn what did not happen: their tick was not saved. | lesson 6a |

Done well:
- Every round-1 finding was fixed in a small commit of its own, so each fix can be read on its
  own in `git log`.
- `itemDetail` now replaces the underscore once, before the `if`, so both returns share it.
- All five errors in `api.ts` now name what failed and the status, not only the two new ones.

Verdict: fixes needed

## Round 3 · 2026-12-05 · 6dbec54

Checks: `dotnet build` ok (0 warnings) · `dotnet test` 20 passed · `npm run lint` ok ·
`npm run typecheck` ok · `npm test -- --run` 15 passed · `npm run build` ok ·
`prettier --check .` ok.

The API on 5080 was still the build from before this commit (started 14:31), so the API cases
were tried on this commit's build, run on port 5090 and stopped afterwards. The page was tried
on the dev server on 5173.

Round 2:

| # | Status |
|---|---|
| 1 | fixed: `PATCH /api/batches/13/steps/100` (a step of batch 14) → 404 "Batch 13 has no step with id: 100"; an unknown step id → 404 |
| 13 | fixed |

| AC | Met | How checked |
|---|---|---|
| AC1 | yes | round 2; unchanged since |
| AC2 | yes | round 2; and `{"done":false}` on step 100 → 200, `doneAt` null on this build |
| AC3 | yes | `GET /api/batches/999999` → 404, the PATCH cases above → 404; `/batches/999999` and `/batches/abc` show "Batch not found" (round 2) |
| AC4 | yes | With the page's `fetch` answering PATCH with 502, a click showed "Saving the step failed: 502", the box stayed unticked, the count stayed at 0/14 |
| AC5 | yes | round 2; unchanged since |

No new findings.

Done well:
- Both "not found" answers now say 404 with a message that names what is missing, and match the
  `.ProducesProblem(404)` the endpoints declare.

Verdict: ready for tests

# Test review

## Round 1 · 2026-12-05 · 1a9911c

Checks: `dotnet format --verify-no-changes` ok · `dotnet build -warnaserror` ok (0 warnings) ·
`dotnet test` 25 passed · `npm run lint` ok · `npm run typecheck` ok · `npm test -- --run`
18 passed · `npm run build` ok · `prettier --check .` ok.

Each test step and the three clock steps are committed, one commit each; nothing is left
uncommitted.

| AC | Covered by | How checked |
|---|---|---|
| AC1 | T3, C1 | Breaks below: both fail |
| AC2 | T4 | Breaks below: fails on round 1's bug, **passes** when unticking is ignored (finding 1) |
| AC3 | T2, T5, C3 | Breaks below: all fail |
| AC4 | C2 | Break below: fails |
| AC5 | none | Layout, checked in the browser in review round 2; no test planned for it |

Break-the-code check: in your checkout, one edit at a time, put back by the reverse edit and
checked with `git diff` on the file (empty). One slip: the `.AsTracking()` removal for T3 did not
come back by itself; I put the line back by hand, checked `git diff` was empty, and ran the T4
and T5 breaks again on the restored code (the results below are from those runs).

| Test | Broke | Failed? |
|---|---|---|
| T1 | `.ThenInclude(i => i.Ingredient)` removed | yes, *Collections differ*, *Expected ["Caramel 30 Malt", "Pale Ale Malt"]*, *Actual []* |
| T2 | `GetBatch`'s problem back to `Status400BadRequest` | yes, *Expected: NotFound · Actual: BadRequest* |
| T3 | `.AsTracking()` removed | yes, *Expected: 2026-12-05T14:00:00.0000000Z · Actual: null* |
| T4 | `false` keeps the old time (`: step.DoneAt` instead of `: null`) | **no**, passed |
| T4 | the time is always set (round 1's bug) | yes, *Expected: null · Actual: 2026-12-05T14:00:00.0000000Z* |
| T5 | the `BatchId` check dropped from `UpdateStep`'s query | yes, *Expected: NotFound · Actual: OK* |
| C1 | `useTickStep`'s `onSuccess` refetch replaced with `Promise.resolve()` | yes, *Unable to find role="heading" and name "Brew day · 1/2"* |
| C2 | `checked` from `variables?.done ?? …` without `isPending` | yes, *expect(element).not.toBeChecked() · Received element is checked* |
| C3 | `fetchBatch`'s 404 branch never taken | yes, *Unable to find role="heading" and name "Batch not found"* |

| # | Axis | Severity | Where | Finding | Why it matters | Learn more |
|---|---|---|---|---|---|---|
| 1 | Spec | must fix | `app/api.Tests/Features/Batches/BatchEndpointsTests.cs:284-302` | T4 unticks a step that was never ticked: the batch is new, so its first step's time is already `null` before the `false` PATCH. The test lesson's arrange ticks it first (`UpdateStepRequest(true)`). | The test cannot tell "untick clears the time" from "untick does nothing". Measured: with `false` keeping the old time, T4 still passes. AC2 is only proven when there is a time to clear. | test lesson step 11, *Arrange* |
| 2 | Standards | should fix | `app/api.Tests/Features/Batches/BatchEndpointsTests.cs:305-318` | T5 creates two batches and deletes neither. | Both stay in the shared container for every test that runs after it; the test lesson's checklist asks that every API test deletes what it made. No test fails today, because the ones that count batches empty the table first. | test lesson step 12 |
| 3 | Standards | nice to have | `app/web/src/features/batches/batchPage.test.tsx:95` | The test's name reads `shows "Batch not found"for an unknown batch`: a space is missing before `for`. | The name is what a failing run prints. | — |

Done well:
- The fixed clock: T3 expects one exact time in the answer and after a second read, and its
  failure message says precisely what was saved (*Actual: null*).
- The helpers are used everywhere the lesson listed, so each new test is a few readable lines of
  arrange, act and assert.
- C1's fake API changes with the tick (`steps` in the handlers), so the test sees the refetch
  the real page relies on.

Verdict: fixes needed

## Round 2 · 2026-12-05 · da9b184

Checks: `dotnet format --verify-no-changes` ok · `dotnet build -warnaserror` ok (0 warnings) ·
`dotnet test` 25 passed · `npm run lint` ok · `npm run typecheck` ok · `npm test -- --run`
18 passed · `npm run build` ok · `prettier --check .` ok.

Round 1:

| # | Status |
|---|---|
| 1 | fixed: T4 ticks the step first; with `false` keeping the old time it now fails, *Expected: null · Actual: 2026-12-05T14:00:00.0000000Z* |
| 2 | fixed, see #4 |
| 3 | fixed |

Break-the-code check, again in your checkout and put back by the reverse edit (`git diff` on the
file empty after each):

| Test | Broke | Failed? |
|---|---|---|
| T4 | `false` keeps the old time | yes, *Expected: null · Actual: 2026-12-05T14:00:00.0000000Z* |
| T5 | the `BatchId` check dropped from `UpdateStep`'s query | yes, *Expected: NotFound · Actual: OK* (unchanged by the cleanup) |

| # | Axis | Severity | Where | Finding | Why it matters | Learn more |
|---|---|---|---|---|---|---|
| 4 | Standards | nice to have | `app/api.Tests/Features/Batches/BatchEndpointsTests.cs:321` | T5 cleans up with `DeleteAllBatches()`, which empties the whole table, not only the two batches it made. | Harmless today: tests in one xUnit collection run one at a time, so no other test's batch is in the table then. Two `DeleteBatch` calls say exactly what the test leaves behind, like your other tests. | — |

Done well:
- T4 now has a time to clear, and `url` keeps the two PATCHes to the same step obvious.

Verdict: ready to ship
