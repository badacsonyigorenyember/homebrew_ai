# Test lesson: a1-09 · Brew-day checklist

## What you will test

| # | Behaviour | AC | Level | Why this level |
|---|---|---|---|---|
| T1 | A created batch is read back with its items sorted by kind and its 14 brew-day steps, none done | ticket | API integration: `ApiFactory`, as in `BatchEndpointsTests` | The grouping comes from the `Include`s and the ingredient's `kind` in the database; only a real query shows them |
| T2 | An unknown batch gives a 404 problem | AC3 | API integration | The status code is the contract the page relies on; review round 1 found it was 400 |
| T3 | `done: true` sets the time from the clock, and a second read still has it | AC1 | API integration, with a fixed clock (steps 7–9) | The time is saved in Postgres; without `AsTracking()` the answer looks right and nothing is saved. The clock is fixed, so the test knows the exact time to expect |
| T4 | `done: false` clears the time | AC2 | API integration | Round 1's bug: `false` set a time |
| T5 | A step of another batch gives a 404 problem and stays unticked | AC3 | API integration | The `BatchId` check in the query is the only thing that stops it |
| C1 | Ticking a step shows a time, moves the count and sends `{"done":true}` | AC1 | component: MSW, as in `batches.test.tsx` | The page's own behaviour: click, request, refetch, new screen |
| C2 | A failed tick shows the message and the box goes back | AC4 | component | The part that only the page decides: `isPending`, `variables`, `onSuccess` |
| C3 | An unknown batch shows "Batch not found" | AC3 | component | That a 404 is an answer, not an error: thrown, it would be retried and the page would say "Loading..." |

