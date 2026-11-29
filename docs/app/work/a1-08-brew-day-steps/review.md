# Review: a1-08 · Brew-day step generator

## Round 1 · 2026-11-28 · d9e0ea2 + uncommitted `BatchEndpoints.cs`

Checks: `dotnet build` ok (0 warnings) · `dotnet format --verify-no-changes` ok ·
`dotnet test` **4 failed**, 10 passed (all four create a batch from the fixture and get 400
instead of 201) · the language server was not run; the build's 0 warnings cover the compiler's
diagnostics.

Step 4 (`BatchEndpoints.cs`) is staged but not committed.

| AC | Met | How checked |
|---|---|---|
| AC1 | **no** | `POST /api/batches` for recipe 1155 on the stack answers 400 (finding 1), so no steps are made. With finding 1 fixed in a copy of your two files (outside the repo), `Generate` returns 13 steps for the fixture: Sparge water salts is missing (finding 2). |
| AC2 | yes, in `Generate` | Same patched copy, additions Cascade (15) before Columbus (60): *Add Columbus boil.additions[1]*, then *Add Cascade boil.additions[0]*. You call `Index()` before sorting, so each source keeps its place in the `process`. It cannot be reached through the API until finding 1 is fixed. |
| AC3 | yes, in `Read`; hidden in the API | Patched copy, fixture without `strike_l`: `$.mash.volumes`, *missing required properties including: 'strike_l'*. On the stack, a recipe copy without `strike_l` (deleted again) answered 400 about `'whirlpool_additions'` instead. Postgres keeps `boil` before `mash` in a `jsonb` object, so the boil error comes first. |
| AC4 | **no** | No batch can be created (finding 1). In the patched copy, every source exists in the fixture except `mash.volumes.pre_boil_volume` (finding 3). |

The stack is as it was: 0 batches, and the recipe copy is deleted.

