# Test lesson: a1-08 · Brew-day step generator

## What you will test

| # | Behaviour | AC | Level | Why this level |
|---|---|---|---|---|
| T1 | Recipe 1155's process gives the 14 steps in order, each with its source | AC1, AC4 | unit: `BrewDaySteps.Generate` called directly | A pure function: a string in, a list out. No container, no HTTP, so the test runs in milliseconds and a failure points at the generator alone |
| T2 | Every planned value is copied with its key and unit | AC1 | unit | The same function. Separate from T1: a wrong number and a wrong order are different bugs and should fail different tests |
| T3 | Empty lists (salts, boil additions, whirlpool, pitch) give no steps, not an error | ticket | unit | Built from the fixture with `with`, so only the lists change |
| T4 | Boil additions come longest first, each keeping its own index | AC2 | unit | The subtle part of the generator; the review measured the wrong version |
| T5 | A process without `strike_l` throws, naming the key and its place | AC3 | unit: `BrewProcess.Read` | The message is made by `Read`'s options; this test pins them |
| T6 | Creating a batch saves the generator's steps as `batch_step` rows | AC4 | API integration: `ApiFactory`, as in `BatchEndpointsTests` | Only the real endpoint and database show that the steps are saved, with phase, position, date and `planned` JSON the UI can read |

T1 to T5 go in a new file `app/api.Tests/Features/Batches/BrewDayStepsTests.cs`; T6 goes into
the existing `BatchEndpointsTests.cs`. API tests today: 14. After this lesson: 20.

What not to test, and why:

- **The 400 through the API for a broken process.** It needs a second seeded recipe with a
  `process`, and your existing tests find "the" recipe with `Where(r => r.Process != null)` and
  `SingleAsync`, which would then fail. The `try`/`catch` is two lines, reviewed, and checked on
  your stack (review round 2, AC3). T5 tests the part that makes the message.
- **The "no OG" 400.** No AC asks for it, and none of the 53 recipes with a process has a null
  OG.
- **The labels** (`Strike water`, `Temperature`). They are display text for a1-10, not values;
  testing them would make every wording change a red test.
- **Every way JSON can be malformed.** A wrong type or a `null` is System.Text.Json's behaviour,
  not yours. T5 covers the one rule you rely on: a missing key fails.

## Steps

Every step ends with `dotnet test` green and a commit. To "see it fail", you break the API's code
for one run and then put it back exactly. Check that `git diff app/api/` is empty before you
commit.

1. **Check where you are.**

   **Do:** `git branch --show-current`, `git status`, and `dotnet test` in `app/`.

   **Why:** a clean, green start, so a red test later is yours to read and not left over.

   **Check yourself:** branch `a1-08-brew-day-steps`; nothing uncommitted; *Passed: 14*.

   No commit.

