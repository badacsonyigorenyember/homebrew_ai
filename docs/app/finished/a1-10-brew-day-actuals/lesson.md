# Lesson: a1-10 · Actual values and notes

## What you will build

A brew-day step stops being only a tick box. Tapping its row opens a small form under it: one
number field per planned value (it starts with the planned number), and a note. Save writes them
through the a1-09 `PATCH`, the row then says "differs from plan" when a number is not the
planned one, and the actual gravity of *Measure OG* shows in the header as **Measured OG**,
beside the planned OG.

It is done when:

- **AC1** Changing the rest temperature to 67 saves it, the step shows "differs from plan", and a
  reload keeps both.
- **AC2** A note is saved and shown.
- **AC3** An unknown key or a non-number gives 400 with a field message.
- **AC4** Enter saves, Escape cancels and restores the old values.
- **AC5** Entering an OG on the measure-OG step shows it in the header.

The ACs are proven by tests written after the review (`test-lesson.md`); in this lesson you
check them by hand, in steps 12 to 15.

**How the pieces fit.**

```
BatchPage (/batches/:id)
  useBatch(id) ──► GET /api/batches/{id}: each step now has actual + note,             steps 2, 4
  │                                       the batch has measuredOG
  ├─ BatchNumbers   OG · Measured OG · FG · ABV · IBU · SRM, one KeyNumber each        steps 8, 9
  └─ BrewDayChecklist
       StepItem: [tick box] [row button: title, planned, note, "differs from plan"]  step 11
         tap the row ──► expanded ──► StepEditor (a form, its own state)            step 10
           Save / Enter ──► useSaveStep ──► PATCH …/steps/{stepId} {actual, note}    steps 3, 7
                            400 with a field message for a bad key or value
             success: the batch is fetched again, then the form closes
           Cancel / Escape ──► the form closes; its state is thrown away
```

The database keeps planned and actual apart: `planned` is the list a1-08 wrote, `actual` a
`jsonb` object from key to number (`{"temp_c": 67, "minutes": 60}`), empty until you save. The
API only lets in keys that the step's `planned` has, and only numbers. "Differs from plan" and
the measured OG are read from those two columns; nothing is computed.

Measured 2026-12-05 with SDK 10.0.115 and your Node 26.13.0, in a scratch copy of `app/` (outside
the repo) running against your stack: Claude built the design below there, and every output and
error message quoted in this lesson comes from that run. The trial batch it made is deleted.

| Thing | Value | Note |
|---|---|---|
| Batches on your stack | 5 (numbers 1 to 5) | yours; the trial batch in step 2 gets number 6. Step 16 deletes only `Trial%` names |
| Recipe 1155's rest step | *saccharification rest*: Temperature 66.5 °C · Time 60 min | AC1's "rest temperature" |
| Salt keys in the 53 brewable recipes | `baking soda`, `calcium chloride`, `gypsum` | keys with a space: step 10 explains why the form does not use them as field names |
| API tests today | 25 passed | web tests: 18 passed |

What the API sends once steps 2 to 4 are built (measured with curl; shortened):

- a step in `GET /api/batches/16`: `{"id": 131, "position": 4, "title": "saccharification rest",
  "planned": [{"key": "temp_c", "label": "Temperature", "value": 66.5, "unit": "°C"}, …],
  "actual": {}, "note": null, "doneAt": null}`; the batch has `"og": 1.0402, "measuredOG": null`.
- `PATCH /api/batches/16/steps/131` with `{"actual": {"temp_c": 67, "minutes": 60}}`: the step
  with `"actual": {"temp_c": 67, "minutes": 60}`.
- with `{"actual": {"temp": 67}}`: 400, `application/problem+json`,
  `"errors": {"Actual.temp": ["The step has no planned value 'temp'."]}`.
- with `{"actual": {"temp_c": "67"}}`: 400, `"errors": {"Actual.temp_c": ["Must be a number."]}`.
- `PATCH …/steps/139` (Measure OG) with `{"actual": {"og": 1.046}}`: the GET then says
  `"measuredOG": 1.046`.

## Steps

1. **Check where you are.**

   **Do:** from the repo root, `git branch --show-current` and `git status`.

   **Why:** the work belongs on the ticket's branch, and a clean start keeps the review diff to
   this ticket.

   **Check yourself:** the branch is `a1-10-brew-day-actuals`; `git status` shows only this
   lesson's folder as committed, nothing changed.

   No commit.

2. **Send each step's actual values and note**, in `app/api/Features/Batches/BatchEndpoints.cs`.

   The GET and the PATCH answer each step with its `actual` (key to number, `{}` when nothing is
   saved yet) and its `note` (`null` when there is none), so the UI can fill the form and mark a
   difference.

   **The record.** The step's answer gets two more fields after its planned values: the actual
   values as a dictionary from key to number, and the note, which may be missing.

   <details>
   <summary>Details</summary>

   **Do:** in `BatchStepResponse`, between `Planned` and `DoneAt`: `Actual`
   (`Dictionary<string, decimal>`) and `Note` (`string?`).

   **Why:** a `Dictionary` becomes a JSON object, `{"temp_c": 67}`, which is what the column holds
   and what the UI looks values up in by key. Dictionary keys are written as they are; the
   camel-case naming of the web options changes property names only
   ([Customize property names](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/customize-properties)).
   Measured: `calcium chloride` stays `calcium chloride`. `Actual` is not nullable: "nothing saved"
   is the empty object, as the column's default `'{}'` says.

   **Watch out:** the build now fails in `ToStepResponse`: *error CS7036: There is no argument
   given that corresponds to the required parameter …*. Expected; the next part fixes it.

   </details>

   **Reading the two columns.** Two small methods read a step's JSON text back into C#: one gives
   the planned list (what `ToStepResponse` does inline today), the other the actual values, an
   empty dictionary when the text says `null`. `ToStepResponse` uses both and passes the note
   through.

   <details>
   <summary>Details</summary>

   **Do:** below `ToStepResponse`, two private static one-expression methods:
   - `ReadPlanned(BatchStep step)` returning `List<PlannedValue>`: the `JsonSerializer.Deserialize`
     call with `?? []` that `ToStepResponse` has now, moved here;
   - `ReadActual(BatchStep step)` returning `Dictionary<string, decimal>`: the same with
     `Dictionary<string, decimal>` as the type and `step.Actual` as the text.

   In `ToStepResponse`, `ReadPlanned(step)`, `ReadActual(step)` and `step.Note` in the record's
   order.

   **Why:** step 3 needs the planned list again (to check the keys) and step 4 the actual values
   again (for the measured OG). A name says what the line does, and the JSON options are written
   in one place per column, so the reading can never differ between two callers.

   </details>

   **Check yourself:** `dotnet build`: no warnings; `dotnet test`: 25 passed. With the API
   running, make a trial batch from recipe 1155:
   `curl -s -H 'Content-Type: application/json' -d '{"recipeId": 1155, "name": "Trial actuals", "brewDate": "2026-12-05"}' http://localhost:5080/api/batches`
   and note its `id`. `curl -s http://localhost:5080/api/batches/<id>` shows `"actual": {}` and
   `"note": null` on every step. Note the ids of *saccharification rest* and *Measure OG*; steps 3
   and 4 use them.

   **Commit:** `git add app/api/Features/Batches/BatchEndpoints.cs`, message
   `Send each step's actual values and note`.