| # | Axis | Severity | Where | Finding | Why it matters | Learn more |
|---|---|---|---|---|---|---|
| 1 | Spec | must fix | `app/api/Features/Batches/BrewProcess.cs:21` | The property is named `WhirlpoolAdditions`, so the naming policy looks for the key `whirlpool_additions`. The `process` calls it `whirlpool`. Measured on the stack: *The recipe's process cannot be read at $.boil, JSON deserialization for type 'HomebrewApp.Features.Batches.ProcessBoil' was missing required properties including: 'whirlpool_additions'.* | Every batch creation fails with 400; this is what breaks the four tests. It also shows the strict options working: a wrong name fails loudly instead of quietly giving an empty list. A record's property names are not free to choose: with `SnakeCaseLower` each one *is* a JSON key. | [Customize property names, "Use a built-in naming policy"](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/customize-properties#use-a-built-in-naming-policy) |
| 2 | Spec | must fix | `app/api/Features/Batches/BrewDaySteps.cs:13-19` | The salts block adds only *Strike water salts*. The *Sparge water salts* step (each salt's `SpargeG`, source `water.salts`) is missing. | AC1 lists both steps; without it the brewer has no planned grams for the sparge water (12.1 g gypsum, 0.5 g calcium chloride for 1155). | lesson step 3c |
| 3 | Spec | must fix | `app/api/Features/Batches/BrewDaySteps.cs:61` | The pre-boil step's source is `mash.volumes.pre_boil_volume`; the key is `mash.volumes.preboil_l`. The value itself is read correctly (26 L), only the path is wrong. | AC4: a source must point at a value that exists, so planned and actual can be compared later (F4.4). A source is a hand-typed string the compiler cannot check, so copy it from the key you read on the same line. | lesson step 3f |
| 4 | Standards | nice to have | `app/api/Features/Batches/BrewDaySteps.cs:88` | The title `measure OG` starts lower case; every other generated title is capitalised (`Chill`, `Pitch …`). | The checklist shows titles as they are. | — |
| 5 | Standards | nice to have | `app/api/Features/Batches/BrewDaySteps.cs:33` | `mashSteps` holds one mash step per loop pass. | A singular name (`mashStep`, like `addition` below it) says what the variable holds. | — |
| 6 | Standards | nice to have | `app/api/Features/Batches/BatchEndpoints.cs:20-26`, `BrewDaySteps.cs:98-99` | `CreateBatchRequest` was reformatted (attributes moved to their own lines), which the ticket doesn't need. Two empty lines sit before `return steps;`. | Unrelated changes make the review diff longer to read. | — |

Done well:
- **`Index()` before `OrderByDescending`** (AC2): the sort is right, and so are the sources, which is the subtle part.
- **`Read` with all three options and the `?? throw`**: finding 1 shows the result. A naming mistake became a clear 400 naming the type and the key, not a checklist with no whirlpool step.
- **A `try` around `Read` only, with `Generate` and the steps added inside the existing transaction**: one batch, its items and its steps are saved together or not at all.

Verdict: fixes needed

## Round 2 · 2026-11-29 · 98db173

Checks: `dotnet build` ok (0 warnings) · `dotnet format --verify-no-changes` ok · `dotnet test`
14 passed, 0 failed · nothing of the ticket uncommitted.

Round 1:

| # | Status |
|---|---|
| 1 | fixed: `ProcessBoil.Whirlpool` reads `boil.whirlpool` |
| 2 | fixed: *Sparge water salts* follows *Strike water salts* |
| 3 | fixed: source `mash.volumes.preboil_l` |
| 4 | fixed: `Measure OG` |
| 5 | fixed: `mashStep` |
| 6 | partly: the empty lines are gone; `CreateBatchRequest` is still reformatted (one parameter per line). Harmless, left to you. |

| AC | Met | How checked |
|---|---|---|
| AC1 | yes | On the stack, `POST /api/batches` for recipe 1155 → 201, batch with 14 `batch_step` rows, positions 0–13: Strike water salts, Sparge water salts, Heat strike water, Mash in, saccharification rest, mash-out, Sparge, Pre-boil volume, Boil, Add Columbus, Whirlpool Citra, Chill, Measure OG, Pitch SafAle US-05. Each has phase `brew_day`, `step_date` 2026-12-05, `actual` `{}`, not pinned, not ticked. Position 2's `planned`: `[{"key": "strike_l", "unit": "L", "label": "Strike water", "value": 11.1}, {"key": "strike_c", "unit": "°C", "label": "Temperature", "value": 72.7}]`. |
| AC2 | yes | A copy of 1155 with Cascade (15 min) put before Columbus in `boil.additions`: position 9 *Add Columbus* `boil.additions[1]`, position 10 *Add Cascade* `boil.additions[0]`. |
| AC3 | yes | A copy of 1155 without `strike_l`: 400, `application/problem+json`, detail *The recipe's process cannot be read at $.mash.volumes, JSON deserialization for type 'HomebrewApp.Features.Batches.MashVolumes' was missing required properties including: 'strike_l'.* |
| AC4 | yes | Every saved source other than `chill` and `og` was looked up in the batch's own `process` with `#>`: none missing. The same query flags `mash.volumes.pre_boil_volume` and `fermentation.pitch[1]` as missing, so an empty result is real. |

The two batches and two recipe copies were deleted afterwards: 0 batches, 0 steps, no recipe
above id 1489.

No new findings.

Done well:
- **Every round 1 finding fixed, the nice-to-haves too**, each in the place it was found, without
  changes beyond them.
- **The commits are green one by one**: the generator fix landed before the endpoint change that
  depends on it.

Verdict: ready for tests

# Test review

## Round 1 · 2026-11-29 · dd5ca9e + staged `BrewDayStepsTests.cs` (T6)

Checks: `dotnet format --verify-no-changes` **1 error** (`BrewDayStepsTests.cs:25`, whitespace) ·
`dotnet build -warnaserror` ok (0 warnings) · `dotnet test` 20 passed, 0 failed.

T1–T5 are committed, one commit each. T6 is staged but not committed: the pre-commit hook runs
`dotnet format` and refuses it (finding 1).

| AC | Covered by | How checked |
|---|---|---|
| AC1 | T1, T2 | Breaks below: both fail |
| AC2 | T4 | Break below: fails |
| AC3 | T5 | Break below: fails |
| AC4 | T1 (sources), T6 (saved) | Breaks below: T6 fails on wrong JSON names; passes on a wrong date (finding 3) |

Break-the-code check: on a copy of `app/` and `db/` outside the repo; each file copied back
after its break and compared with `cmp`. Your files were not touched (`git diff app/api/` empty).

| Test | Broke | Failed? |
|---|---|---|
| T1 | pre-boil source back to `mash.volumes.pre_boil_volume` | yes, *Collections differ* at pos 7 |
| T2 | sparge salts read `StrikeG` | yes, pos 2: `7.2` instead of `12.1` |
| T3 | `Salts.Count > 0` → `>= 0` | yes, pos 0: *Strike water salts* appears |
| T4 | `.OrderByDescending(…)` removed | yes, pos 0: *Add Cascade* first |
| T5 | `RespectRequiredConstructorParameters = false` in `Read` | yes, *No exception was thrown* |
| T6 | `, JsonSerializerOptions.Web` removed from `Serialize` | yes, *missing required properties including: 'key', 'label', 'value', 'unit'* |
| T6 | `Phase = "fermentation"` | yes, but at the status check (500): the table's check constraint refuses it before your assert runs |
| T6 | `StepDate = request.BrewDate?.AddDays(1)` | **no**, passed |

| # | Axis | Severity | Where | Finding | Why it matters | Learn more |
|---|---|---|---|---|---|---|
| 1 | Standards | must fix | `app/api.Tests/Features/Batches/BrewDayStepsTests.cs:25` | `dotnet format --verify-no-changes` fails: the two properties of `s_plannedOptions` share one line; the formatter wants each on its own line. | The hook refuses the commit, so T6 cannot be committed, and Ship's checks fail. `dotnet format` in `app/` fixes it for you. | [dotnet format](https://learn.microsoft.com/dotnet/core/tools/dotnet-format) |
| 2 | Standards | should fix | `app/api.Tests/Features/Batches/BrewDayStepsTests.cs:16-17` | T6 went into `BrewDayStepsTests`, which became `[Collection(nameof(ApiCollection))]` with the `ApiFactory`. The lesson put it in `BatchEndpointsTests`, and kept this class plain. | A collection fixture is created before any test of the collection runs, so T1–T5 now need Docker and the database container although they never use it. Measured: with the container unable to start (the copy had no `db/` at first), all five unit tests failed with `FileNotFoundException` from `ApiFactory.InitializeAsync`, before reaching any assert. Keep unit tests in a plain class and endpoint tests with the endpoint's other tests: move T6 (with `s_plannedOptions` and its usings) to `BatchEndpointsTests.cs` and put the class back as it was. | [xUnit: Collection fixtures](https://xunit.net/docs/shared-context) |
| 3 | Spec | should fix | `app/api.Tests/Features/Batches/BrewDayStepsTests.cs:182-185` | The `Assert.All` checks only `Phase`; the lesson's second assert, the step's `StepDate` against the request's brew date, is missing. | The ticket's scope says each step is dated with the brew date. Measured: saving the day after still passes T6, so nothing guards it. (The phase is also guarded by the table's check constraint, which is why that break failed even earlier.) | test lesson 7e |
| 4 | Standards | nice to have | `app/api.Tests/Features/Batches/BrewDayStepsTests.cs:189` | T6 does not delete its batch at the end, as `CreateBatch_FromRecipe_CopiesItems` does. | The batch stays in the shared container for the tests that run after it. No test fails today because the ones that count batches empty the table first, but the next one may not. | test lesson 7e |
| 5 | Standards | nice to have | `app/api.Tests/Features/Batches/BrewDayStepsTests.cs:97,119,121` | In T3 and T4 the list of steps is named `step` (T1 and T2 call it `steps`), and T4's tuple has `source` in lower case next to `Title`. | Same as round 1's `mashSteps`: a name that says what it holds, written the same way everywhere. | — |

Behaviour, need and reliability: every test checks what the brewer gets (titles, sources,
values, order, the error), not how `Generate` builds it; none duplicates another (T6's titles
and sources overlap T1, but T6 compares against `Generate`, so it tests the saving, not the
list); no test depends on time, order between tests, randomness or the network.

Done well:
- **Every break from the lesson is caught, with a message that says what went wrong**: the
  tuples make *Collections differ* point at the exact step and value.
- **T3 and T4 build their input with `with` from the real fixture**, so each test changes only
  what it is about.
- **T6 reads `planned` with the strict options**: removing `.Web` fails it, as it should.

Verdict: fixes needed

## Round 2 · 2026-11-29 · 61ed285

Checks: `dotnet format --verify-no-changes` ok · `dotnet build -warnaserror` ok (0 warnings) ·
`dotnet test` 20 passed, 0 failed · nothing of the ticket uncommitted.

Round 1:

| # | Status |
|---|---|
| 1 | fixed: the formatter passes; T6 is committed (95b7de4) |
| 2 | fixed: T6 is in `BatchEndpointsTests`, and `BrewDayStepsTests` is a plain class again. Measured: with no `db/`, so no container, the five unit tests still pass |
| 3 | fixed: `Assert.All` also checks `StepDate` |
| 4 | fixed: T6 deletes its batch |
| 5 | partly: `steps` in T3 and T4; T4's tuple still says `source` in lower case. Harmless, left to you. |

| AC | Covered by | How checked |
|---|---|---|
| AC1 | T1, T2 | Breaks below: both fail |
| AC2 | T4 | Break below: fails |
| AC3 | T5 | Break below: fails |
| AC4 | T1 (sources), T6 (saved) | Breaks below: both fail |

Break-the-code check: on a fresh copy of `app/` and `db/` outside the repo, each file copied
back after its break and compared with `cmp`; `git diff app/api/` empty.

| Test | Broke | Failed? |
|---|---|---|
| T1 | pre-boil source `mash.volumes.pre_boil_volume` | yes, *Collections differ* |
| T2 | sparge salts read `StrikeG` | yes, *Collections differ* |
| T3 | `Salts.Count >= 0` | yes, *Collections differ* |
| T4 | `.OrderByDescending(…)` removed | yes, *Collections differ* |
| T5 | `RespectRequiredConstructorParameters = false` in `Read` | yes, *No exception was thrown* |
| T6 | `, JsonSerializerOptions.Web` removed | yes, *missing required properties including: 'key', 'label', 'value', 'unit'* |
| T6 | `StepDate = request.BrewDate?.AddDays(1)` | yes, *Assert.All() Failure: 14 out of 14 items* |

No new findings.

Done well:
- **Each round 1 finding fixed where it was found**, with the move of T6 done whole: options,
  usings and test together, and the unit test class back to plain.
- **The break that slipped through last round is now caught**, on every one of the 14 steps.

Verdict: ready to ship
