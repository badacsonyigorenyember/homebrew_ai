# Lesson: a1-08 · Brew-day step generator

## What you will build

A function that turns a batch's saved `process` (a JSON text) into its brew-day checklist: 14
steps for recipe 1155, each with a title, its planned values and the place in the `process` it
came from. Creating a batch (your `CreateBatch`) then saves those steps as `app.batch_step` rows,
so a1-09 can show and tick them.

It is done when:

- **AC1** For recipe 1155's process (the test fixture's), the steps are, in order: strike water
  salts, sparge water salts, heat strike water, mash in, saccharification rest, mash-out, sparge,
  pre-boil volume, boil, Columbus, whirlpool Citra, chill, measure OG, pitch SafAle US-05, with
  the values the ticket lists.
- **AC2** Boil additions come longest first, whatever their order in the `process`.
- **AC3** A process without `mash.volumes.strike_l` fails with 400, naming the missing key
  (`strike_l`) and where it is (`$.mash.volumes`).
- **AC4** A created batch has its brew-day steps, and every step's source path exists in the
  batch's `process` (Chill and Measure OG have the plain sources `chill` and `og`).

The ticket's Deviations say why AC1 is recipe 1155 (1349 does not exist), why Chill and Measure OG
have plain sources, and why the generator takes the OG and not the items. The ACs are proven by
tests written after the review (`test-lesson.md`); in this lesson you check them by hand against
your stack, in steps 4 and 5. Steps 2 and 3 are checked with the build: nothing calls the new
code until step 4.

**How the pieces fit.**

```
CreateBatch (BatchEndpoints.cs)
  recipe.Process (string) ──► BrewProcess.Read ──► BrewProcess (typed records)      step 2
                               │ a missing key: JsonException ──► 400 problem          step 4
                               ▼
                  BrewDaySteps.Generate(process, og) ──► List<BrewDayStep>          step 3
                               ▼
                  one BatchStep per step, in batch.Steps ──► app.batch_step rows    step 4
```

Two pure functions, each in its own file: `Read` turns text into typed data, `Generate` turns
typed data into steps. Neither touches the database or the clock, so the tests can call them
with a string and compare lists. Every number is copied from the `process`; none is computed
(C4).

Measured 2026-11-28 with SDK 10.0.115 (Claude ran the same design on the fixture file, outside
the repo) and on your stack; every output and error quoted below comes from those runs:

| Thing | Value | Note |
|---|---|---|
| Recipes with a `process` on your stack | 53, none with a null OG | step 4's OG check never fires on real data |
| Mash additions in any of the 53 | none | their shape comes from `db/051_mash_boil.sql`: `name`, `g`, `time_min`, `usage` |
| Boil additions | 59, all `kind` `hop`, every one with `name`, `g`, `at_min` | `extra` additions are possible (the same SQL), same keys |
| Whirlpool `minutes` | may be `null` (the SQL sorts `nulls last`) | so the generator does not read it |
| Pitch `unit` | `g` (48) or `pack` (8) | copied, not assumed |
| Batches on your stack | 0 | steps 4 and 5 make a few and delete them again |
| API tests today | 14 passed | |

## Steps

*Changed 2026-11-28, at your request:* the scratch console is gone. Steps 2 and 3 are checked
with the build; the generator's output is checked on your stack in step 4 (all 14 steps, AC1)
and step 5 (AC2, AC3, AC4). The step numbers are the same; step 2's sub-steps are relettered
2a to 2e, and your step 2 commit is kept.

1. **Check where you are.**

   **Do:** from the repo root, `git branch --show-current` and `git status`.

   **Why:** the work belongs on the ticket's branch, and a clean start keeps the review diff to
   this ticket.

   **Check yourself:** the branch is `a1-08-brew-day-steps`; `git status` is clean.

   No commit.