3. **Save actual values and a note through the PATCH**, in `BatchStep.cs` and
   `BatchEndpoints.cs`.

   **Read first (about 30 minutes, in this order).**
   - [Web defaults for JsonSerializerOptions](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/configure-options#web-defaults-for-jsonserializeroptions):
     the three options in the list; find `NumberHandling`. 3b is about it.
   - [`JsonElement`](https://learn.microsoft.com/dotnet/api/system.text.json.jsonelement): the
     summary, then the `ValueKind` property and the `TryGetDecimal` and `GetDecimal` methods.
   - [Named and optional arguments, "Optional arguments"](https://learn.microsoft.com/dotnet/csharp/programming-guide/classes-and-structs/named-and-optional-arguments#optional-arguments):
     the first two paragraphs.
   - [`TypedResults.ValidationProblem`](https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.http.typedresults.validationproblem):
     the `errors` parameter; and the endpoint example under
     [Validate with a Minimal API](https://learn.microsoft.com/aspnet/core/blazor/forms/validation-advanced#validate-with-a-minimal-api),
     which builds `Dictionary<string, string[]> errors = [];` exactly as 3c does.

   **3a. Let the code change `Actual` and `Note`.**

   **Do:** in `BatchStep.cs`, change the accessor of `Actual` and of `Note` from `init` to `set`.
   Only those two.

   **Why:** the same reason `DoneAt` got its `set` in a1-09: these are the next columns the app
   changes on an existing row. Measured with `init`, 3d's assignment fails to build: *error
   CS8852: Init-only property or indexer 'BatchStep.Actual' can only be assigned in an object
   initializer, or on 'this' or 'base' in an instance constructor or an 'init' accessor.*

   **Check yourself:** `dotnet build`: no warnings.

   **3b. The request record gets `Actual` and `Note`.**

   **Do:** `UpdateStepRequest` gets three parameters, each with a default value of `null`
   (written `= null` after the name): `Done` (`bool?`, as now), `Actual`
   (`Dictionary<string, JsonElement>?`) and `Note` (`string?`). Put each parameter on its own
   line.

   **Why:** a PATCH names only what changes (a1-09's 3b), so all three are nullable: the checklist
   still sends only `{"done": true}`, and the form sends only `actual` and `note`. The default
   values make each parameter **optional** in C# too: your a1-09 tests call
   `new UpdateStepRequest(true)` and keep building, and the test lesson can write
   `new UpdateStepRequest(Note: "…")` (a *named* argument). Measured without the defaults:
   *error CS7036: There is no argument given that corresponds to the required parameter 'Actual'
   of 'UpdateStepRequest.UpdateStepRequest(bool?, Dictionary<string, JsonElement>?, string?)'*,
   in the test project.

   Why `JsonElement` and not `decimal`: AC3 wants a **field message** for a non-number, and the
   JSON reading runs before your code. With `Dictionary<string, decimal>`, two things go wrong,
   both measured. ASP.NET Core reads JSON with the web defaults, whose `NumberHandling` is
   `AllowReadingFromString`, so `"67"` (a string) is quietly taken as 67. And `"abc"` fails the
   whole body (*The JSON value could not be converted to System.Decimal. Path: $.temp_c*),
   answered as a 400 *Failed to read parameter "UpdateStepRequest request" from the request body
   as JSON.* with no `errors` field. A `JsonElement` is the raw JSON value, not yet turned into a
   C# type: reading always succeeds, and 3c looks at each value itself.

   **Check yourself:** `dotnet build`: no warnings; `dotnet test`: 25 passed.

   **3c. Check the actual values against the plan.**

   **Do:** a private static method `ActualErrors(Dictionary<string, JsonElement> actual,
   List<PlannedValue> planned)` returning `Dictionary<string, string[]>`. Its body:
   - `Dictionary<string, string[]> errors = [];`
   - a `foreach` over `actual` that takes each entry apart into `key` and `value` (write the loop
     variable as `var (key, value)`);
   - inside it, an `if`: when no planned value has this key (`planned.Any(p => p.Key == key)`,
     negated), set `errors[$"Actual.{key}"]` to a one-message array, the text
     `$"The step has no planned value '{key}'."`;
   - an `else if`: when `value.ValueKind` is not `JsonValueKind.Number` **or**
     `value.TryGetDecimal(out _)` is false, set the same key to `["Must be a number."]`;
   - after the loop, `return errors;`.

   **Why:** a *validation problem* is a 400 whose JSON has an `errors` object from a field name to
   its messages, the shape your `NewBatchForm` already reads for the create form. Both checks
   collect into one dictionary, so a body with two bad keys answers both at once (measured:
   `{"Actual.temp_c": ["Must be a number."], "Actual.foo": ["The step has no planned value
   'foo'."]}`). The key `Actual.temp_c` names the field like the framework's own validation does
   (`Name`, `BrewDate` in your create test), with the step's key after the dot.

   `var (key, value)` is *deconstruction*: a `KeyValuePair` splits into its two parts, so the
   body reads `key` instead of `entry.Key`. `ValueKind` says which kind of JSON value it is:
   `"67"` is `String`, `null` is `Null`, and only `Number` passes (both measured, AC3). A JSON
   number can still be too big for `decimal`: `TryGetDecimal` returns false for it instead of
   throwing (measured: `1e400` answers *Must be a number.*). `out _` throws the number away: here
   you only need the yes or no; 3d reads the value once everything is known to be fine.

   **Watch out:** `TryGetDecimal` on a value that is **not** a number throws
   `InvalidOperationException` instead of returning false. The `ValueKind` check comes first, and
   `||` stops at the first true part, so `TryGetDecimal` is never called on a string.

   **Check yourself:** `dotnet build`: no warnings (the method is unused until 3d; a private
   unused method is no warning).

   **3d. Save the actual values, or answer 400.**

   **Do:**
   - `UpdateStep`'s return type becomes `Results<Ok<BatchStepResponse>, ValidationProblem,
     ProblemHttpResult>`; in `MapBatchEndpoints`, the PATCH route gets
     `.ProducesValidationProblem()` before its `.ProducesProblem(…)`, as `CreateBatch` has;
   - after the `Done` block, an `if` on `request.Actual is not null` whose body:
     - takes `var errors = ActualErrors(request.Actual, ReadPlanned(step));`
     - when `errors.Count > 0`, returns `TypedResults.ValidationProblem(errors)`;
     - `var actual` = `request.Actual.ToDictionary(…)` with the key as the key and
       `a.Value.GetDecimal()` as the value (two lambdas taking `a`);
     - sets `step.Actual` to `JsonSerializer.Serialize(actual, JsonSerializerOptions.Web)`.

   **Why:** `Results<…>` lists every answer the handler can give; a `ValidationProblem` that is
   not in the list does not build (measured: *error CS0029: Cannot implicitly convert type
   'Microsoft.AspNetCore.Http.HttpResults.ValidationProblem' to
   'Microsoft.AspNetCore.Http.HttpResults.Results<…Ok<…BatchStepResponse>, …ProblemHttpResult>'*).
   The return comes **before** `SaveChangesAsync`, so a bad request writes nothing, even when the
   same body also had a `done`: the tracked step was changed in memory only. Once every value is
   known to be a fitting number, `GetDecimal` cannot fail, and the dictionary is written back as
   the `jsonb` text, with the same options as the planned values.

   The whole object is replaced: what you send is the step's actual values from now on. The form
   always sends every planned key (step 10), so nothing is lost; `{"actual": {}}` empties it
   again (measured), which means "as planned".

   **Check yourself:** `dotnet build`: no warnings.

   **3e. Save the note.**

   **Do:** after the actual block, an `if` on `request.Note is not null` that sets `step.Note` to
   `null` when the note is empty or only spaces (`string.IsNullOrWhiteSpace`), and otherwise to
   the note with the spaces at both ends removed (`Trim()`), as a ternary.

   **Why:** `null` already means "not sent, leave it", so the UI needs another way to remove a
   note: an empty text. Storing that as `null` keeps one meaning for "no note" in the database,
   and the row (step 11) can show the note whenever it is not `null`. Measured: `"  Mash pH 5.3  "`
   is saved as `Mash pH 5.3`; `""` makes it `null`.

   **Check yourself:** `dotnet build`: no warnings; `dotnet test`: 25 passed. With the API
   running and the step 2 batch, PATCH the rest step (`<id>` and `<rest>` from step 2):
   `curl -s -X PATCH -H 'Content-Type: application/json' -d '{"actual": {"temp_c": 67, "minutes": 60}}' http://localhost:5080/api/batches/<id>/steps/<rest>`
   answers the step with `"actual": {"temp_c": 67, "minutes": 60}`. Then the same with:
   - `{"note": "  Mash pH 5.3  "}`: `"note": "Mash pH 5.3"`, and the actual values unchanged;
   - `{"actual": {"temp": 67}}` and `{"actual": {"temp_c": "67"}}`: 400 with the two messages at
     the top of this lesson (AC3); add `-i` to see `Content-Type: application/problem+json`.

   **Commit:** `git add app/api/Features/Batches/BatchStep.cs app/api/Features/Batches/BatchEndpoints.cs`,
   message `Save a step's actual values and note`.

4. **The batch's measured OG**, in `BatchEndpoints.cs`.

   **Read first (about 10 minutes).**
   - [`Dictionary.TryGetValue`](https://learn.microsoft.com/dotnet/api/system.collections.generic.dictionary-2.trygetvalue):
     the remarks and the example.
   - [The `out` parameter modifier, "Calling a method with an out argument"](https://learn.microsoft.com/dotnet/csharp/language-reference/keywords/method-parameters#out-parameter-modifier):
     the example with `out var`.

   **4a. The field.**

   **Do:** in `BatchDetailResponse`, right after `OG`, a `MeasuredOG` (`decimal?`).

   **Why:** "beside the planned OG", in the JSON too. It is nullable: before you measure, there is
   no measured OG. The web naming makes it `measuredOG` in the JSON (measured), which is the
   name the UI's type uses in step 6.

   **Watch out:** `GetBatch` does not build until 4c passes the value (*CS7036* again). Expected.

   **4b. Find it.**

   **Do:** a private static method `MeasuredOG(List<BatchStep> steps)` returning `decimal?`:
   - `var ogStep` = the one step whose `Source` is `"og"`, or `null` (`SingleOrDefault`);
   - an `if`: when `ogStep is null` **or** `ReadActual(ogStep).TryGetValue("og", out var og)` is
     false, `return null;`
   - after it, `return og;`.

   **Why:** the source `og` is what a1-08 gave the *Measure OG* step, and its planned key is `og`
   (`BrewDaySteps.cs`): the step is found by what it **is**, not by its title or position, which
   M3 lets you change. `TryGetValue` answers "is the key there?" and, through `out var og`, gives
   its value in the same call. After the `if`, the compiler knows `og` was set, because the only
   way past it is `TryGetValue` returning true. Nothing is computed: the measured OG is the number
   you typed (F4.11), so this is a lookup, not brewing maths.

   **4c. Send it.**

   **Do:** in `GetBatch`'s `new BatchDetailResponse(…)`, after `batch.OG`: `MeasuredOG(batch.Steps)`.

   **Why:** `batch.Steps` already holds the brew-day steps (the filtered include from a1-09), and
   *Measure OG* is one of them.

   **Check yourself:** `dotnet build`: no warnings; `dotnet test`: 25 passed. The GET of your
   trial batch says `"measuredOG": null`; after
   `curl -s -X PATCH -H 'Content-Type: application/json' -d '{"actual": {"og": 1.046}}' http://localhost:5080/api/batches/<id>/steps/<og>`
   it says `"measuredOG": 1.046`, after `"og": 1.0402`.

   **Commit:** `git add app/api/Features/Batches/BatchEndpoints.cs`, message
   `Send the batch's measured OG`.

5. **Extract `readJson` in `api.ts`**: one place for "fail on an error status, else read the
   JSON".

   **Read first (about 5 minutes).**
   - [TypeScript — Generics, "Hello World of Generics"](https://www.typescriptlang.org/docs/handbook/2/generics.html#hello-world-of-generics):
     the `identity<Type>` example; it is the C# `T` you know.

   **Do:** above `fetchBatches`, not exported:
   `async function readJson<T>(response: Response, failure: string): Promise<T>`. Its body: an
   `if` that throws `new Error(…)` with a template literal of `failure`, `: ` and
   `response.status` when the response is not `ok`; then `return response.json();`.

   Then replace these five copies of the same three lines (the `if (!response.ok)` block and the
   `return response.json();` after it) with `return readJson(response, '…');`, passing each one's
   own words without the colon:

   | Place in `app/web/src/features/batches/api.ts` | `failure` |
   |---|---|
   | lines 116-120, `fetchBatches` | `'Loading the batches failed'` |
   | lines 126-130, `fetchBrewableRecipes` | `'Loading the recipes failed'` |
   | lines 144-148, `createBatch`, after its problem-details check, which stays | `'Creating the batch failed'` |
   | lines 158-162, `fetchBatch`, after its 404 check, which stays | `'Loading the batch failed'` |
   | lines 178-182, `tickStep` | `'Saving the step failed'` |

   **Why:** five copies of one rule, and step 7 would add a sixth. Behind a name, the rule ("an
   error status becomes an `Error` naming it") lives in one place, and each fetch function shows
   only what is its own: the URL, the method, the 404 or problem-details answer. The messages stay
   word for word, so a1-09's test for *Saving the step failed: 502* still passes. `T` is filled in
   from each caller's return type (`Promise<BatchSummary[]>` and so on), so you do not write
   `readJson<BatchSummary[]>`; measured, the type check passes without it. The problem-details
   check is **not** folded in: only `createBatch` needs it, and adding it to the GETs would change
   their error messages.

   **Check yourself:** `npm run typecheck`, `npm run lint` and `npm test -- --run` (18 passed).
   `grep -n "response.ok" src/features/batches/api.ts` finds one line, inside `readJson`.

   **Commit:** `git add app/web/src/features/batches/api.ts`, message
   `Read API answers through one function`.

6. **The new fields in the UI's types**, and the test data they break.

   **Do:**
   - in `api.ts`, `BatchStep` gets `actual` (`Record<string, number>`) and `note`
     (`string | null`) between `planned` and `doneAt`; `BatchDetail` gets `measuredOG`
     (`number | null`) after `og`;
   - in `batchPage.test.tsx`, `mashIn` and `boil` each get `actual: {}` and `note: null`, and
     `batch` gets `measuredOG: null`;
   - in `batches.test.tsx`, the `Weissbier` batch gets `measuredOG: null`.

   **Why:** `Record<string, number>` is TypeScript's "object from string keys to numbers", the
   mirror of the C# `Dictionary<string, decimal>`. The test data is typed `BatchStep` and
   `BatchDetail`, so the new fields break it, and it is fixed in the same commit ("change a thing
   together with everything it breaks"). Measured after the type change alone: *error TS2739:
   Type '{ id: number; … doneAt: null; }' is missing the following properties from type
   'BatchStep': actual, note* and *error TS2741: Property 'measuredOG' is missing in type … but
   required in type 'BatchDetail'.* `{}` and `null` are what the API sends for a step nobody has
   edited, so the a1-09 tests keep testing what they did.

   **Check yourself:** typecheck, lint and tests (18 passed).

   **Commit:** `git add app/web/src/features/batches/api.ts app/web/src/features/batches/batchPage.test.tsx app/web/src/features/batches/batches.test.tsx`,
   message `Add actual values, note and measured OG to the types`.

7. **The save mutation in `api.ts`**: `SaveStepRequest`, `saveStep` and `useSaveStep`.

   **Do:**
   - an exported type `SaveStepRequest` with `stepId` (`number`), `actual`
     (`Record<string, number>`) and `note` (`string`);
   - not exported, `async function saveStep(batchId: number, request: SaveStepRequest):
     Promise<BatchStep>`: the same `fetch` as `tickStep` (same URL, `PATCH`, same headers), with
     `body: JSON.stringify(…)` of an object with `actual: request.actual` and `note:
     request.note`; then `return readJson(response, 'Saving the step failed');`
   - exported `useSaveStep(batchId: number)`: the same shape as your `useTickStep`, with
     `SaveStepRequest` and `saveStep`, and the same `onSuccess` that invalidates
     `['batches', batchId]`.

   **Why:** a second mutation, not a wider `useTickStep`: each `StepItem` keeps the tick and the
   save apart, each with its own pending state and error, so a failed save never shows under the
   tick box and the box's optimistic state (a1-09) keeps reading `variables.done`, which a save
   would not have. No problem-details branch: the form checks every value before it sends
   (step 10), so a 400 here is a bug, and the status in the message is enough. Invalidating the
   batch, not only the step, matters here: the measured OG is a field of the batch (AC5).

   **Check yourself:** typecheck and lint pass; nothing uses the hook yet.

   **Commit:** `git add app/web/src/features/batches/api.ts`, message `Add the save-step mutation`.

8. **Extract `KeyNumber` in `BatchNumbers.tsx`**: one name–number pair of the header.

   **Do:** in `src/features/batches/BatchNumbers.tsx`, above `BatchNumbers`, not exported:
   - `type KeyNumberProps` with `label` (`string`) and `value` (`string`);
   - `function KeyNumber({ label, value }: KeyNumberProps)` returning a `<div>` that holds a
     `<dt>` with `className="text-xs text-muted-foreground"` and `{label}`, then a `<dd>` with
     `className="text-lg font-semibold tabular-nums"` and `{value}`.

   Then replace the five `<div>`s inside the `<dl>` with five `KeyNumber`s, in the same order,
   each with its `label` and `value={numberText(…)}`:

   | Place in `BatchNumbers.tsx` | `label` | `value` |
   |---|---|---|
   | lines 14-19 | `OG` | `numberText(batch.og, 3)` |
   | lines 20-25 | `FG` | `numberText(batch.fg, 3)` |
   | lines 26-31 | `ABV %` | `numberText(batch.abv, 1)` |
   | lines 32-37 | `IBU` | `numberText(batch.ibu, 0)` |
   | lines 38-43 | `SRM` | `numberText(batch.srm, 1)` |

   **Why:** the same six lines five times, and step 9 adds a sixth. A component is React's way to
   name a piece of markup: the classes are written once, so the six numbers cannot drift apart.
   `value` is the finished text, not the number: the number of decimals differs per value, and
   the caller already says it with `numberText`. Unexported and in the same file, because only
   `BatchNumbers` uses it, like `ItemGroup` in `BatchRecipe.tsx`.

   **Check yourself:** typecheck, lint, tests (18 passed); the batch page looks as before.

   **Commit:** `git add app/web/src/features/batches/BatchNumbers.tsx`, message
   `Extract the key number of the batch header`.

9. **Show the measured OG in the header.**

   **Do:** in `BatchNumbers`, a `KeyNumber` with `label="Measured OG"` and
   `value={numberText(batch.measuredOG, 3)}` right after the OG one; the `<dl>`'s class
   `sm:grid-cols-5` becomes `sm:grid-cols-6`.

   **Why:** beside the planned OG, as the ticket says: on a phone (`grid-cols-3`) the first row
   reads *OG · Measured OG · FG*, from 640 px all six sit in one row. Three decimals, like the
   planned OG; before you measure it shows `-` (your `numberText`).

   **Check yourself:** typecheck, lint, tests; the trial batch's page shows *Measured OG 1.046*
   (the PATCH from step 4).

   **Commit:** `git add app/web/src/features/batches/BatchNumbers.tsx`, message
   `Show the measured OG in the batch header`.

10. **Write `StepEditor`**, the form under an expanded step, in
    `src/features/batches/StepEditor.tsx`. New and unused until step 11.

    **Read first (about 35 minutes, in this order).**
    - Your own `NewBatchForm.tsx`: the schema, `useForm` with `zodResolver`, `register`, `Field`
      and `FieldError`. This form has the same shape.
    - [React Hook Form — `register`](https://react-hook-form.com/docs/useform/register): the
      options table (`valueAsNumber`), and the "Rules" box: names use dots (`test.0`), and
      "should avoid special characters".
    - [Zod — Numbers](https://zod.dev/api#numbers): `z.number()` refuses `NaN`.
    - [MDN — `<input type="number">`, "step"](https://developer.mozilla.org/en-US/docs/Web/HTML/Reference/Elements/input/number#step):
      the default step is 1, and `any`.
    - [react.dev — Preserving and resetting state](https://react.dev/learn/preserving-and-resetting-state):
      the first section, "State is tied to a position in the render tree", up to the counter that
      starts at 0 again. 10e relies on it.
    - [TanStack Query — Mutations, "Mutation Side Effects"](https://tanstack.com/query/latest/docs/framework/react/guides/mutations#mutation-side-effects):
      the callbacks you can pass to `mutate` itself.

    **10a. The schema and its type.**

    **Do:** at the top of the file, a `const stepSchema = z.object({…})` with two fields:
    `actual`, `z.array(z.number('Enter a number'))`, and `note`, `z.string()`. Below it,
    `type StepValues = z.infer<typeof stepSchema>;`.

    **Why:** the form's values are **an array** of numbers, in the order of `step.planned`, not an
    object keyed by the planned keys. Field names in React Hook Form are paths: a dot means "go
    one level down", and the docs ask you to avoid special characters. Your salt keys are
    `calcium chloride` and `baking soda`, with spaces, and nothing stops a later key from
    holding a dot. `actual.0`, `actual.1` are always safe, and 10c turns them back into keys.
    `'Enter a number'` is the message when a field is empty: an empty number field reads as `NaN`,
    and `z.number()` refuses `NaN`.

    **10b. The props, the mutation and the form.**

    **Do:** `type StepEditorProps` with `batchId` (`number`), `step` (`BatchStep`) and `onClose`
    (a function with no parameters returning `void`, written `() => void`), and
    `export function StepEditor({ batchId, step, onClose }: StepEditorProps)`. Its first lines:
    - `const saveStep = useSaveStep(batchId);`
    - `const form = useForm<StepValues>({…})` with `resolver: zodResolver(stepSchema)` and
      `defaultValues`: `actual` is `step.planned` mapped to, for each planned value `p`,
      `step.actual[p.key] ?? p.value`; `note` is `step.note ?? ''`;
    - `const errors = form.formState.errors;`

    **Why:** "an empty actual means as planned, so the field starts with the planned number": `??`
    takes the saved actual value when there is one and the planned value when the key is missing
    (`undefined`). The note field needs a string, so a missing note starts as `''`. `onClose` is a
    function the parent hands in: the editor says "I am done", and the parent (step 11) decides
    what that means, which is to collapse the step. Default values are read **once**, when the
    form is created; 10e explains why that is exactly right here.

    **10c. Submit.**

    **Do:** inside the component, a function `onSubmit(values: StepValues)`:
    - `const actual` = `Object.fromEntries(…)` of `step.planned` mapped to pairs: for planned value
      `p` at `index`, the array `[p.key, values.actual[index]]`;
    - `saveStep.mutate(…)` with the object `{ stepId: step.id, actual, note: values.note }` as the
      first argument and `{ onSuccess: onClose }` as the second.

    **Why:** [`Object.fromEntries`](https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Global_Objects/Object/fromEntries)
    builds an object from `[key, value]` pairs, so `[66.5, 60]` with the keys `temp_c` and
    `minutes` becomes `{temp_c: 66.5, minutes: 60}`, the API's shape. Every planned key is sent,
    changed or not: "what you saved is what happened". `actual` alone, not `actual: actual`: when a
    property has the same name as the variable holding its value, the name once is enough
    (*shorthand property*). `{ onSuccess: onClose }` on `mutate` runs **after** the hook's own
    `onSuccess`, which waits for the fresh batch (step 7): the form closes once the row already
    shows the saved values, and it stays open, with your input, when saving fails.

    **10d. Escape.**

    **Do:** a function `onKeyDown(event: KeyboardEvent<HTMLFormElement>)` that calls `onClose()`
    when `event.key` is `'Escape'`. `KeyboardEvent` is a type import from `'react'`.

    **Why:** a key press goes to the element that has focus and then *bubbles* up through its
    parents, so one handler on the `<form>` hears Escape from every field in it. Enter needs no
    code at all: in a form with a submit button, Enter in a text or number field submits the form
    (*implicit submission*), and `handleSubmit` runs the check and `onSubmit`.

    **Watch out:** the editor's auto-import may pick the browser's `KeyboardEvent`, which has the
    same name and needs no import. Measured: *error TS2322: Type '(event: KeyboardEvent) => void'
    is not assignable to type 'KeyboardEventHandler<HTMLFormElement>'.* React hands your handler
    its own event type, `KeyboardEvent<HTMLFormElement>` from `react`.

    **10e. The form element.**

    **Do:** return (round bracket on the `return` line) a `<form>` with
    `onSubmit={form.handleSubmit(onSubmit)}`, `onKeyDown={onKeyDown}` and
    `className="rounded-lg border p-3"` (a border like the step's row, a little room inside).
    Inside it a `FieldGroup`.

    **Why:** cancel needs no code to "restore the old values": closing the editor removes it from
    the page, and React throws away a removed component's state, the form's values included. Open
    the step again and a new form starts from the step's saved values (10b). That is the react.dev
    page from the reading list, and it is why AC4's "restores" is one `onClose` call.

    **10f. One field per planned value.**

    **Do:** in the `FieldGroup`, `step.planned` mapped to a `Field` per planned value `p` at
    `index`, with `key={p.key}` and `data-invalid={!!errors.actual?.[index]}`. Inside it:
    - a `FieldLabel` with `htmlFor` the template literal `step-${step.id}-${index}`, and the text
      `{p.label} ({p.unit}) · planned {p.value}`, for example *Temperature (°C) · planned 66.5*;
    - an `Input` with: `id` the same template literal; `type="number"`; `step="any"`;
      `inputMode="decimal"`; `autoFocus={index === 0}`;
      `aria-invalid={!!errors.actual?.[index]}`; and
      `{...form.register(`actual.${index}`, { valueAsNumber: true })}`;
    - a `FieldError` with `errors={[errors.actual?.[index]]}`.

    **Why:** the planned value is in the label, so planned and actual stand side by side and a
    screen reader reads both. The `id` holds the step id because several steps can be open at
    once, and an id must be unique on the page. `inputMode="decimal"` gives a phone the number
    keyboard with a decimal point. `autoFocus` puts the cursor in the first field when the form
    opens: you tapped the row, so focus was on the row button, **outside** the form, and Escape
    from there would never reach 10d's handler. `valueAsNumber` makes the field's value a number;
    `errors.actual?.[index]` is the error of that one field, as `errors.name` is in your
    `NewBatchForm`.

    **Watch out:** two measured mistakes, both silent until you type.
    - Without `step="any"`, the browser allows only whole numbers and blocks the submit before
      your code runs. Measured: *Please enter a valid value. The two nearest valid values are 78
      and 79.* for 78.5, and for an OG of 1.046: *… are 1 and 2.*
    - Without `valueAsNumber`, an edited field gives the text `"79"`, and Zod says *Enter a
      number* under a field that holds 79 (measured). An untouched field still passes, because
      its default value is a number, so the bug shows only when you change something.

    **10g. The note.**

    **Do:** after the mapped fields, one more `Field` holding a `FieldLabel` with `htmlFor` the
    template literal `step-${step.id}-note` and the text *Note*, and an `Input` with that `id`,
    `autoFocus={step.planned.length === 0}` and `{...form.register('note')}`.

    **Why:** a one-line `Input`, not a multi-line text area: Enter saves from every field (AC4),
    where a text area would take Enter as a new line. A brew-day note is short ("mash pH 5.3").
    Steps such as *Chill* have no planned values, so their note field takes the focus instead.

    **10h. The error and the buttons.**

    **Do:** after the note `Field`:
    - when `saveStep.isError`, a `<p>` with `role="alert"`, `className="text-sm text-destructive"`
      and `saveStep.error.message`;
    - a `<div>` with `className="flex gap-2"` (side by side, a small gap) holding a `Button` with
      `type="submit"`, `disabled={saveStep.isPending}` and the text *Save*, then a `Button` with
      `type="button"`, `variant="outline"`, `onClick={onClose}` and the text *Cancel*.

    **Why:** the same failure message as the tick's, under the form it belongs to. A phone has no
    Escape key, and F1.5 says nothing may need one: *Cancel* does the same, and `type="button"`
    keeps it from submitting (a `<button>` in a form is a submit button unless it says otherwise).
    Only the Save button is disabled while saving.

    **Watch out:** do not disable the inputs while saving. React Hook Form's rules: a disabled
    input's value is `undefined`, so a field disabled at the wrong moment sends nothing.

    **Check yourself:** typecheck and lint pass. Not on a page yet; step 11 shows it.

    **Commit:** `git add app/web/src/features/batches/StepEditor.tsx`, message
    `Add the step editor`.

11. **Rework `StepItem`**: the tick box on its own, the row as a button that expands, the note
    and the "differs" mark.

    **Read first (about 15 minutes).**
    - [react.dev — `useState`](https://react.dev/reference/react/useState): "Usage", the first
      example. Your `NewBatchDialog` already uses it for the dialog's open state.
    - [MDN — `aria-expanded`](https://developer.mozilla.org/en-US/docs/Web/Accessibility/ARIA/Reference/Attributes/aria-expanded):
      the description and "Associated roles" (`button`).
    - [Tailwind — Screen reader only](https://tailwindcss.com/docs/display#screen-reader-only).
    - [MDN — `Array.prototype.some()`](https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Global_Objects/Array/some):
      the first example.

    **11a. Does the step differ from the plan?**

    **Do:** above the component, `function differsFromPlan(step: BatchStep): boolean`: one
    `return` of `step.planned.some(…)`, true when for some planned value `p`,
    `step.actual[p.key]` is not `undefined` **and** is not equal (`!==`) to `p.value`.

    **Why:** a missing key means "as planned" and never differs; a saved value equal to the plan
    does not differ either. `some` stops at the first difference. Like the count in
    `BrewDayChecklist`, it is **derived** from the step on each render, never stored: after a save
    the fresh step arrives and the mark follows by itself. Comparing numbers here is display, not
    brewing maths.

    **11b. The expanded state.**

    **Do:** in `StepItem`, after the `useTickStep` line and before `checked`:
    `const [expanded, setExpanded] = useState(false);`

    **Why:** whether the form is open is the first state in this ticket that belongs to the
    **screen** only: the server knows nothing about it, so it is a `useState`, not a query. Each
    `StepItem` has its own, so you can open two steps at once. Hooks first, as always: no hook in
    an `if` or after a `return`.

    **11c. The row and the tick box.**

    **Do:** inside the `<li>`, the `<label>` becomes a `<div>` with
    `className="flex rounded-lg border"` (a row with the border the label had). Its first child is
    a **new, smaller** `<label>` with
    `className="flex min-h-11 w-11 shrink-0 items-center justify-center"` holding the existing
    `Checkbox` (unchanged) and, after it, a `<span>` with `className="sr-only"` and `step.title`.

    **Why:** until now the whole row was the tick box's label, so a tap anywhere ticked. The
    ticket now wants the row tap to expand the step, so the tick box gets its own 44 × 44 px
    target: `w-11` and `min-h-11` are both 2.75 rem, the minimum from a1-09 (measured: 44 × 44).
    `sr-only` hides the title from the eye but not from a screen reader, so the box is still
    named after its step: Base UI points the box's `aria-labelledby` at this label (measured: it
    reads *Strike water salts*). Your a1-09 tests find the box by that name.

    **Watch out:** without the hidden title the box has no name. Measured: two a1-09 tests fail
    with *TestingLibraryElementError: Unable to find role="checkbox" and name `/^Mash in/`*.

    **11d. The row button.**

    **Do:** the div's second child, a `<button>` with `type="button"`,
    `aria-expanded={expanded}`, `onClick` an arrow function that calls `setExpanded(!expanded)`,
    and `className="flex min-w-0 flex-1 items-center gap-3 py-2 pr-3 text-left"`. Move into it,
    unchanged, the title-and-planned `<span>` and the time `<span>` that the old label held.

    **Why:** a real `<button>`, not a clickable `<span>`: it is reachable with Tab, Enter and
    Space press it, and `aria-expanded` tells a screen reader "collapsed" or "expanded". The
    classes are the old label's, minus the left padding (the tick box's label is the left edge now)
    and plus `text-left`, because a button centres its text by default. `flex-1` takes the rest of
    the row; `min-w-0` lets a long title wrap (a1-09's AC5). A `<button>` may only hold phrasing
    content, like the label before, so the `<span>`s stay `<span>`s.

    **11e. The note and the mark.**

    **Do:** in the title-and-planned `<span>`, after the planned values:
    - when `step.note !== null`, a `<span>` with `className="text-sm wrap-break-word"` and the
      note;
    - when `differsFromPlan(step)`, a `Badge` (from `@/components/ui/badge`, as in your
      `StatusBadge`) with `variant="outline"` and the text *differs from plan*.

    **Why:** AC2's "shown": the note is in the row, readable without opening the step.
    `wrap-break-word` breaks a long word instead of widening the page. The outline badge is quiet
    on purpose: a difference is a fact to log, not an error. The mark shows whether the step is
    open or not; open, the fields show the numbers as well.

    **11f. The editor.**

    **Do:** after the row's `</div>` and before the tick's error message: when `expanded` (`&&`),
    a `StepEditor` with `batchId={batchId}`, `step={step}` and `onClose` an arrow function that
    calls `setExpanded(false)`.

    **Why:** in place, under its row (F4.9). `onClose` is the only thing the editor can change
    here, so Save, Cancel and Escape all end the same way. Because the editor is rendered only
    while `expanded` is true, closing it throws its state away (10e).

    **Check yourself:** typecheck, lint, tests (18 passed). On the trial batch's page: tapping a
    row opens its form with the cursor in the first field; tapping it again closes it; the tick
    box still ticks and shows the time.

    **Commit:** `git add app/web/src/features/batches/StepItem.tsx`, message
    `Expand a step to edit its actual values and note`.

12. **Check AC1 and AC2 in the browser.**

    **Do:** on the trial batch's page, open *saccharification rest*. If step 3's curl already set
    it, set the temperature back to 66.5 and save first. Then change it to 67, type *Mash pH 5.3*
    in the note and press Enter. Reload the page.

    **Why:** the whole path at once: the form, the PATCH, the refetch, the row.

    **Check yourself:** measured: the form closes, the row shows *Mash pH 5.3* and *differs from
    plan*; after the reload, both are still there, and opening the step shows 67 and the note.
    `select actual, note from app.batch_step where id = <rest>` in psql says
    `{"temp_c": 67, "minutes": 60}` and `Mash pH 5.3`.

    No commit.

13. **Check AC3 at the API.**

    **Do:** the two failing curls from 3e once more, then a third with both mistakes:
    `{"actual": {"temp_c": "abc", "foo": 1}}`.

    **Why:** the UI cannot send a bad key or a non-number (its fields are numbers, its keys come
    from the plan), so AC3 is the API's guard against every other caller, the AI panel later
    among them.

    **Check yourself:** 400, `Content-Type: application/problem+json`, and an `errors` object with
    one message per field: `Actual.temp_c` *Must be a number.*, `Actual.foo` *The step has no
    planned value 'foo'.* (measured).

    No commit.

14. **Check AC4: Enter, Escape, and a failed save.**

    **Do:** open *mash-out*, change the temperature to 78.5 and press Enter. Open it again, type
    80, press Escape, and open it once more. Then clear the field and press Enter. Last, stop the
    API, open a step and press Enter; start the API again.

    **Why:** Enter and Escape are AC4; the empty field and the stopped API are the two ways a save
    can fail, and both must keep what you typed.

    **Check yourself:** measured: Enter saves 78.5 and closes the form, and the row shows *differs
    from plan*; after Escape the form is gone, and opening it again shows 78.5, not 80. The empty
    field shows *Enter a number* and sends nothing. With the API stopped, *Saving the step failed:
    502* shows in the form, which stays open with your values.

    No commit.

15. **Check AC5, and the phone width.**

    **Do:** open *Measure OG*, type 1.052, press Enter. Then F12, the device toolbar
    (Ctrl+Shift+M), width 375, reload, and in the console:
    `document.documentElement.scrollWidth`.

    **Why:** AC5's number is the batch's, so it shows only if the save refetched the batch, not
    just the step. The width check is a1-09's AC5, which the new row must keep.

    **Check yourself:** measured: the header says *Measured OG 1.052* beside *OG 1.040*. At 375 px
    the header has two rows of three, `scrollWidth` is `375`, and an open form fits the width.

    No commit.

16. **Clean up, run every check and ask for a review** (say "review a1-10").

    **Do:**
    - delete the trial batch, in psql as `postgres` (`app/README.md`):
      `delete from app.batch where name like 'Trial%';`
    - in `app/`: `dotnet format --verify-no-changes`, `dotnet build -warnaserror`, `dotnet test`;
    - in `app/web`: `npm run lint`, `npm run typecheck`, `npm test -- --run`, `npm run build`,
      `npx prettier . --check`.

    **Why:** the trial batch would push your next real batch's number up; the hook ran the checks
    at each commit, and running them once more on the finished branch is what the review starts
    from.

    **Check yourself:** `select count(*) from app.batch` is 5 again (your batches); every check
    passes; the list below is all ticked.

    No commit.

## Files you will touch

- `app/api/Features/Batches/BatchStep.cs`: `Actual` and `Note` get a `set`.
- `app/api/Features/Batches/BatchEndpoints.cs`: `Actual` and `Note` in `BatchStepResponse`,
  `MeasuredOG` in `BatchDetailResponse`, the optional `Actual` and `Note` in `UpdateStepRequest`;
  `ReadPlanned`, `ReadActual`, `ActualErrors`, `MeasuredOG`; `UpdateStep` saves them or answers
  400.
- `app/web/src/features/batches/api.ts`: `readJson`, the new type fields, `SaveStepRequest`,
  `saveStep`, `useSaveStep`.
- `app/web/src/features/batches/BatchNumbers.tsx`: `KeyNumber`; Measured OG.
- `app/web/src/features/batches/StepEditor.tsx`: new; the form under an expanded step.
- `app/web/src/features/batches/StepItem.tsx`: the tick box on its own, the row button, the note,
  the "differs" mark, the editor.
- `app/web/src/features/batches/batchPage.test.tsx` and `batches.test.tsx`: the new fields in
  their test data.

## Before you ask for a review

- [ ] AC1: 67 on the rest step shows *differs from plan*; a reload keeps it.
- [ ] AC2: the note shows in the row and in the form after a reload.
- [ ] AC3: an unknown key and a non-number each give 400 with an `errors` entry for that field.
- [ ] AC4: Enter saves; Escape and *Cancel* close the form, and reopening shows the saved values.
- [ ] AC5: the measured OG shows in the header beside the planned OG.
- [ ] A PATCH with only `{"done": true}` still ticks without touching `actual` or `note`.
- [ ] `grep -n "response.ok" app/web/src/features/batches/api.ts` finds only `readJson`.
- [ ] No `useState` holds anything the server has (`grep -rn useState app/web/src/features/batches`
      shows `NewBatchDialog` and `expanded` in `StepItem`).
- [ ] No C# or TypeScript computes a brewing number: the measured OG is the value you typed.
- [ ] The trial batch is deleted; your five batches are untouched.
- [ ] `dotnet format --verify-no-changes`, `dotnet build -warnaserror`, `dotnet test`,
      `npm run lint`, `npm run typecheck`, `npm test -- --run`, `npm run build` and
      `npx prettier . --check` pass.
- [ ] Every step is committed: `git status` shows nothing of this ticket left uncommitted, and
      `git log --oneline main..` lists your step commits.