2. **T1: recipe 1155 gives the steps in order, each with its source.**

   **Read first (about 20 minutes).**
   - [Unit testing C# with xUnit](https://learn.microsoft.com/dotnet/core/testing/unit-testing-csharp-with-xunit):
     "Create a test" only. You know `[Fact]` from your API tests; the new part
     is a test that calls a function directly, with no factory.
   - [Tuple types](https://learn.microsoft.com/dotnet/csharp/language-reference/builtin-types/value-tuples):
     "Tuple field names" and "Tuple equality". Two tuples are equal when each of their values is.
   - [xUnit, hash sets vs. linear containers](https://xunit.net/docs/hash-sets-vs-linear-containers):
     the first paragraph. `Assert.Equal` on two sequences compares them item by item, in order.

   **2a. The file, the class and the fixture.**

   **Do:** a new file `app/api.Tests/Features/Batches/BrewDayStepsTests.cs`, namespace
   `HomebrewApp.Tests.Features.Batches`, with a `public class BrewDayStepsTests`: no attribute,
   no constructor. In it, a `private static readonly string s_process` set to the fixture's text:
   `File.ReadAllText` of `Path.Combine` of `CommonDirectoryPath.GetProjectDirectory().DirectoryPath`
   and `"TestData/recipe-1155-process.json"`, the same path `ApiFactory.InitializeAsync` builds.
   Import `CommonDirectoryPath` (from `DotNet.Testcontainers.Builders`, as `ApiFactory` does).

   **Why:** these are **unit tests**: they call the code directly, with no database, so they
   need no `[Collection]` and no `ApiFactory`, and they run without the container. The fixture
   is the same `process` the integration tests seed, so every test of this ticket speaks about
   recipe 1155. It is read once, into a `static readonly` field, because no test changes it.

   **2b. Arrange and act.**

   **Do:** a `[Fact]` method `public void Generate_Recipe1155_GivesTheStepsInOrder()`. First
   line: `steps` is `BrewDaySteps.Generate` of `BrewProcess.Read(s_process)` and `1.0402m` (the
   seeded recipe's OG). Import the API's `HomebrewApp.Features.Batches`.

   **Why:** `void`, not `async Task`: nothing here waits. The name says what is tested, the
   situation and the result, like your `CreateBatch_TwiceOnEmptyTable_NumbersOneAndTwo`. The `m`
   makes `1.0402` a `decimal`, the type `Generate` takes.

   **2c. The expected list.**

   **Do:** a local array `expected` whose type is a tuple of two named strings,
   `(string Title, string Source)[]`, set with a collection expression holding these 14 tuples,
   each written as `("…", "…")`, in this order:

   | Title | Source |
   |---|---|
   | `Strike water salts` | `water.salts` |
   | `Sparge water salts` | `water.salts` |
   | `Heat strike water` | `mash.volumes.strike_l` |
   | `Mash in` | `mash.volumes.grist_kg` |
   | `saccharification rest` | `mash.steps[0]` |
   | `mash-out` | `mash.steps[1]` |
   | `Sparge` | `mash.volumes.sparge_l` |
   | `Pre-boil volume` | `mash.volumes.preboil_l` |
   | `Boil` | `boil.boil_min` |
   | `Add Columbus` | `boil.additions[0]` |
   | `Whirlpool Citra` | `boil.whirlpool[0]` |
   | `Chill` | `chill` |
   | `Measure OG` | `og` |
   | `Pitch SafAle US-05` | `fermentation.pitch[0]` |

   **Why:** this list *is* AC1 and AC4, written so a reader sees the whole brew day in one
   place. Each source was checked against the fixture in review round 2, so pinning them here
   keeps them right. A **tuple** pairs the two values without a new record type just for the
   test; naming its parts (`Title`, `Source`) makes the failure message and the code read well.

   **2d. Assert.**

   **Do:** `Assert.Equal` with `expected` first, then `steps.Select(…)` turning each step into a
   `(s.Title, s.Source)` tuple.

   **Why:** expected first, actual second: xUnit labels them that way in the message. Comparing
   `(Title, Source)` pairs checks the order, the titles and the sources at once.

   **Watch out:** `Assert.Equal` on the steps themselves, for example against a second
   `Generate` call. Measured: *Assert.Equal() Failure: Collections differ*, even though the two
   lists hold the same steps. A record's equality compares each property with that type's own
   `Equals`, and a `List<PlannedValue>` is only equal to *the same* list object, not to another
   list with the same items. That is why the tests compare tuples made from the steps.

   **2e. See it fail.**

   **Do:** in `BrewDaySteps.cs`, change the pre-boil step's source back to round 1's
   `mash.volumes.pre_boil_volume`, run `dotnet test`, then undo it.

   **Why:** a test you have never seen fail may check nothing. Measured: *Assert.Equal()
   Failure: Collections differ* with an arrow at *pos 7*, the *Expected* line showing
   `("Pre-boil volume", "mash.volumes.preboil_l")` and the *Actual* line
   `("Pre-boil volume", "mash.volumes.pre_boil_volume")`. This is the bug round 1 found by hand.

   **Check yourself:** after the undo, `git diff app/api/` is empty; *Passed: 15*.

   **Commit:** `git add app/api.Tests/Features/Batches/BrewDayStepsTests.cs`, message
   `test the brew-day steps' order and sources`.

3. **T2: every planned value is copied.**

   **Read first (5 minutes).**
   - [Projection operations, `SelectMany`](https://learn.microsoft.com/dotnet/csharp/linq/standard-query-operators/projection-operations#selectmany):
     the first example. `SelectMany` flattens: one list per step becomes one long list.

   **Do:** a second `[Fact]`, `Generate_Recipe1155_CopiesThePlannedValues`, starting with the
   same `steps` line as T1. Then an `expected` array of four-part tuples,
   `(string Title, string Key, decimal Value, string Unit)[]`, with these 19 rows in this order
   (values as `decimal` literals, with `m`):

   | Title | Key | Value | Unit |
   |---|---|---|---|
   | `Strike water salts` | `gypsum` | `7.2m` | `g` |
   | `Strike water salts` | `calcium chloride` | `0.3m` | `g` |
   | `Sparge water salts` | `gypsum` | `12.1m` | `g` |
   | `Sparge water salts` | `calcium chloride` | `0.5m` | `g` |
   | `Heat strike water` | `strike_l` | `11.1m` | `L` |
   | `Heat strike water` | `strike_c` | `72.7m` | `°C` |
   | `Mash in` | `grist_kg` | `3.7m` | `kg` |
   | `saccharification rest` | `temp_c` | `66.5m` | `°C` |
   | `saccharification rest` | `minutes` | `60m` | `min` |
   | `mash-out` | `temp_c` | `77m` | `°C` |
   | `mash-out` | `minutes` | `10m` | `min` |
   | `Sparge` | `sparge_l` | `18.6m` | `L` |
   | `Pre-boil volume` | `preboil_l` | `26m` | `L` |
   | `Boil` | `boil_min` | `60m` | `min` |
   | `Add Columbus` | `g` | `18m` | `g` |
   | `Add Columbus` | `at_min` | `60m` | `min` |
   | `Whirlpool Citra` | `g` | `13m` | `g` |
   | `Measure OG` | `og` | `1.0402m` | `SG` |
   | `Pitch SafAle US-05` | `amount` | `16m` | `g` |

   Assert: `Assert.Equal` with `expected`, then `steps.SelectMany(…)` whose lambda takes a step
   `s` and returns `s.PlannedValues.Select(…)` turning each value `v` into
   `(s.Title, v.Key, v.Value, v.Unit)`.

   **Why:** every number on the checklist is here, next to the step it belongs to, so a value
   copied from the wrong key fails with the step's name in the message. Chill has no row: it has
   no planned values. The label is left out ("What not to test"). The inner lambda can use `s`
   from the outer one: a lambda sees the variables around it.

   **See it fail:** in the *Sparge water salts* step, use `s.StrikeG` instead of `s.SpargeG`
   for a moment. Measured: *Collections differ* at *pos 2*, *Expected* `("Sparge water salts",
   "gypsum", 12.1, "g")`, *Actual* `("Sparge water salts", "gypsum", 7.2, "g")`. T1 still
   passes, because the order is right. Undo it.

   **Check yourself:** `git diff app/api/` is empty; *Passed: 16*.

   **Commit:** `app/api.Tests/Features/Batches/BrewDayStepsTests.cs`, message
   `test that the planned values are copied`.

4. **T3: empty lists give no steps.**

   **Read first (5 minutes).**
   - [Records, "Nondestructive mutation"](https://learn.microsoft.com/dotnet/csharp/language-reference/builtin-types/record#nondestructive-mutation):
     the first example.

   **Do:** a `[Fact]`, `Generate_EmptyLists_GiveNoSteps`.
   - Arrange: `process` is `BrewProcess.Read(s_process)`. Then `empty` is `process` followed by
     `with` and curly braces setting three properties: `Water` to a `new ProcessWater([])`,
     `Boil` to `process.Boil with { … }` setting `Additions` and `Whirlpool` to `[]`, and
     `Fermentation` to a `new ProcessFermentation([])`.
   - Act: `steps` is `Generate` of `empty` and `1.0402m`.
   - Assert: a `string[] expected` with these nine titles, in order: `Heat strike water`,
     `Mash in`, `saccharification rest`, `mash-out`, `Sparge`, `Pre-boil volume`, `Boil`,
     `Chill`, `Measure OG`; then `Assert.Equal` with `steps.Select(s => s.Title)`.

   **Why:** a **`with` expression** makes a copy of a record with some properties changed; the
   original stays as it was. So the test starts from the real process and changes only what it is
   about, instead of writing a whole `process` by hand. Nested records need a nested `with`:
   `Boil` is replaced by a copy of the old `Boil` with two lists emptied. `mash.additions` is
   already empty in 1155. Comparing titles is enough here: the test is about which steps exist.

   **See it fail:** in `BrewDaySteps.cs`, change `Count > 0` to `Count >= 0` for a moment.
   Measured: *Collections differ* at *pos 0*: *Actual* starts with `"Strike water salts",
   "Sparge water salts"`, two salt steps with nothing to weigh. Undo it.

   **Check yourself:** `git diff app/api/` is empty; *Passed: 17*.

   **Commit:** `app/api.Tests/Features/Batches/BrewDayStepsTests.cs`, message
   `test that empty lists give no steps`.

5. **T4: boil additions come longest first.**

   **Do:** a `[Fact]`, `Generate_BoilAdditions_LongestFirstWithTheirOwnIndex`.
   - Arrange: from `process` as in T3, `twoHops` is a `with` copy whose `Boil` has `Additions`
     set to two `new BoilAddition(…)`s, in this order: `"Cascade", 10m, 15m`, then
     `"Columbus", 18m, 60m`.
   - Act: `Generate` of `twoHops` and `1.0402m`.
   - Assert: an expected `(string Title, string Source)[]` holding
     `("Add Columbus", "boil.additions[1]")` then `("Add Cascade", "boil.additions[0]")`;
     `Assert.Equal` with the steps whose `Source` starts with `"boil.additions"` (a `Where`
     with `StartsWith`), turned into `(Title, Source)` tuples as in T1.

   **Why:** AC2 needs an input in the wrong order, and 1155 has only one boil addition. The
   15-minute hop comes first in the list, so a generator that does not sort fails. The sources
   check the second half: each addition keeps its index in the `process`, not its sorted
   position. The `Where` keeps the test about boil additions only, so it does not repeat T1.

   **See it fail:** remove the `.OrderByDescending(…)` from the boil additions loop for a
   moment. Measured: *Collections differ* at *pos 0*, *Actual* `("Add Cascade",
   "boil.additions[0]"), ("Add Columbus", "boil.additions[1]")`. Undo it.

   **Check yourself:** `git diff app/api/` is empty; *Passed: 18*.

   **Commit:** `app/api.Tests/Features/Batches/BrewDayStepsTests.cs`, message
   `test that boil additions come longest first`.

6. **T5: a missing key names itself and its place.**

   **Read first (10 minutes).**
   - [How to use a JSON DOM, "Use `JsonNode`"](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/use-dom#use-jsonnode):
     the first example. A `JsonNode` is JSON you can change in memory.
   - [xUnit analyzer rule xUnit2015](https://xunit.net/xunit.analyzers/rules/xUnit2015):
     "Reason for rule". The generic `Assert.Throws<T>` returns the exception, so you can check
     it further.

   **Do:** a `[Fact]`, `Read_WithoutStrikeL_ThrowsNamingTheKeyAndItsPlace`.
   - Arrange: `node` is `JsonNode.Parse(s_process)` followed by `!`. Then one line:
     `node["mash"]!["volumes"]!`, `.AsObject()`, `.Remove("strike_l")`. Import `JsonNode` from
     `System.Text.Json.Nodes`.
   - Act and assert in one: `exception` is `Assert.Throws<JsonException>` with a lambda that
     calls `BrewProcess.Read(node.ToJsonString())`. Import `JsonException` from
     `System.Text.Json`.
   - Assert: `Assert.Equal("$.mash.volumes", exception.Path)` and
     `Assert.Contains("'strike_l'", exception.Message)`.

   **Why:** `T5` changes the JSON, not a record, because `Read` reads JSON: the missing key
   has to be missing in the text. `JsonNode` removes exactly that key, from `mash.volumes` only
   (the `water.volumes` copy stays, so the test also shows `Read` reads the right one). The
   lambda hands `Read` to `Assert.Throws`, which calls it and catches what it throws; calling
   `Read` directly would end the test with the exception. The two asserts are AC3: the place
   and the key. `Contains`, not `Equal`, for the message: the rest of the sentence is
   System.Text.Json's wording, which you do not own.

   **Watch out:** the indexers without `!`. Measured: *warning CS8602: Dereference of a possibly
   null reference.* A key may be missing, so each indexer may return null. The hook builds with
   `-warnaserror`, so it refuses the commit. The `!` says "the fixture has these keys".

   **See it fail:** in `BrewProcess.cs`, set `RespectRequiredConstructorParameters` to `false`
   for a moment. Measured: *Assert.Throws() Failure: No exception was thrown · Expected:
   typeof(System.Text.Json.JsonException)*. That is the silent `StrikeL = 0` from the lesson.
   Undo it.

   **Check yourself:** `git diff app/api/` is empty; *Passed: 19*.

   **Commit:** `app/api.Tests/Features/Batches/BrewDayStepsTests.cs`, message
   `test that a missing key names itself`.

7. **T6: creating a batch saves its brew-day steps.** In `BatchEndpointsTests.cs`, after the
   other tests.

   **Read first (5 minutes).**
   - [`Assert.All` in xUnit's source](https://github.com/xunit/assert.xunit/blob/v2/CollectionAsserts.cs):
     the comment above the first `All<T>` (xUnit 2 has no API page for it). It runs the checks in
     a lambda for every item, and fails when one item fails them.

   **7a. Strict options for reading `planned`.**

   **Do:** at the top of the class, a `private static readonly JsonSerializerOptions
   s_plannedOptions` with `PropertyNamingPolicy = JsonNamingPolicy.CamelCase` and
   `RespectRequiredConstructorParameters = true`. Import `System.Text.Json`.

   **Why:** the test reads each row's `planned` back into `PlannedValue`s. These options only
   accept the names a1-10's UI will read (`key`, `value`, …): with `CamelCase` a property is
   looked up exactly as `key`, and a missing one fails.

   **Watch out:** reading with `JsonSerializerOptions.Web` instead. Measured: the test still
   passes when the endpoint writes `Key` with a capital, because the web defaults ignore case
   when reading. The test would then miss the very bug it is there for.

   **7b. Arrange: the recipe's process and OG.**

   **Do:** a `[Fact]`, `public async Task CreateBatch_FromRecipe_SavesItsBrewDaySteps()`. Three
   variables declared before a scope: `recipeId` (`long`), `process` (`string`), `og`
   (`decimal`). In a scope with a context, as your other tests do: the recipe is
   `context.Recipes.SingleAsync` with the lambda `r => r.Process != null`; set the three from
   its `Id`, its `Process` with `!`, and its `OG` with `!.Value`.

   **Why:** the expected steps are computed from what the recipe holds in the test database, so
   the test does not repeat T1's list. The `!`s are safe: the condition just found a recipe with
   a process, and the seed gives it an OG.

   **7c. Act: create the batch.**

   **Do:** as in `CreateBatch_FromRecipe_CopiesItems`: `factory.CreateClient()`,
   `PostAsJsonAsync` with a `new CreateBatchRequest(recipeId, "Test name 1", new DateOnly(2026,
   11, 25))`, `Assert.Equal` on `HttpStatusCode.Created`, then `ReadFromJsonAsync<BatchResponse>`
   and `Assert.NotNull` on it.

   **Why:** status first, then the body, as your other tests do, so a failed create says so
   instead of failing later with a confusing message.

   **7d. The expected steps.**

   **Do:** `expected` is `BrewDaySteps.Generate(BrewProcess.Read(process), og)`.

   **Why:** T1 to T5 already prove what `Generate` returns. This test is about something else:
   that the endpoint *saves exactly that*. So the generator's own output is the expected value.
   This is not circular: a bug in `Generate` is T1's to catch, and a bug in saving is this
   test's.

   **7e. Read the rows and assert.**

   **Do:** in a second scope with a context: `steps` is `context.BatchSteps` with a `Where` on
   `BatchId` equal to the response's `Id`, `OrderBy` `Position`, `ToListAsync`. Then five
   asserts:
   - `Assert.Equal` of `expected.Select(s => s.Title)` and `steps.Select(s => s.Title)`;
   - the same for `Source`;
   - `Assert.Equal` of `Enumerable.Range(0, expected.Count)` and the steps' `Position`s;
   - `Assert.All(steps, …)` with a lambda in curly braces holding two `Assert.Equal`s: `"brew_day"`
     and the step's `Phase`; `new DateOnly(2026, 11, 25)` and its `StepDate`;
   - `Assert.Equal` of `expected.SelectMany(s => s.PlannedValues)` and `steps.SelectMany(…)`
     whose lambda is `JsonSerializer.Deserialize<List<PlannedValue>>` of the row's `Planned`
     with `s_plannedOptions`, followed by `!`.

   Last line, still in the scope: delete the batch, as `CreateBatch_FromRecipe_CopiesItems`
   does.

   **Why:** each assert is one property of a saved step: what it says, where it came from, its
   place, its phase and date, and its planned values as a1-10 will read them. `PlannedValue` has
   no lists inside, so two of them are equal when their values are, and `SelectMany` can compare
   them directly (unlike the steps in T1's Watch out). `Enumerable.Range(0, n)` is 0, 1, …, n−1:
   the positions with no gap and no repeat. The delete keeps the shared container clean for the
   next test (the other tests empty the table themselves, but this one should not rely on it).

   **7f. See it fail.**

   **Do:** in `BatchEndpoints.cs`, remove `, JsonSerializerOptions.Web` from the `Serialize`
   call for a moment and run the test. Then undo it.

   **Why:** measured: *System.Text.Json.JsonException : JSON deserialization for type
   'HomebrewApp.Features.Batches.PlannedValue' was missing required properties including: 'key',
   'label', 'value', 'unit'.* The endpoint wrote `Key`, `Label`, … and the strict options of 7a
   refused them.

   **Check yourself:** `git diff app/api/` is empty; *Passed: 20*.

   **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
   `test that creating a batch saves its steps`.

8. **Run everything and ask for a test review** (say "review the tests").

   **Do:** in `app/`, `dotnet format --verify-no-changes`, `dotnet build -warnaserror` and
   `dotnet test`.

   **Why:** the hook ran these at each commit; once more on the finished branch is what the test
   review starts from.

   **Check yourself:** all three pass, *Passed: 20*; `git status` shows nothing of this ticket.

   No commit.

## Before you ask for a test review

- [ ] T1–T5 in `BrewDayStepsTests.cs`, T6 in `BatchEndpointsTests.cs`; *Passed: 20*.
- [ ] You saw each test fail once, with the break from its step, and `git diff app/api/` is empty.
- [ ] Each test's name states the situation and the result.
- [ ] No test compares whole `BrewDayStep`s; T6 reads `planned` with the strict options.
- [ ] Every step is committed; `git status` shows nothing of this ticket left.