Before the new tests, three helpers are extracted from the existing
`app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, because their lines are repeated there
today and the new tests need them too (steps 2–4); the existing tests switch to them and stay
green. T1–T5 then go at the end of that file. C1–C3 go in a new file
`app/web/src/features/batches/batchPage.test.tsx`.
Tests today: API 20, web 15. After this lesson: API 25, web 18.

What not to test, and why:

- **The order of the items in a group.** The query has no `OrderBy` for items, so the database
  promises no order. Today it happens to be the order they were inserted (measured), but a test
  that relies on that can break with no code change. T1 sorts the names before comparing.
- **Extras.** The test seed has no `misc` or `water_salt` ingredient, and adding one would change
  the seed every other test reads. T1 checks that `Extras` is empty; the `is not` pattern was
  checked on your stack with batch 13 (review round 2: "Orange peel whirlpool 15 min").
- **A PATCH without `done`.** No AC asks for it today; a1-10 adds the fields that use it and
  tests it there.
- **The time's format** (`02:56 PM`). It depends on the computer's language and time zone, so a
  test of the exact text would pass on your machine and fail on another. C1 checks that *a* time
  shows.
- **The numbers and the recipe list on the page.** They are display only, reviewed in the
  browser, and no AC is about them.

## Steps

Every step ends with the tests green and a commit. To "see it fail", you break the app's code
for one run and then put it back exactly. Check that `git diff app/api/` (or `app/web/src/`,
apart from the test file) is empty before you commit.

1. **Check where you are.**

   **Do:** `git branch --show-current`, `git status`, then `dotnet test` in `app/` and
   `npm test -- --run` in `app/web`.

   **Why:** a clean, green start, so a red test later is yours to read and not left over.

   **Check yourself:** branch `a1-09-brew-day-checklist`; nothing uncommitted; *Passed: 20*; web
   *Tests 15 passed*.

   No commit.


2. **Extract `CreateTestBatchAsync`, and switch four tests to it.**

   **Read first (5 minutes).**
   - [Refactoring, "Extract Function"](https://refactoring.com/catalog/extractFunction.html):
     the motivation paragraph. Code that says *what* it does behind a name, instead of *how*,
     at every place it is needed.

   **2a. The helper.**

   **Do:** at the bottom of `BatchEndpointsTests`, a `private async Task<BatchResponse>
   CreateTestBatchAsync(HttpClient client)`. Its body:
   - a `long recipeId`; in a scope with a context, set it from `context.Recipes`, `Where`
     `r.Process != null`, `Select` the `Id`, `SingleAsync`;
   - `response` is `client.PostAsJsonAsync` to `"/api/batches"` with a `new
     CreateBatchRequest(recipeId, "Test name 1", new DateOnly(2026, 12, 5))`;
   - `Assert.Equal(HttpStatusCode.Created, …)` on its status;
   - `batch` is `ReadFromJsonAsync<BatchResponse>()`, then `Assert.NotNull(batch)`, then
     `return batch;`.

   **Why:** the same ten lines, look up the recipe, post, check 201, read the batch, are in four
   of your tests today, and all five new tests need them too. An **extracted method** says what
   the lines are for in its name, and a fix to them happens in one place. Its asserts make a
   failed create stop the test right there, saying so, instead of failing later in a confusing
   place. After `Assert.NotNull`, the compiler knows `batch` is not null, so the return needs no
   `!`. A **private method** in this class, not an extension method: only this file uses it, and
   it needs the class's `factory`.

   **Watch out:** emptying the table (`ExecuteDeleteAsync()` on all batches) inside the helper.
   T5 (step 12) creates two batches, so the second call would delete the first, and the test
   would check a batch that no longer exists. A test that needs an empty table says so itself
   (step 4).

   **2b. Switch the existing tests.** In `BatchEndpointsTests.cs` (line numbers as committed):

   | Test | Lines | What changes |
   |---|---|---|
   | `CreateBatch_TwiceOnEmptyTable_NumbersOneAndTwo` | 29, 36–39, 44–56 | The recipe lookup goes; the scope keeps only the delete line. `first` and `second` are two helper calls; assert `first.Number` is 1 and `second.Number` is 2 (no `?.` any more) |
   | `CreateBatch_FromRecipe_CopiesItems` | 62–64, 71–81, 86–93 | The recipe lookup goes; the first scope keeps only the delete line. `batchResponse` comes from the helper. The recipe-items query moves into the second scope, before the batch items, filtered on `batchResponse.RecipeId`, so `recipeItems` becomes a `var` there |
   | `CreateBatch_RecipeItemChangedAfterwards_BatchItemKeepsItsValue` | 118–121, 125–133 | `batchResponse` comes from the helper; `item` is `batchResponse.Items.First()`; keep `Assert.NotNull(item.SourceItemId)` |
   | `ListBatches_AfterCreate_ContainsTheBatch` | 231–234, 238–243, 247 | The recipe lookup and the post go; `createContent` comes from the helper; its `Assert.NotNull` goes |

   Left as they are, and why:
   - `CreateBatch_FromRecipe_SavesItsBrewDaySteps` (261–277): it needs the recipe's `Process`
     and `OG`, not only its id, and it checks its own brew date, 2026-11-29, on every step.
   - `CreateBatch_RecipeWithoutProcess_Returns400Problem`, `CreateBatch_UnknownRecipe_Returns404Problem`
     and `CreateBatch_WithoutNameAndBrewDate_Returns400PerField` (178, 192, 212): they post a
     request that must fail, so the helper's `Created` check is wrong for them. The two of them
     that look up the recipe without a process (168–174, 202–208) share those seven lines, but
     only twice, which is not enough to extract.

   **Why:** once the helper exists, a copy left behind is a second place to fix next time, so
   every place switches in the same commit. `BatchResponse` carries the `RecipeId`, so
   `CopiesItems` can read the recipe items after the create instead of before it.

   **Check yourself:** `dotnet test`: *Passed: 20*, the same tests, still green.

   **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
   `extract a helper that creates a test batch`.

3. **Extract `DeleteBatchAsync`, and switch four tests to it.**

   **Do:** below `CreateTestBatchAsync`, a `private async Task DeleteBatchAsync(long id)`: in an
   `await using var scope`, get the context and run `context.Batches.Where(b => b.Id ==
   id).ExecuteDeleteAsync()`. Then use it at the end of these tests:

   | Test | Line | What changes |
   |---|---|---|
   | `CreateBatch_FromRecipe_CopiesItems` | 108 | The line leaves the scope; `await DeleteBatchAsync(batchResponse.Id)` after it |
   | `CreateBatch_RecipeItemChangedAfterwards_BatchItemKeepsItsValue` | 162 | Replaced; the scope and context at 115–116 then have no use left, so they go too |
   | `ListBatches_AfterCreate_ContainsTheBatch` | 251 | Replaced with `createContent.Id` |
   | `CreateBatch_FromRecipe_SavesItsBrewDaySteps` | 300 | The line leaves the second scope; the call goes after it |

   **Why:** every test that creates a batch removes it, so the shared container (one database for
   all API tests) stays as the next test expects; the line was written four times. Deleting the
   batch deletes its items and steps too: the foreign keys in `db/061_app_batch.sql` cascade.

   **Check yourself:** *Passed: 20*.

   **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
   `extract a helper that deletes a test batch`.

4. **Extract `DeleteAllBatchesAsync`, and switch three tests to it.**

   **Do:** a `private async Task DeleteAllBatchesAsync()`, the same as `DeleteBatchAsync` without
   the `Where`. Each of these tests then starts with `await DeleteAllBatchesAsync();`, and the
   scope that held the line goes:

   | Test | Lines |
   |---|---|
   | `CreateBatch_TwiceOnEmptyTable_NumbersOneAndTwo` | 30–40 (only the delete was left after step 2) |
   | `CreateBatch_FromRecipe_CopiesItems` | 65–82 (likewise) |
   | `ListBatches_AfterCreate_ContainsTheBatch` | 226–229 |

   **Why:** "empty the table first" is what these three tests need for their numbers and lists to
   mean something; with a name, the test's first line says so. A separate method, not a flag on
   `DeleteBatchAsync`: two plain methods read better than one with a "delete all" switch.

   **Check yourself:** *Passed: 20*.

   **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
   `extract a helper that empties the batch table`.

5. **T1: a batch is read back with its items by kind and its steps.**

   **Read first (10 minutes).**
   - [`HttpClientJsonExtensions`](https://learn.microsoft.com/dotnet/api/system.net.http.json.httpclientjsonextensions):
     the list of methods. You know `PostAsJsonAsync`; this lesson also uses `GetFromJsonAsync`
     and `PatchAsJsonAsync`, which work the same way.
   - [Collection expressions](https://learn.microsoft.com/dotnet/csharp/language-reference/operators/collection-expressions):
     the first example. `["a", "b"]` makes a list wherever a list is expected, here as
     `Assert.Equal`'s expected value.

   **5a. `GetBatchAsync`.**

   **Do:** next to the other helpers, a `private static async Task<BatchDetailResponse>
   GetBatchAsync(HttpClient client, long id)`: `batch` is `client.GetFromJsonAsync<BatchDetailResponse>`
   with a string interpolation of `/api/batches/` and `id`; `Assert.NotNull(batch)`; return it.

   **Why:** reading a batch back comes seven times in this lesson: once in T1, twice each in
   T3, T4 and T5. `GetFromJsonAsync` sends the GET and reads the JSON into your C# record in one
   call; reading the API's own type means a renamed property is a compile error here, not a
   silent `null`. `static`: it needs nothing from the class, only the client it is given. No
   existing test reads a batch by id, so there is nothing to switch. Until 5b uses it, it is
   unused; that is no error in C#.

   **5b. Arrange and act.**

   **Do:** a `[Fact]`, `public async Task
   GetBatch_AfterCreate_ReturnsItsItemsByKindAndItsBrewDaySteps()`: `client` is
   `factory.CreateClient()`; `created` is `await CreateTestBatchAsync(client)`; `batch` is
   `await GetBatchAsync(client, created.Id)`.

   **5c. Assert.**

   **Do:** in this order:
   - `Assert.Equal("Test name 1", batch.Name)`;
   - `Assert.Equal` with `["Caramel 30 Malt", "Pale Ale Malt"]` and
     `batch.Items.Fermentables.Select(i => i.RawName).Order()`;
   - the same for `Hops` with `["Cascade", "Citra", "Columbus"]`;
   - `Assert.Equal(["SafAle US-05"], …)` for `Yeast`, without `Order` (one item);
   - `Assert.Empty(batch.Items.Extras)`;
   - `Assert.Equal(Enumerable.Range(0, 14), batch.Steps.Select(s => s.Position))`;
   - `Assert.All(batch.Steps, s => Assert.Null(s.DoneAt))`.

   Last line: `await DeleteBatchAsync(created.Id);`.

   **Why:** the seed's recipe has two malts, three hops and one yeast (its comment in
   `TestData/seed.sql` says so). `Order()` sorts the names, because the API promises no order
   inside a group ("What not to test"). The positions 0 to 13 prove three things at once: there
   are 14 steps, they come in order, and none is missing. A new batch has nothing ticked yet.

   **5d. See it fail.**

   **Do:** in `BatchEndpoints.cs`, change `.Include(b => b.Items).ThenInclude(i =>
   i.Ingredient)` to `.Include(b => b.Items)` for a moment, run `dotnet test`, then undo it.

   **Why:** without the ingredient, every item's `Ingredient?.Kind` is `null`, so all six fall
   into Extras. Measured: *Assert.Equal() Failure: Collections differ*, *Expected:
   ["Caramel 30 Malt", "Pale Ale Malt"]*, *Actual: []*. Removing the steps `Include` instead
   gives *Expected: RangeIterator&lt;int&gt; [0, 1, 2, 3, 4, ···]*, *Actual: []*.

   **Check yourself:** after the undo, `git diff app/api/` is empty; *Passed: 21*.

   **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
   `test reading a batch with its items and steps`.

6. **T2: an unknown batch gives 404.**

   **Do:** a `[Fact]`, `GetBatch_UnknownId_Returns404Problem`: `client.GetAsync` of
   `/api/batches/` and `long.MaxValue`; then the two asserts of your
   `CreateBatch_UnknownRecipe_Returns404Problem`: `HttpStatusCode.NotFound`, and
   `"application/problem+json"` as the content type's `MediaType`.

   **Why:** `GetAsync`, not `GetBatchAsync`: `GetFromJsonAsync` throws on a 404 before you
   could look at the status. `long.MaxValue` is an id no test will ever create. The content type
   proves it is your problem answer, not ASP.NET's empty 404 for a route that does not exist.
   This and `CreateBatch_UnknownRecipe_Returns404Problem` share two assert lines; two lines with
   nothing to name are left as they are.

   **See it fail:** set the `GetBatch` problem's status back to `Status400BadRequest` (round 1)
   for a moment. Measured: *Assert.Equal() Failure: Values differ · Expected: NotFound · Actual:
   BadRequest*. Undo it.

   **Check yourself:** `git diff app/api/` is empty; *Passed: 22*.

   **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
   `test that an unknown batch gives 404`.

7. **Read the time from an injected `TimeProvider`.**

   **Read first (10 minutes).**
   - [What is TimeProvider?](https://learn.microsoft.com/dotnet/standard/datetime/timeprovider-overview):
     the opening section. A `TimeProvider` is a clock you ask for the time, instead of reading
     `DateTime.UtcNow` yourself.
   - [Testing with FakeTimeProvider](https://learn.microsoft.com/dotnet/core/extensions/timeprovider-testing):
     "Why use FakeTimeProvider" and "Best practices", item 1.

   **7a. The endpoint asks the clock.**

   **Do:** in `BatchEndpoints.cs`, give `UpdateStep` a parameter `TimeProvider timeProvider`,
   after `AppDbContext context`. In the ternary, replace `DateTime.UtcNow` with
   `timeProvider.GetUtcNow().UtcDateTime`.

   **Why:** a test cannot say what "now" is, so with `DateTime.UtcNow` T3 could only check that
   the time lies between two clock readings. Asked from an injected clock, the time is whatever
   the clock says: the real one in the app, a fixed one in the tests (step 9). This is
   **dependency injection**, the same way `UpdateStep` already gets its `AppDbContext`.
   `GetUtcNow()` returns a `DateTimeOffset`; `.UtcDateTime` turns it into the UTC `DateTime` the
   `DoneAt` property holds.

   **7b. Register the real clock.**

   **Do:** in `Program.cs`, after the `AddDbContext` call, `builder.Services.AddSingleton` with
   `TimeProvider.System`.

   **Why:** a minimal API takes a parameter from the services only if it is registered there,
   and ASP.NET Core does not register a `TimeProvider` for you. `TimeProvider.System` is the
   real clock, one for the whole app (a **singleton**).

   **Watch out:** forgetting 7b. Measured: every request to the API answers 500, *"Failure to
   infer one or more parameters"*, with the table ending in *timeProvider | UNKNOWN*. Your tests
   do **not** catch this once step 9 is done, because the test factory registers its own clock
   (measured: all tests green without 7b). That is why this step is checked on the running API.

   **Check yourself:** `dotnet build` and `dotnet test` pass. Then run the API and tick and
   untick a step on `/batches/13` in the browser: the time shows and goes again.

   **Commit:** `app/api/Features/Batches/BatchEndpoints.cs` and `app/api/Program.cs`, message
   `read the tick time from a TimeProvider`.

8. **Add the `FakeTimeProvider` package to the tests.**

   **Do:** in `app/api.Tests`, `dotnet add package Microsoft.Extensions.TimeProvider.Testing`.

   **Why:** `FakeTimeProvider` is Microsoft's clock for tests: it says whatever time you set,
   and only moves when you tell it to. Measured: the command adds version 11.0.1, and the build
   stays at 0 warnings.

   **Check yourself:** `HomebrewApp.Tests.csproj` has the new `PackageReference`;
   `dotnet test` passes.

   **Commit:** `app/api.Tests/HomebrewApp.Tests.csproj`, message `add the fake time provider`.

9. **A fixed clock in `ApiFactory`.**

   **Read first (5 minutes).**
   - [Integration tests, "Inject mock services"](https://learn.microsoft.com/aspnet/core/test/integration-tests#inject-mock-services):
     the first paragraph and its example. `ConfigureTestServices` runs after the app's own
     registrations, so what it registers wins.

   **9a. The clock.**

   **Do:** in `ApiFactory`, a public get-only property `Clock` of type `FakeTimeProvider`,
   initialised with a `new` one made from a `new DateTimeOffset(2026, 12, 5, 14, 0, 0,
   TimeSpan.Zero)`. Import `FakeTimeProvider` from `Microsoft.Extensions.Time.Testing`.

   **Why:** public, so a test can read what "now" is (`factory.Clock`). A whole second on
   purpose: Postgres keeps microseconds, so a time with no fraction comes back exactly as it
   went in. `TimeSpan.Zero` makes it UTC.

   **9b. Register it.**

   **Do:** in `ConfigureWebHost`, after the `UseSetting` line: `builder.ConfigureTestServices`
   with a lambda that takes `services` and calls `services.AddSingleton<TimeProvider>(Clock)`.
   Import `ConfigureTestServices` from `Microsoft.AspNetCore.TestHost`.

   **Why:** the app registered `TimeProvider.System` in step 7; this second registration comes
   later and is the one the endpoint gets. `<TimeProvider>` in angle brackets registers it as
   a `TimeProvider`, the type `UpdateStep` asks for, not as a `FakeTimeProvider`. All API tests
   share one factory, so they share this clock: it stays at 14:00:00 unless a test moves it, and
   none in this ticket does.

   **Check yourself:** `dotnet test` passes, *Passed: 22* (no test reads the time yet).

   **Commit:** `app/api.Tests/ApiFactory.cs`, message `give the test API a fixed clock`.

10. **T3: `done: true` sets the time from the clock, and it is saved.**

    **Do:** a `[Fact]`, `UpdateStep_DoneTrue_SetsDoneAtToNow`:
    - Arrange: `client`, `created` as in T1; `stepId` is
      `(await GetBatchAsync(client, created.Id)).Steps[0].Id`; `now` is
      `factory.Clock.GetUtcNow().UtcDateTime`.
    - Act: `response` is `client.PatchAsJsonAsync` to the interpolated
      `/api/batches/{created.Id}/steps/{stepId}` with a `new UpdateStepRequest(true)`.
    - Assert: `Assert.Equal(HttpStatusCode.OK, …)`; `step` is
      `ReadFromJsonAsync<BatchStepResponse>()`; `Assert.NotNull(step)`;
      `Assert.Equal(now, step.DoneAt)`; then `Assert.Equal(now, …)` with
      `(await GetBatchAsync(client, created.Id)).Steps[0].DoneAt`.
    - Last line: delete the batch.

    **Why:** step ids come from the database, so the test asks the API for one instead of
    guessing it; the round brackets make the `await` finish before `.Steps` is read. `now` is
    read from the same clock the endpoint uses, so the expected value is exact. The first
    `Assert.Equal` checks the PATCH's answer, which is built from the C# object in memory; the
    second reads the batch again, which shows what Postgres kept. That is AC1's "a reload keeps
    both", at the API. `Assert.Equal` accepts the nullable `DoneAt` directly: `null` is simply
    not equal to `now`.

    **See it fail:**
    - Remove the `.AsTracking()` line from `UpdateStep` for a moment. Measured: *Assert.Equal()
      Failure: Values differ · Expected: 2026-12-05T14:00:00.0000000Z · Actual: null*, from the
      second assert. The first passes: the answer has a time, but nothing was saved. This is the
      trap from lesson step 3d, now caught by a test. Undo it.
    - Put `DateTime.UtcNow` back instead of the clock for a moment. Measured: *Expected:
      2026-12-05T14:00:00.0000000Z · Actual: 2026-12-05T19:11:30.2152910Z*: the endpoint is
      not using the injected clock. Undo it.

    **Check yourself:** `git diff app/api/` is empty; *Passed: 23*.

    **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
    `test that ticking a step saves the time`.

11. **T4: `done: false` clears the time.**

    **Do:** a `[Fact]`, `UpdateStep_DoneFalse_ClearsDoneAt`:
    - Arrange: `client`, `created` and `stepId` as in T3; `url` is the interpolated step URL;
      `await client.PatchAsJsonAsync(url, new UpdateStepRequest(true))`, so the step is ticked.
    - Act: `response` is the same PATCH with `false`.
    - Assert: `HttpStatusCode.OK`; `step` read as in T3; `Assert.NotNull(step)`;
      `Assert.Null(step.DoneAt)`; then `Assert.Null` on
      `(await GetBatchAsync(client, created.Id)).Steps[0].DoneAt`. Last line: delete the batch.

    **Why:** untick only means something for a ticked step, so ticking is part of the arrange.
    The `url` variable is there because the test uses it twice.

    **See it fail:** in `UpdateStep`, make the `if`'s body set `step.DoneAt` to
    `timeProvider.GetUtcNow().UtcDateTime` without the ternary, for a moment (round 1's bug).
    Measured: *Assert.Null() Failure: Value of type 'Nullable&lt;DateTime&gt;' has a value ·
    Expected: null · Actual: 2026-12-05T14:00:00.0000000Z*: the fixed clock's time. Undo it.

    **Check yourself:** `git diff app/api/` is empty; *Passed: 24*.

    **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
    `test that unticking clears the time`.

12. **T5: a step of another batch gives 404.**

    **Do:** a `[Fact]`, `UpdateStep_StepOfAnotherBatch_Returns404Problem`:
    - Arrange: `first` and `second` are two `CreateTestBatchAsync` calls; `stepOfSecond` is the
      first step's id of `second`, read with `GetBatchAsync` as in T3.
    - Act: `response` is a PATCH with `true` to `/api/batches/{first.Id}/steps/{stepOfSecond}`.
    - Assert: `HttpStatusCode.NotFound`, the `problem+json` content type as in T2; then
      `Assert.Null` on the first step's `DoneAt` of `second`, read again with `GetBatchAsync`.
    - Last lines: delete both batches.

    **Why:** the URL names batch `first` but a step that belongs to `second`. A 404 alone is not
    the whole story: the last assert proves the step of `second` was not ticked by mistake.

    **See it fail:** in `UpdateStep`'s query, change the lambda to `b => b.Id == stepId` (drop
    the `BatchId` check) for a moment. Measured: *Assert.Equal() Failure: Values differ ·
    Expected: NotFound · Actual: OK*. Undo it.

    **Check yourself:** `git diff app/api/` is empty; *Passed: 25*.

    **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
    `test that a step of another batch gives 404`.

13. **C1: ticking a step shows a time and moves the count.**

    **Read first (10 minutes).**
    - [Testing Library, `ByRole`](https://testing-library.com/docs/queries/byrole):
      the `name` option. It takes a string (the whole name) or a regular expression (a pattern).
    - [jest-dom, `toBeChecked`](https://github.com/testing-library/jest-dom#tobechecked) and
      [`toHaveTextContent`](https://github.com/testing-library/jest-dom#tohavetextcontent): the
      first example of each.
    - [MSW, reading the request body](https://mswjs.io/docs/http/intercepting-requests/body):
      you used `request.json()` in `batches.test.tsx`; the same works in an `http.patch`.

    **13a. The file and the test data.**

    **Do:** a new file `app/web/src/features/batches/batchPage.test.tsx`. In it, three consts:
    - `mashIn`, typed `BatchStep`: `id: 101`, `position: 0`, `title: 'Mash in'`, `planned` with
      one value `{ key: 'grist_kg', label: 'Grist', value: 3.7, unit: 'kg' }`, `doneAt: null`;
    - `boil`, typed `BatchStep`: `id: 102`, `position: 1`, `title: 'Boil'`, `planned` with one
      value `{ key: 'boil_min', label: 'Boil time', value: 60, unit: 'min' }`, `doneAt: null`;
    - `batch`, typed `BatchDetail`: `id: 7`, `number: 1`, `name: 'Session IPA'`,
      `styleCode: '21A'`, `styleName: 'American IPA'`, `brewDate: '2026-12-05'`,
      `status: 'plan'`, `og: 1.0402`, `fg: 1.008`, `abv: 4.1`, `ibu: 38.3`, `srm: 5.6`,
      `items` with four empty lists, `steps: [mashIn, boil]`.

    Then a `describe('batch page', …)` holding the tests of steps 13–15.

    **Why:** a test file per page keeps `batches.test.tsx` about the list and the form. Two steps
    are the smallest list where a count can be wrong ("1/2", not "1/1"). Typing the consts with
    your own types means a missing field is a type error here, the same check as in your
    `batches.test.tsx`. Import the types as type imports.

    **13b. Handlers that change, and the act.**

    **Do:** an `it('ticks a step: shows its time and moves the count', async () => …)`. First, two
    `let`s: `steps`, set to `[mashIn, boil]`, and `sent` typed `unknown`. Then `server.use` with:
    - `http.get('/api/batches/7', …)` returning `HttpResponse.json` of an object that spreads
      `batch` and then sets `steps` (shorthand: just `steps`);
    - `http.patch('/api/batches/7/steps/101', async ({ request }) => …)`: set `sent` to
      `await request.json()`; `ticked` is `mashIn` spread with `doneAt: '2026-12-05T13:56:00Z'`;
      set `steps` to `[ticked, boil]`; return `HttpResponse.json(ticked)`.

    Then `renderApp('/batches/7')`; `user` is `userEvent.setup()`; then `await user.click` on
    `await screen.findByRole('checkbox', { name: /^Mash in/ })`.

    **Why:** the page refetches the batch after a tick (your `onSuccess`). A fake API that always
    answers the same batch would answer the old, unticked one. So the PATCH handler changes
    `steps`, and the GET handler reads it each time it runs, like a tiny database. Your
    `batches.test.tsx` does the same with `batches` in its create test. `findByRole` waits for
    the page to load the batch. The checkbox's **accessible name** is all the text of its
    `<label>`, run together: *Mash inGrist 3.7 kg* (measured in jsdom). `/^Mash in/` means
    "starts with *Mash in*", so the test does not depend on the planned values.

    **Watch out:** `{ name: 'Mash in' }` as a string. A string has to match the whole name.
    Measured: *Unable to find role="checkbox" and name "Mash in"*.

    **Watch out:** the GET returning `batch` instead of the spread with `steps`. Measured: the
    test fails with *Unable to find role="heading" and name "Brew day · 1/2"*: the tick worked,
    the refetch brought back the old batch.

    **13c. Assert.**

    **Do:** four `expect`s:
    - `await screen.findByRole('heading', { name: 'Brew day · 1/2' })` is in the document;
    - `screen.getByRole('checkbox', { name: /^Mash in/ })` is checked (`toBeChecked`);
    - `screen.getByText(/^\d{2}:\d{2}/)` is in the document;
    - `sent` `toEqual` `{ done: true }`.

    **Why:** `findByRole` first, because the count changes only after the refetch; once it shows,
    the rest is on screen and `getBy` is enough. `/^\d{2}:\d{2}/` is "two digits, a colon, two
    digits" at the start: a time, in any language and time zone. Measured: the test passes with
    your machine's zone and with `TZ=UTC`. The last `expect` is the body the API needs (lesson
    step 6a).

    **13d. See it fail.**

    **Do:** in `api.ts`, remove `useTickStep`'s `onSuccess` line for a moment, run
    `npm test -- --run`, then undo it.

    **Why:** measured: *Unable to find role="heading" and name "Brew day · 1/2"*. The tick was
    saved, but nothing told the page to load the batch again, so the count stayed at 0/2.

    **Check yourself:** `git diff app/web/src/features/batches/api.ts` is empty; *Tests 16
    passed*.

    **Commit:** `app/web/src/features/batches/batchPage.test.tsx`, message
    `test ticking a step on the batch page`.

14. **C2: a failed tick shows the message and the box goes back.**

    **Do:** an `it('shows a message and unticks the box when saving fails', …)`:
    - `server.use` with `http.get('/api/batches/7', …)` returning `HttpResponse.json(batch)`, and
      `http.patch('/api/batches/7/steps/101', …)` returning `new HttpResponse(null, { status:
      502 })`;
    - render, `userEvent.setup()` and the click on *Mash in*, as in C1;
    - `expect(await screen.findByRole('alert'))` `toHaveTextContent('Saving the step failed:
      502')`;
    - the checkbox `.not.toBeChecked()`;
    - the heading `Brew day · 0/2` is in the document.

    **Why:** `new HttpResponse(null, …)` answers with no body, as a proxy does when the API is
    down: the 502 the lesson's AC4 check produced by stopping the API. `role="alert"` is how your
    `StepItem` marks the message (lesson step 9), so the test finds it the way a screen reader
    would. `.not` turns any matcher around.

    **See it fail:** in `StepItem.tsx`, replace the three lines of `checked` with one:
    `tickStep.variables?.done ?? step.doneAt !== null` for a moment. Measured: *Error:
    expect(element).not.toBeChecked() · Received element is checked*. After a failure,
    `variables` still holds `{ done: true }`; only `isPending` says the request is over. Undo it.

    **Check yourself:** `git diff app/web/src/features/batches/StepItem.tsx` is empty; *Tests 17
    passed*.

    **Commit:** `app/web/src/features/batches/batchPage.test.tsx`, message
    `test a failed tick on the batch page`.

15. **C3: an unknown batch shows "Batch not found".**

    **Do:** an `it('shows "Batch not found" for an unknown batch', …)`: `server.use` with
    `http.get('/api/batches/999', …)` returning `HttpResponse.json` of `{ title: 'Not Found',
    status: 404 }` with `{ status: 404 }`; `renderApp('/batches/999')`; then
    `expect(await screen.findByRole('heading', { name: 'Batch not found' }))` is in the document.

    **Why:** the body is shaped like your API's problem answer; `fetchBatch` looks only at the
    status, so the body does not matter, but a realistic one keeps the test honest. No click: the
    page decides this on its own.

    **See it fail:** in `api.ts`, remove `fetchBatch`'s `if` on `404` for a moment. Measured:
    *Unable to find role="heading" and name "Batch not found"*; the printed page says
    *Loading...*. The 404 is now thrown, TanStack Query retries it (about 7 s, lesson step 5c),
    and `findByRole` gives up after its default 1 s. Undo it.

    **Check yourself:** `git diff app/web/src/features/batches/api.ts` is empty; *Tests 18
    passed*.

    **Commit:** `app/web/src/features/batches/batchPage.test.tsx`, message
    `test the not-found page`.

16. **Run everything and ask for a test review** (say "review the tests").

    **Do:** in `app/`, `dotnet build -warnaserror` and `dotnet test`; in `app/web`,
    `npm run lint`, `npm run typecheck`, `npm test -- --run`, `npm run build` and
    `npx prettier --check .`.

    **Why:** the hook ran these at each commit; once more on the finished branch is what the
    test review starts from.

    **Check yourself:** all pass; *Passed: 25*; *Tests 18 passed*; `git status` shows nothing of
    this ticket.

    No commit.

## Before you ask for a test review

- [ ] The three helpers (`CreateTestBatchAsync`, `DeleteBatchAsync`, `DeleteAllBatchesAsync`)
      are used by every test listed in steps 2–4, and no copy of their lines is left; *Passed: 20*
      after step 4.
- [ ] `UpdateStep` takes its time from the injected `TimeProvider`; `Program.cs` registers
      `TimeProvider.System` (checked on the running API, step 7), and `ApiFactory.Clock` is fixed
      at 2026-12-05 14:00:00 UTC.
- [ ] T1–T5 at the end of `BatchEndpointsTests.cs`, reading batches with `GetBatchAsync`, with
      no `DateTime.UtcNow` in any test; *Passed: 25*.
- [ ] C1–C3 in `batchPage.test.tsx`; *Tests 18 passed*.
- [ ] You saw each test fail once, with the break from its step, and `git diff` shows no change
      outside the two test files.
- [ ] Every API test deletes the batches it made.
- [ ] No test compares the exact time text or depends on the order of items in a group.
- [ ] Every step is committed; `git status` shows nothing of this ticket left.
