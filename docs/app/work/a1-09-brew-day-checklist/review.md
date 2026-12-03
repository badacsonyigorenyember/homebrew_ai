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
