# a1-10 · Review

## Round 1 · 2026-12-06 · 54ed955

Checks: `dotnet build` ok (0 warnings) · `dotnet test` 25 passed · `npm run lint` ok ·
`npm run typecheck` ok · `npm test -- --run` 18 passed · `npm run build` ok (only Vite's
chunk-size advisory) · `prettier --check src` ok. The language servers were not run on their own;
build and typecheck report the same compiler errors (none). The pattern skills were not run this
round.

Not reviewed: the uncommitted `app/web/.husky/pre-commit` change (`prettier --check` →
`prettier --write`), which is outside the ticket.

Tried on the running stack (API on 5080, Vite on 5173) with a trial batch 17 from recipe 1155,
deleted afterwards. Batches 11–15 were not touched.

| AC | Met | How checked |
|---|---|---|
| AC1 | yes | Expanded "saccharification rest", typed 67 over 66.5, pressed Enter: the form closed and the row showed "differs from plan". After a reload the row still showed "differs from plan", and the field reopened with 67 |
| AC2 | yes | Typed "Overshot strike temp" in the note, clicked Save: the note shows under the row, also after a reload. A note of `"  "` by curl is saved as `null` |
| AC3 | yes | `PATCH …/steps/145` with `{"actual":{"bogus":1}}` → 400, `"Actual.bogus":["The step has no planned value 'bogus'."]`. `"abc"`, `"67"` and `null` for `temp_c` → 400, `"Actual.temp_c":["Must be a number"]` |
| AC4 | yes | Enter saved (AC1). Typed 70 over 67, pressed Escape: the form closed, and reopening it showed 67 |
| AC5 | yes | On "Measure OG", typed 1.044 and pressed Enter: the header showed `OG 1.040 · Measured OG 1.044` without a reload |

Also measured: at 375 px wide the page's `scrollWidth` is 375, and the tick target is 44 × 60 px.

