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