2. **Read the process into typed records**, in a new file
   `app/api/Features/Batches/BrewProcess.cs`, namespace `HomebrewApp.Features.Batches`.

   **Read first (about 35 minutes, in this order).**
   - [Records, "Positional syntax for property and field definition"](https://learn.microsoft.com/dotnet/csharp/language-reference/builtin-types/record#positional-syntax-for-property-and-field-definition):
     that section only. You know this form from
     `CreateBatchRequest` and `BatchResponse` in `BatchEndpoints.cs`; the new part is that a
     record can also have a body in curly braces, with members of its own (2e).
   - [Required properties, "Non-optional constructor parameters"](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/required-properties#non-optional-constructor-parameters):
     the two examples. This is the switch AC3 rests on.
   - [Respect nullable annotations](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/nullable-annotations):
     the introduction and "Missing values versus null values".
   - [Customize property names, "Use a built-in naming policy"](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/customize-properties#use-a-built-in-naming-policy):
     the table of policies; look at `SnakeCaseLower`.
   - [How to use a JSON DOM, "Use `JsonDocument`"](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/use-dom#use-jsondocument):
     the first example only, to see the other way of reading JSON that 2a compares with.

   **2a. The water records.**

   **Do:** two positional records, the inner one first:
   - `ProcessSalt` with `Name` (`string`), `StrikeG` (`decimal`), `SpargeG` (`decimal`);
   - `ProcessWater` with `Salts` (`List<ProcessSalt>`).

   **Why:** these are the **typed records** the ticket asks for: one small record per JSON object
   the brew-day row reads, holding only the keys it reads. The other way is **reading
   `JsonElement` directly**: parse the text into a `JsonDocument` and walk it with
   `GetProperty("water").GetProperty("salts")` and `GetDecimal()` at every place a value is
   needed. Compared:
   - With records, the shape the generator depends on is written down once, in one file. The
     compiler checks every use of it in `Generate` (`process.Mash.Volumes.StrikeL`): a typo is a
     build error. With `JsonElement`, every key is a string spread through the generator, and a
     typo only shows when that line runs.
   - A missing key. With records and the options from 2e, reading fails at once, with the path:
     *JSON deserialization for type 'MashVolumes' was missing required properties including:
     'strike_l'*, at `$.mash.volumes` (measured). With `JsonElement`, measured:
     *KeyNotFoundException: The given key was not present in the dictionary.*, with no path, so
     you would write a check with a message by hand for every key (about 25).
   - `JsonElement` is the better tool when you only pass JSON through, or read one value from a
     big document. Here every key is read, so records win.

   The property names are the JSON keys in C# style: `StrikeG` for `strike_g`; 2e's naming
   policy maps one to the other. `decimal` (not `double`), like your `Batch`'s numbers: 72.7
   stays exactly 72.7. The `process` has many keys you do not list (`aims_at`, `because`,
   `ingredient_id` …): the reader skips keys a record does not have (measured: the whole fixture
   reads fine).

   **Check yourself:** `dotnet build` in `app/`: no warnings. The records are unused, which is
   fine.

   **2b. The mash records.**

   **Do:** four records, inner ones first:
   - `MashVolumes` with `StrikeL`, `GristKg`, `SpargeL`, `PreboilL` (`decimal` each);
   - `MashStep` with `Name` (`string`), `TempC` (`decimal`), `Minutes` (`decimal`);
   - `MashAddition` with `Name` (`string`), `G` (`decimal`);
   - `ProcessMash` with `Volumes` (`MashVolumes`), `StrikeC` (`decimal`), `Steps`
     (`List<MashStep>`), `Additions` (`List<MashAddition>`).

   **Why:** §7 of SYSTEM.md takes the volumes from `mash.volumes` (the `water` object has a copy;
   the generator reads one place only). A mash addition also has `time_min`, which may be null
   (`db/051_mash_boil.sql`); the step only shows the grams, so it is left out, and a null there
   can never fail a batch. `PreboilL` maps to `preboil_l`, as the key is written (no underscore
   between *pre* and *boil*).

   **Check yourself:** `dotnet build`: no warnings.

   **2c. The boil records.**

   **Do:** three records:
   - `BoilAddition` with `Name` (`string`), `G` (`decimal`), `AtMin` (`decimal`);
   - `WhirlpoolAddition` with `Name` (`string`), `G` (`decimal`);
   - `ProcessBoil` with `BoilMin` (`decimal`), `Additions` (`List<BoilAddition>`), `Whirlpool`
     (`List<WhirlpoolAddition>`).

   **Why:** a whirlpool addition's `minutes` may be null (the SQL sorts it `nulls last`), and AC1
   shows only its grams, so it is not read. Two records rather than one with an optional
   `AtMin`: the whirlpool has no "at" time, and a record that says so cannot be misused.

   **Check yourself:** `dotnet build`: no warnings.

   **2d. The fermentation records and the top record.**

   **Do:** three records:
   - `PitchedYeast` with `Name` (`string`), `Amount` (`decimal`), `Unit` (`string`);
   - `ProcessFermentation` with `Pitch` (`List<PitchedYeast>`);
   - `BrewProcess` with `Water` (`ProcessWater`), `Mash` (`ProcessMash`), `Boil`
     (`ProcessBoil`), `Fermentation` (`ProcessFermentation`), and for now a semicolon at the end,
     like the others (2e gives it a body).

   **Why:** `BrewProcess` is the whole `process` as the brew-day row sees it. The names with
   `Process…` in front avoid plain `Water`, `Mash`, `Boil` as type names in the namespace: a type
   and a property both called `Mash` read confusingly, and `Batch` already has a property
   `Process`. `Unit` is copied, because 8 of the 53 recipes pitch in `pack`s, not grams.

   **Check yourself:** `dotnet build`: no warnings.

   **2e. The options and `Read`.**

   **Do:** replace `BrewProcess`'s closing semicolon with a body in curly braces, holding two
   members:
   - a `private static readonly JsonSerializerOptions` field named `s_options` (the
     `.editorconfig` style for private static fields), set with an object initializer (`new()`
     followed by curly braces with `Name = value` pairs, separated by commas) to:
     `PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower`,
     `RespectRequiredConstructorParameters = true`, `RespectNullableAnnotations = true`;
   - a method `public static BrewProcess Read(string process)`: one expression,
     `JsonSerializer.Deserialize<BrewProcess>` of the text with `s_options`, then `??` and a
     `throw new JsonException` with a message such as `"The process is null."`. Import
     `JsonSerializer` and the other two from `System.Text.Json`.

   **Why:** each option closes a door to silent wrong numbers:
   - `SnakeCaseLower` maps `StrikeL` to `strike_l`. Without it, measured: *missing required
     properties including: 'Water', 'Mash', 'Boil', 'Fermentation'*, because the reader looks
     for the C# names.
   - `RespectRequiredConstructorParameters`: by default a positional record's missing key is
     filled with the type's default. Measured without it: the fixture minus `strike_l` reads
     fine, with `StrikeL = 0`. A checklist saying "heat 0 L of strike water" is exactly the
     pipeline change the ticket wants noticed. With it: the `JsonException` from 2a.
   - `RespectNullableAnnotations`: a key that is there but `null` where your record says
     `string`. Measured: *The constructor parameter 'Name' on type 'ProcessSalt' doesn't allow
     null values*, at `$.water.salts[0].name`. A `null` for a `decimal` fails even without it.

   The options live in one `static readonly` field, made once, because System.Text.Json caches
   what it learns about your types inside the options object; a new one per call loses that
   ([Reuse JsonSerializerOptions instances](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/configure-options#reuse-jsonserializeroptions-instances)).
   `Read` sits inside `BrewProcess` because it is how a `BrewProcess` comes into being:
   `BrewProcess.Read(text)` reads like what it does. `Deserialize` returns `BrewProcess?`,
   because the JSON text `null` is valid JSON and reads as `null`. The `?? throw` turns that
   into the same exception type as a missing key, so step 4 has one thing to catch.

   **Watch out:** returning `Deserialize`'s result without the `?? throw`. Measured: *error
   CS8603: Possible null reference return.* The hook builds with `-warnaserror`, so it would
   refuse the commit.

   **Check yourself:** `dotnet build`: no warnings. Then break it on purpose: remove the `?? throw
   …` for a moment, and `dotnet build` shows *warning CS8603: Possible null reference return.*
   (the hook's `-warnaserror` makes it an error). Put it back. `Read` has no caller yet: step 4
   runs it on your stack, and step 5 shows its missing-key error.

   **Commit:** `git add app/api/Features/Batches/BrewProcess.cs`, message
   `Read the process into typed records`.

3. **Generate the brew-day steps**, in a new file `app/api/Features/Batches/BrewDaySteps.cs`,
   same namespace.

   **Read first (about 20 minutes).**
   - [`Enumerable.Index`](https://learn.microsoft.com/dotnet/api/system.linq.enumerable.index):
     the signature. Each item comes back paired with its position, as a tuple
     `(int Index, T Item)`.
   - [Deconstruct tuples](https://learn.microsoft.com/dotnet/csharp/fundamentals/functional/deconstruct#deconstruct-tuples):
     the first example: `var (a, b) = …` splits a tuple into two variables. A `foreach` can do the
     same in its head.
   - [`Enumerable.OrderByDescending`](https://learn.microsoft.com/dotnet/api/system.linq.enumerable.orderbydescending),
     "Remarks": *This method performs a stable sort*. 3g relies on it.
   - [Collection expressions](https://learn.microsoft.com/dotnet/csharp/language-reference/operators/collection-expressions):
     "Spread element". You used `[.. recipe.Items.Select(…)]` in `CreateBatch`; 3c uses it again.

   **3a. The two result records.**

   **Do:** at the top of the file, like the records at the top of `BatchEndpoints.cs`:
   - `PlannedValue` with `Key` (`string`), `Label` (`string`), `Value` (`decimal`), `Unit`
     (`string`);
   - `BrewDayStep` with `Title` (`string`), `Planned` (`List<PlannedValue>`), `Source`
     (`string`).

   **Why:** a step's planned values are a list of the same small shape, not a field per kind of
   value, so a1-10 can show any step's values with one piece of UI: a label, a number, a unit,
   and beside it an actual field, stored by `Key` (`app.batch_step.actual` is "key → number").
   `Key` is the `process` key the value was copied from (`strike_l`), so it is stable and unique
   within its step. `Source` is the path of what the step came from (`mash.steps[0]`), so
   planned and actual can be compared later (F4.4).

   **Check yourself:** `dotnet build`: no warnings.

   **3b. The class and the signature.**

   **Do:** `public static class BrewDaySteps` with one method,
   `public static List<BrewDayStep> Generate(BrewProcess process, decimal og)`. In the body, a
   `List<BrewDayStep>` named `steps` set to `[]`, and `return steps;`.

   **Why:** a **pure function**: everything it needs comes in as parameters, everything it does
   goes out as the return value. No database, no clock, no logging. The same input always gives
   the same list, which is what makes the unit tests in the test lesson short: a string in, a
   list compared. `og` is a parameter because the measure-OG step's planned gravity is the
   batch's OG, which is not in the `process`. It is `decimal`, not `decimal?`: step 4 refuses a
   recipe without one before calling `Generate`. Each sub-step below adds to `steps` with
   `steps.Add(…)`, in §7's order, so the order in the file is the order on the checklist.

   **Check yourself:** `dotnet build`: no warnings. Each sub-step below is checked the same way;
   step 4 shows what the steps hold.

   **3c. The salt steps.**

   **Do:** only when `process.Water.Salts` has at least one salt (`Count > 0`), two steps:
   - title `Strike water salts`; planned: one value per salt, made with a spread of a `Select`
     over the salts: key and label both the salt's `Name`, value its `StrikeG`, unit `g`; source
     `water.salts`;
   - title `Sparge water salts`; the same with `SpargeG`; source `water.salts`.

   **Why:** you weigh both salt additions before heating any water, so they come first. One step
   per water, with a value per salt, because you weigh them together into the same bucket. The
   salt's name is the key: within one step each salt appears once. Both steps have the same
   source; their positions tell them apart.

   **Watch out:** leaving out the `Count > 0` check. A recipe with no salts (an empty list, which
   the ticket says gives no steps) would get two salt steps with nothing to weigh.

   **Check yourself:** `dotnet build`: no warnings.

   **3d. Heat strike water and mash in.**

   **Do:** two steps, each with its planned values written as a collection expression of
   `PlannedValue`s. Inside the brackets you can write `new(…)` without the type name: the
   compiler knows the list holds `PlannedValue`s (a **target-typed `new`**).
   - `Heat strike water`: `strike_l` / `Strike water` / `Mash.Volumes.StrikeL` / `L`, then
     `strike_c` / `Temperature` / `Mash.StrikeC` / `°C`; source `mash.volumes.strike_l`;
   - `Mash in`: `grist_kg` / `Grist` / `Mash.Volumes.GristKg` / `kg`; source
     `mash.volumes.grist_kg`.

   **Why:** a step whose values come from several keys gets the path of its first value as its
   source. One rule, used everywhere: a step from a list entry gets the entry's path (3e); a step
   from single values gets the first value's path.

   **Check yourself:** `dotnet build`: no warnings.

   **3e. The mash steps and mash additions.**

   **Do:** two `foreach` loops. The head of each is `foreach`, then in round brackets `var`, the
   two names in their own round brackets (`index` and a name for the item), `in`, and the list
   followed by `.Index()`.
   - For each `process.Mash.Steps` entry: the title is the step's `Name` as written; planned
     `temp_c` / `Temperature` / `TempC` / `°C`, then `minutes` / `Time` / `Minutes` / `min`;
     source `mash.steps[` index `]`, as an interpolated string (`$"…"` with the index in curly
     braces, like the `Location` in `CreateBatch`).
   - For each `process.Mash.Additions` entry: title `Add `, the name, ` to the mash`; planned
     `g` / `Amount` / `G` / `g`; source `mash.additions[` index `]`.

   **Why:** `Index()` hands you each entry with its position in the `process`, which is what the
   source path needs. A `for` loop with a counter does the same; `Index()` keeps the item and its
   number together and leaves no counter to get wrong. The title is the name copied as written
   (`saccharification rest`, `mash-out`): the pipeline names the rests, the generator does not
   rename them.

   An empty list gives no steps, with no special code: the loop simply runs zero times. Recipe
   1155's `mash.additions` is empty, so step 4 shows no mash addition.

   **Check yourself:** `dotnet build`: no warnings.

   **3f. Sparge, pre-boil volume and boil.**

   **Do:** three steps, as in 3d:
   - `Sparge`: `sparge_l` / `Sparge water` / `SpargeL` / `L`; source `mash.volumes.sparge_l`;
   - `Pre-boil volume`: `preboil_l` / `Pre-boil volume` / `PreboilL` / `L`; source
     `mash.volumes.preboil_l`;
   - `Boil`: `boil_min` / `Boil time` / `Boil.BoilMin` / `min`; source `boil.boil_min`.

   **Why:** the pre-boil volume is its own step because it is the moment to measure the kettle
   before the boil starts: a planned 26 L you compare against what you have (a1-10).

   **Check yourself:** `dotnet build`: no warnings.

   **3g. The boil additions, longest first.**

   **Do:** a `foreach` like 3e over `process.Boil.Additions.Index()`, sorted with
   `OrderByDescending` by the item's `AtMin` (the lambda gets the tuple, so it reads
   `.Item.AtMin`). Title `Add ` and the name; planned `g` / `Amount` / `G` / `g`, then `at_min` /
   `At` / `AtMin` / `min`; source `boil.additions[` index `]`.

   **Why:** AC2: a 60-minute hop goes in before a 15-minute one, so the checklist must be in
   that order whatever order the pipeline wrote. The pipeline sorts them today
   (`db/051_mash_boil.sql`), but the generator must not depend on another file's `order by`.
   **Order matters here: `Index()` first, then sort.** The index is then the position in the
   `process`, which the source path needs. Because the sort is stable, two additions at the same
   time keep the order the `process` gives them.

   **Watch out:** sorting first and calling `Index()` after. Measured on three additions A (15),
   B (60), C (15): it gives B `[0]`, A `[1]`, C `[2]`, numbering by the sorted order. B is
   `boil.additions[1]` in the `process`, so its source would point at A.

   **Check yourself:** `dotnet build`: no warnings. Step 5 checks the order on your stack, with a
   recipe whose additions are in the wrong order.

   **3h. Whirlpool, chill, measure OG and pitch.**

   **Do:**
   - a `foreach` over `process.Boil.Whirlpool.Index()`: title `Whirlpool ` and the name; planned
     `g` / `Amount` / `G` / `g`; source `boil.whirlpool[` index `]`;
   - `Chill`: an empty planned list (`[]`); source `chill`;
   - `Measure OG`: `og` / `OG` / the `og` parameter / `SG`; source `og`;
   - a `foreach` over `process.Fermentation.Pitch.Index()`: title `Pitch ` and the name; planned
     `amount` / `Amount` / `Amount` / the yeast's own `Unit`; source `fermentation.pitch[` index
     `]`.

   **Why:** Chill and Measure OG copy nothing from the `process`, so their sources are plain
   names, the choice in the ticket's Deviations; a1-10 finds the measure-OG step by source `og`.
   Chill has no planned value: there is no chill target in the `process`, and the generator
   invents none (C4). SG (specific gravity) is the OG's unit, as on a hydrometer.

   **Check yourself:** `dotnet build` in `app/`: no warnings; `dotnet test`: 14 passed (nothing
   calls `Generate` yet).

   **Commit:** `git add app/api/Features/Batches/BrewDaySteps.cs`, message
   `Generate the brew-day steps`.

4. **Save the steps when a batch is created**, in `CreateBatch` in
   `app/api/Features/Batches/BatchEndpoints.cs`.

   **Read first (about 15 minutes).**
   - [Exception-handling statements, "The try-catch statement"](https://learn.microsoft.com/dotnet/csharp/language-reference/statements/exception-handling-statements#the-try-catch-statement):
     the first two examples.
   - [`Enumerable.Select`](https://learn.microsoft.com/dotnet/api/system.linq.enumerable.select):
     the overload whose `selector` is a `Func<TSource,Int32,TResult>`, a lambda that gets the item
     and its position.
   - [Web defaults for JsonSerializerOptions](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/configure-options#web-defaults-for-jsonserializeroptions):
     the list, and the `JsonSerializerOptions.Web` singleton.

   **4a. Refuse a recipe without an OG.**

   **Do:** right after the "no process" check, the same shape: when `recipe.OG` is null, return
   a 400 problem whose detail says the recipe has no OG.

   **Why:** `Generate` needs the planned gravity for Measure OG. Without this check you would
   have to pass `decimal?` on and decide inside the generator what a step with no number means.
   None of the 53 recipes with a process has a null OG (measured), so this guards against a
   future pipeline change, the same reason as a missing key.

   **Check yourself:** `dotnet build`: no warnings; `dotnet test`: 14 passed.

   **4b. Read the process, or answer 400.**

   **Do:** after 4a, a variable `BrewProcess process;` declared without a value, then a `try`
   block that sets it to `BrewProcess.Read(recipe.Process)`, and a `catch (JsonException
   exception)` block that returns a 400 problem whose detail names where and what, for example:
   *The recipe's process cannot be read at* , then `exception.Path`, a colon, and
   `exception.Message`. Import `JsonException` from `System.Text.Json`.

   **Why:** a **try-catch** runs the `try` block, and if a statement in it throws an exception of
   the type in the `catch`, jumps to the `catch` block instead of crashing the request. Without it,
   a bad `process` becomes a 500 with no useful message. Only `Read` goes inside the `try`: it is
   the one call that can throw a `JsonException`, and a short `try` cannot catch an exception
   from code it was not meant for. The variable is declared before the `try`, so the code after it
   can use it; the compiler accepts that it is set, because the `catch` always returns. The
   message uses both parts, because System.Text.Json splits them: for a missing key `Path` is the
   object (`$.mash.volumes`) and `Message` names the key (`'strike_l'`), which is AC3. For a key
   that is there with the wrong type, `Path` is the key itself (measured: `$.boil.additions[0].g`).

   **Check yourself:** `dotnet build`: no warnings, though `process` is not used yet (an unused
   local is not a warning when it is assigned this way); `dotnet test`: 14 passed.

   **4c. Generate and attach the steps.**

   **Do:** call `BrewDaySteps.Generate` with `process` and `recipe.OG.Value`, into a variable
   `brewDaySteps`. In the `new Batch { … }`, next to `Items`, set `Steps` to a spread of
   `brewDaySteps.Select(…)` with a lambda of two parameters in round brackets, the step and its
   `position`, making a `new BatchStep` with:
   - `Phase` `"brew_day"`;
   - `Position` the position (0 for the first step);
   - `Title` and `Source` the step's;
   - `Planned` `JsonSerializer.Serialize(step.Planned, JsonSerializerOptions.Web)`;
   - `Actual` `"{}"`;
   - `StepDate` the request's brew date;
   - `DatePinned` `false`.

   **Why:** EF Core saves the steps with the batch in the same `SaveChangesAsync`, inside the
   transaction you already have, the way it saves `Items`: one batch, its items and its steps go
   in together or not at all. `Planned` is a `string` on `BatchStep` (it maps a `jsonb` column,
   like `Process`), so the list is turned into JSON text here. With `JsonSerializerOptions.Web`
   the names come out `key`, `label`, `value`, `unit`, as the column's comment in
   `db/061_app_batch.sql` says; the default options would write `Key` with a capital. `Actual` is
   `"{}"`, "no actual values yet": `BatchStep` marks it `required`, so EF Core never relies on the
   column's default. `DoneAt`, `Note` and `TimerStartedAt` stay null: nothing is ticked.

   **Watch out:** calling `Generate` inside the `try`. It throws no `JsonException`, but a `try`
   around it would hide any it ever did behind "cannot be read".

   **Check yourself:** `dotnet build`: no warnings; `dotnet test`: 14 passed (the existing tests
   create batches from the fixture, so the generator now runs in them). Then against your stack
   ("Run the API" in `app/README.md`):
   `curl -s -H 'Content-Type: application/json' -d '{"recipeId": 1155, "name": "Step check", "brewDate": "2026-12-05"}' http://localhost:5080/api/batches`
   answers 201 with the batch; note its `id`. Then, from the repo root:
   `docker exec -i supabase-db psql -X -U postgres -d postgres -c "select position, title, source, planned, step_date from app.batch_step where batch_id = <id> order by position"`
   shows 14 rows, every `step_date` 2026-12-05. This is AC1; compare each row with the table
   (Claude's run of the same design on the fixture; `planned` shortened to key = value unit):

   | position | title | source | planned |
   |---|---|---|---|
   | 0 | Strike water salts | `water.salts` | gypsum = 7.2 g, calcium chloride = 0.3 g |
   | 1 | Sparge water salts | `water.salts` | gypsum = 12.1 g, calcium chloride = 0.5 g |
   | 2 | Heat strike water | `mash.volumes.strike_l` | strike_l = 11.1 L, strike_c = 72.7 °C |
   | 3 | Mash in | `mash.volumes.grist_kg` | grist_kg = 3.7 kg |
   | 4 | saccharification rest | `mash.steps[0]` | temp_c = 66.5 °C, minutes = 60 min |
   | 5 | mash-out | `mash.steps[1]` | temp_c = 77 °C, minutes = 10 min |
   | 6 | Sparge | `mash.volumes.sparge_l` | sparge_l = 18.6 L |
   | 7 | Pre-boil volume | `mash.volumes.preboil_l` | preboil_l = 26 L |
   | 8 | Boil | `boil.boil_min` | boil_min = 60 min |
   | 9 | Add Columbus | `boil.additions[0]` | g = 18 g, at_min = 60 min |
   | 10 | Whirlpool Citra | `boil.whirlpool[0]` | g = 13 g |
   | 11 | Chill | `chill` | none (`[]`) |
   | 12 | Measure OG | `og` | og = 1.0402 SG |
   | 13 | Pitch SafAle US-05 | `fermentation.pitch[0]` | amount = 16 g |

   A `planned` cell looks like
   `[{"key": "strike_l", "unit": "L", "label": "Strike water", "value": 11.1}, …]` (Postgres
   orders a `jsonb` object's keys its own way, measured). Keep the batch for step 5.

   **Commit:** `git add app/api/Features/Batches/BatchEndpoints.cs`, message
   `Save the brew-day steps when a batch is created`.

5. **Check AC2, AC3 and AC4 against the stack, then clean up.**

   **Do:**
   - AC4: in the step 4 output, check that each source other than `chill` and `og` is a path
     that exists in recipe 1155's `process` (the fixture file has the same text).
   - AC2: make a copy of recipe 1155 with a 15-minute Cascade addition put **before** Columbus
     in `boil.additions`, from the repo root:
     `docker exec -i supabase-db psql -X -U postgres -d postgres -c "insert into app.recipe (brief_id, style_id, batch_l, efficiency_pct, targets, og, fg, abv, ibu, srm, calc_version, process) select brief_id, style_id, batch_l, efficiency_pct, targets, og, fg, abv, ibu, srm, calc_version, jsonb_insert(process, '{boil,additions,0}', '{\"name\": \"Cascade\", \"g\": 10, \"at_min\": 15}') from app.recipe where id = 1155 returning id"`
     (measured: it returns the new id, and the copy's additions are Cascade, then Columbus). POST
     a batch with that `recipeId`, then select its steps as in step 4, adding
     `and source like 'boil.additions%'`.
   - AC3: make a copy of recipe 1155 without `strike_l`:
     `docker exec -i supabase-db psql -X -U postgres -d postgres -c "insert into app.recipe (brief_id, style_id, batch_l, efficiency_pct, targets, og, fg, abv, ibu, srm, calc_version, process) select brief_id, style_id, batch_l, efficiency_pct, targets, og, fg, abv, ibu, srm, calc_version, process #- '{mash,volumes,strike_l}' from app.recipe where id = 1155 returning id"`
     (measured: it inserts one row and returns its id). POST a batch with that `recipeId`.
   - Clean up: `delete from app.batch where id in (<the step 4 batch>, <the AC2 batch>)`, then
     `delete from app.recipe where id in (<the AC2 copy>, <the AC3 copy>)`, each with the same
     `docker exec … psql -c` (the batches first: a batch points at its recipe).

   **Why:** the unit tests will prove AC2 and AC3 on the pure function; this shows the whole
   path, from the database to the rows and the 400 the UI will show. A copy of the recipe keeps
   recipe 1155 itself untouched. `jsonb_insert` is Postgres's "this JSON with a new value put at
   this path" (index 0 is the front of the list); `#-` is "this JSON without the key at this
   path". Deleting the batch removes its items and steps too (`on delete cascade`).

   **Check yourself:** AC2: two rows, *Add Columbus* `boil.additions[1]` first, then *Add
   Cascade* `boil.additions[0]`: sorted longest first, each pointing at its own place in the
   `process`. AC3: the POST answers 400, `application/problem+json`, with a detail holding
   `$.mash.volumes` and *missing required properties including: 'strike_l'*.
   `select count(*) from app.batch` is 0 again, and recipe 1155 is unchanged.

   No commit.

6. **Run every check and ask for a review** (say "review a1-08").

   **Do:** in `app/`, `dotnet format --verify-no-changes`, `dotnet build -warnaserror` and
   `dotnet test`.

   **Why:** the hook ran these at each commit; running them once more on the finished branch is
   what the review starts from.

   **Check yourself:** all three pass; `git status` shows nothing of this ticket uncommitted.

   No commit.

## Files you will touch

- `app/api/Features/Batches/BrewProcess.cs`: new; the process records and `BrewProcess.Read`.
- `app/api/Features/Batches/BrewDaySteps.cs`: new; `PlannedValue`, `BrewDayStep` and
  `BrewDaySteps.Generate`.
- `app/api/Features/Batches/BatchEndpoints.cs`: `CreateBatch` refuses a recipe without an OG,
  reads the process (400 when it cannot) and saves the steps with the batch.

## Before you ask for a review

- [ ] AC1: step 4's 14 rows match the table, in order.
- [ ] AC2: the step 5 copy gives Columbus (60) before Cascade (15), each with its own index.
- [ ] AC3: the stack answered 400 naming `$.mash.volumes` and `'strike_l'`.
- [ ] AC4: the saved steps' sources exist in the `process`, apart from `chill` and `og`.
- [ ] No number in `BrewDaySteps.cs` is computed: every `Value` is a record property or `og`.
- [ ] The trial batches and the recipe copy are deleted.
- [ ] `dotnet format --verify-no-changes`, `dotnet build -warnaserror`, `dotnet test` pass.
- [ ] Every step is committed; `git status` shows nothing of this ticket left.