| # | Axis | Severity | Where | Finding | Why it matters | Learn more |
|---|---|---|---|---|---|---|
| 1 | Standards | nice to have | `app/web/src/features/batches/StepEditor.tsx:78-100` | The `Field` holding the error alert and the Save and Cancel buttons is nested inside the note's `Field`, so it closes after them (line 100) instead of after the note input. | `Field` renders a `role="group"`; nested this way, the note's group also holds the buttons and the save error. Siblings inside `FieldGroup` keep each group to one field. | [shadcn Field](https://ui.shadcn.com/docs/components/field) |
| 2 | Standards | nice to have | `app/web/src/features/batches/StepEditor.tsx:6-7` | `FieldGroup` and `Field, FieldLabel, FieldError` are imported from `@/components/ui/field` in two statements. | One import per module is easier to scan. ESLint's `no-duplicate-imports` catches this if you want it enforced. | [no-duplicate-imports](https://eslint.org/docs/latest/rules/no-duplicate-imports) |
| 3 | Standards | nice to have | `app/api/Features/Batches/BatchEndpoints.cs:371` | "Must be a number" has no full stop, while the other message on line 367 has one. | A client that shows both messages side by side shows two styles. | [TypedResults.ValidationProblem](https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.http.typedresults.validationproblem) |

Done well:

- `actual` is read as `JsonElement` and checked with `ValueKind`, so `"67"` gets a 400 for its field instead of the web defaults quietly reading it as a number.
- `autoFocus={step.planned.length === 0}` on the note goes beyond the lesson: "Chill" has no planned values, and this keeps Escape working there too.
- The tick box is its own 44 px label with an `sr-only` title, so the a1-09 tests still find the checkbox by name and pass unchanged.

Verdict: ready for tests

## Round 2 · 2026-12-06 · f2a4f75

Checks: `dotnet build` ok (0 warnings) · `dotnet test` 25 passed · `npm run lint` ok ·
`npm run typecheck` ok · `npm test -- --run` 18 passed · `npm run build` ok (only Vite's
chunk-size advisory) · `prettier --check src` ok.

Round 1 findings:

- #1 fixed (393aad2): the Save and Cancel `Field` is now a sibling of the note's `Field` inside
  `FieldGroup`; the form and its `onKeyDown` are unchanged, so Enter and Escape behave as in round 1.
- #2 fixed (393aad2): one import from `@/components/ui/field`.
- #3 fixed (f2a4f75): "Must be a number." now ends with a full stop.

No new findings. The ACs were checked in round 1; the two commits change markup and a message
text only.

Verdict: ready for tests

# Test review

## Round 1 · 2026-12-06 · bb51ced

Checks: `dotnet build -warnaserror` ok (0 warnings) · `dotnet test` 29 passed · `npm run lint`
ok · `npm run typecheck` ok · `npm test -- --run` 22 passed · `npm run build` ok (only Vite's
chunk-size advisory) · `npx prettier --check .` ok.

Break-the-code check: each break was made in the real file, the one test run, the edit undone,
and `git diff` compared with the one saved before (all unchanged; `git status` shows only the
husky change outside the ticket).

| Test | Behaviour (AC) | Broke | Failed? |
|---|---|---|---|
| `UpdateStep_ActualAndNote_AreSaved` | AC1, AC2 | removed `step.Note = …` | yes: *Strings differ · Expected: "Overshot strike temp" · Actual: null* |
| same | | removed `step.Actual = …` | yes: *Dictionaries differ · Expected: [["temp_c"] = 67, ["minutes"] = 60] · Actual: []* |
| `UpdateStep_UnknownActualKey_Returns400ForThatKey` | AC3 | `planned.All(p => p.Key != key)` → `planned.Count == 0` | yes: *Expected: BadRequest · Actual: OK* |
| `UpdateStep_ActualAsString_Returns400MustBeANumber` | AC3 | removed the `ValueKind` check | yes: *Expected: BadRequest · Actual: InternalServerError* |
| `GetBatch_OGStepHasActual_ReturnsItAsMeasuredOG` | AC5 | `TryGetValue("og", …)` → `"OG"` | yes: *Expected: 1.044 · Actual: null* |
| `saves a change actual with Enter and marks the step` | AC1, AC4 | removed `step={'any'}` | yes: *Unable to find an element with the text: differs from plan* |
| same | | `valueAsNumber: false` | yes: the same message |
| `saves a note and shows it` | AC2 | dropped `note` from `saveStep`'s body | yes: *expected { actual: { grist_kg: 3.7 } } to deeply equal { actual: { grist_kg: 3.7 }, …(1) }* |
| `cancels with Escape and keeps the old value` | AC4 | removed `onKeyDown` from the form | yes: *expected document not to contain element, found &lt;input* |
| `marks only the step whose actual differs from its plan` | AC1 | dropped `!== p.value` from `differsFromPlan` | yes: *expected [ &lt;span …(3)&gt;&lt;/span&gt;, …(1) ] to have a length of 1 but got 2* |

Needed and reliable: every test is tied to an AC and checks what the user or the client sees,
none duplicates another or tests framework behaviour, and none depends on time, order,
randomness or the network (MSW and the test container stand in for them).

| # | Axis | Severity | Where | Finding | Why it matters | Learn more |
|---|---|---|---|---|---|---|
| 1 | Standards | should fix | `app/api.Tests/Features/Batches/BatchEndpointsTests.cs:325, 348, 362, 372, 386` (and 397) | The same lookup, `(await GetBatch(client, created.Id)).Steps.Single(s => s.Title == "saccharification rest")`, is written five times, so the seed's step title is too. | Five copies of a string that comes from the test seed: when the seed's title changes, five lines change, and a typo in one of them gives a confusing *Sequence contains no matching element*. A helper `GetStep(HttpClient client, long batchId, string title)` returning `BatchStepResponse`, next to `GetBatch`, says what the line does; T4's `"Measure OG"` lookup (line 397) uses it too. The rest step's title can then be one `private const string` at the top of the class, named for what it is. | [Extract Function](https://refactoring.com/catalog/extractFunction.html) |
| 2 | Standards | should fix | `app/web/src/features/batches/batchPage.test.tsx:152, 171, 199, 209` | `3.7` is written four times where it means "Mash in's planned grist", the value already in the `mashIn` fixture (line 13). | The test says *a value that equals the plan*, but the code says *3.7*: a reader has to look up line 13 to see why, and changing the fixture breaks three tests with messages about 3.7. Read it from the fixture, `mashIn.planned[0].value`, or a `const` named for it next to `mashIn`. Leave the test's own inputs as literals (3.9, 4.5, 75, the note text): they are the data the test is about, and seeing them in the test is the point. | [Kent C. Dodds, "AHA testing"](https://kentcdodds.com/blog/aha-testing) |
| 3 | Standards | nice to have | `app/api.Tests/Features/Batches/BatchEndpointsTests.cs:396-397` | T4 reads the batch twice: `batch` on line 396, then again for `measureOg` on 397. | `batch.Steps` already has the step; one read is enough. (Gone anyway if #1's helper is used.) | |
| 4 | Standards | nice to have | `app/web/src/features/batches/batchPage.test.tsx:114` | The test name says "saves a change actual". | The name is what a failing run prints; "a changed actual" reads as the behaviour. | |
| 5 | Standards | nice to have | `app/api/Features/Batches/BrewDaySteps.cs:92`, `app/api/Features/Batches/BatchEndpoints.cs:291, 293` | `BrewDaySteps` writes the Measure OG step with source `"og"` and planned key `"og"`; `MeasuredOG` finds it by the same two strings in another file. | Two files agree on a string with nothing in the code linking them. A `public const string` on `BrewDaySteps` (used by both) makes the link visible and a typo a compile error. `GetBatch_OGStepHasActual_ReturnsItAsMeasuredOG` already catches a mismatch (measured: the `"OG"` break), which is why this is not more severe. | [const keyword](https://learn.microsoft.com/dotnet/csharp/language-reference/keywords/const) |

Done well:

- `PatchStep` is used by every PATCH in the file, the three existing tests included.
- T2 and T3 check that a refused request saved nothing, not only the status.
- T3 sends `"60"`, a number as a string: the case that proves the `ValueKind` check, not just
  an obvious `"abc"`.

Verdict: ready to ship (no must-fix). #1 and #2 answer your question about magic values and are
worth a round 2 first.

## Round 2 · 2026-12-06 · 04c9e26

Checks, run on the committed branch in a scratch copy: `dotnet build -warnaserror` ok
(0 warnings) · `dotnet format --verify-no-changes` ok · `dotnet test` 29 passed · `npm run lint`
ok · `npm run typecheck` ok · `npm test -- --run` 22 passed · `npm run build` ok ·
`npx prettier --check .` ok.

Not reviewed: an unfinished `OGString` constant for round 1's #5, uncommitted in
`app/api/Features/Batches/BatchEndpoints.cs` and `BrewDaySteps.cs` when this round started and
gone from the working tree by its end; #5 is withdrawn below.

Break-the-code check, repeated in the scratch copy for every test the fixes touched, each break
undone and the file compared with the commit: T1 (removed `step.Note = …`), T2
(`planned.Count == 0`), T3 (removed the `ValueKind` check), T4 (`"OG"`), C1 (removed
`step={'any'}`), C2 (dropped `note` from the body), C3 (removed `onKeyDown`) and C4 (dropped
`!== p.value`) all fail as in round 1.

Round 1 findings:

- #1 fixed (3ff272f): `GetRest` reads the rest step in one place; the title
  `"saccharification rest"` is written once. T4's `"Measure OG"` lookup is used once, so it
  rightly stays inline.
- #2 fixed (00e1905): the four places read `mashIn.planned[0].value`; the test's own inputs
  (3.9, 4.5, 75, the note) stay literal.
- #3 fixed (04f08a7): T4 reads the batch once and takes the step from `batch.Steps`.
- #4 fixed (04c9e26): "saves a changed actual with Enter and marks the step".
- #5 withdrawn at the user's request: `"og"` is the name of a step source and a planned key,
  not a value, and T4 already fails when the two sides disagree.

| # | Axis | Severity | Where | Finding | Why it matters | Learn more |
|---|---|---|---|---|---|---|
| 6 | Standards | nice to have | `app/api.Tests/Features/Batches/BatchEndpointsTests.cs:464` | `GetRest` takes the whole `BatchResponse created`, but uses only its `Id`; `GetBatch` next to it takes `long id`. | Asking for only what a helper uses lets it work with any batch id (from `GetBatch`, a list, a second batch), and matches its neighbour. | |

Done well:

- `GetRest` is an expression-bodied `static` helper like `PatchStep`'s neighbours, and its name
  says which step the tests use.
- The fixture value is read where it means "the planned value", and only there.

Verdict: ready to ship

## Round 3 · 2026-12-06 · 8e24c1a

Checks: `dotnet build -warnaserror` ok (0 warnings) · `dotnet format --verify-no-changes` ok ·
`dotnet test` 29 passed. Only `BatchEndpointsTests.cs` changed (8e24c1a); the web side is as in
round 2.

Round 2 findings:

- #6 fixed: `GetRest(HttpClient client, long id)` takes the batch id, like `GetBatch`; its five
  callers pass `created.Id`.

No new findings.

Verdict: ready to ship
