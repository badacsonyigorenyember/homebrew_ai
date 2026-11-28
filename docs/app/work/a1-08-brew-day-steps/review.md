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
