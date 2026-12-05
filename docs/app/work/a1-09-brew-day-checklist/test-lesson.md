# Test lesson: a1-09 · Brew-day checklist

## What you will test

| # | Behaviour | AC | Level | Why this level |
|---|---|---|---|---|
| T1 | A created batch is read back with its items sorted by kind and its 14 brew-day steps, none done | ticket | API integration: `ApiFactory`, as in `BatchEndpointsTests` | The grouping comes from the `Include`s and the ingredient's `kind` in the database; only a real query shows them |
| T2 | An unknown batch gives a 404 problem | AC3 | API integration | The status code is the contract the page relies on; review round 1 found it was 400 |
| T3 | `done: true` sets the time to now, and a second read still has it | AC1 | API integration | The time is saved in Postgres; without `AsTracking()` the answer looks right and nothing is saved |
| T4 | `done: false` clears the time | AC2 | API integration | Round 1's bug: `false` set a time |
| T5 | A step of another batch gives a 404 problem and stays unticked | AC3 | API integration | The `BatchId` check in the query is the only thing that stops it |
| C1 | Ticking a step shows a time, moves the count and sends `{"done":true}` | AC1 | component: MSW, as in `batches.test.tsx` | The page's own behaviour: click, request, refetch, new screen |
| C2 | A failed tick shows the message and the box goes back | AC4 | component | The part that only the page decides: `isPending`, `variables`, `onSuccess` |
| C3 | An unknown batch shows "Batch not found" | AC3 | component | That a 404 is an answer, not an error: thrown, it would be retried and the page would say "Loading..." |

T1–T5 go at the end of the existing `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`.
C1–C3 go in a new file `app/web/src/features/batches/batchPage.test.tsx`. Tests today: API 20,
web 15. After this lesson: API 25, web 18.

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

2. **T1: a batch is read back with its items by kind and its steps.**

   **Read first (10 minutes).**
   - [`HttpClientJsonExtensions`](https://learn.microsoft.com/dotnet/api/system.net.http.json.httpclientjsonextensions):
     the list of methods. You know `PostAsJsonAsync`; this lesson also uses `GetFromJsonAsync`
     and `PatchAsJsonAsync`, which work the same way.
   - [Collection expressions](https://learn.microsoft.com/dotnet/csharp/language-reference/operators/collection-expressions):
     the first example. `["a", "b"]` makes a list wherever a list is expected, here as
     `Assert.Equal`'s expected value.

   **2a. A helper that creates a test batch.**

   **Do:** at the bottom of the class, a `private async Task<BatchResponse>
   CreateTestBatchAsync(HttpClient client)`. Its body, as the first half of your
   `CreateBatch_FromRecipe_CopiesItems`:
   - a `long recipeId`; in a scope with a context, set it from `context.Recipes`, `Where`
     `r.Process != null`, `Select` the `Id`, `SingleAsync`;
   - `response` is `client.PostAsJsonAsync` to `"/api/batches"` with a `new
     CreateBatchRequest(recipeId, "Test name 1", new DateOnly(2026, 12, 5))`;
   - `Assert.Equal(HttpStatusCode.Created, …)` on its status;
   - `batch` is `ReadFromJsonAsync<BatchResponse>()`, then `Assert.NotNull(batch)`, then
     `return batch;`.

   **Why:** all five new tests start from a fresh batch. Five copies of these ten lines would
   hide what each test is about. A **test helper** keeps the arrange part to one line, and its
   asserts make a failed create stop the test right there, saying so, instead of failing later
   in a confusing place. After `Assert.NotNull`, the compiler knows `batch` is not null, so the
   return needs no `!`.

   **2b. A helper that deletes it.**

   **Do:** below it, `private async Task DeleteBatchAsync(long id)`: in an `await using var
   scope`, get the context and run the same `Where(b => b.Id == id).ExecuteDeleteAsync()` line
   your other tests end with.

   **Why:** each test removes what it made, so the shared container (one database for all API
   tests) stays as the next test expects. Deleting the batch deletes its items and steps too:
   the foreign keys in `db/061_app_batch.sql` cascade.

   **2c. Arrange and act.**

   **Do:** a `[Fact]`, `public async Task
   GetBatch_AfterCreate_ReturnsItsItemsByKindAndItsBrewDaySteps()`:
   - `client` is `factory.CreateClient()`; `created` is `await CreateTestBatchAsync(client)`;
   - `batch` is `client.GetFromJsonAsync<BatchDetailResponse>` with a string interpolation of
     `/api/batches/` and `created.Id`.

   **Why:** `GetFromJsonAsync` sends the GET and reads the JSON into your C# record in one call.
   The test reads the API's own response type, so a renamed property shows up as a compile
   error here, not as a silent `null`.

   **2d. Assert.**

   **Do:** in this order:
   - `Assert.NotNull(batch)`, then `Assert.Equal("Test name 1", batch.Name)`;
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

   **2e. See it fail.**

   **Do:** in `BatchEndpoints.cs`, change `.Include(b => b.Items).ThenInclude(i =>
   i.Ingredient)` to `.Include(b => b.Items)` for a moment, run `dotnet test`, then undo it.

   **Why:** without the ingredient, every item's `Ingredient?.Kind` is `null`, so all six fall
   into Extras. Measured: *Assert.Equal() Failure: Collections differ*, *Expected:
   ["Caramel 30 Malt", "Pale Ale Malt"]*, *Actual: []*. Removing the steps `Include` instead
   gives *Expected: RangeIterator&lt;int&gt; [0, 1, 2, 3, 4, ···]*, *Actual: []*.

   **Check yourself:** after the undo, `git diff app/api/` is empty; *Passed: 21*.

   **Commit:** `git add app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
   `test reading a batch with its items and steps`.

3. **T2: an unknown batch gives 404.**

   **Do:** a `[Fact]`, `GetBatch_UnknownId_Returns404Problem`: `client.GetAsync` of
   `/api/batches/` and `long.MaxValue`; then the two asserts of your
   `CreateBatch_UnknownRecipe_Returns404Problem`: `HttpStatusCode.NotFound`, and
   `"application/problem+json"` as the content type's `MediaType`.

   **Why:** `GetAsync`, not `GetFromJsonAsync`: the second throws on a 404 before you could
   look at the status. `long.MaxValue` is an id no test will ever create. The content type
   proves it is your problem answer, not ASP.NET's empty 404 for a route that does not exist.

   **See it fail:** set the `GetBatch` problem's status back to `Status400BadRequest` (round 1)
   for a moment. Measured: *Assert.Equal() Failure: Values differ · Expected: NotFound · Actual:
   BadRequest*. Undo it.

   **Check yourself:** `git diff app/api/` is empty; *Passed: 22*.

   **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
   `test that an unknown batch gives 404`.

4. **T3: `done: true` sets the time to now, and it is saved.**

   **Read first (5 minutes).**
   - [PostgreSQL date/time types](https://www.postgresql.org/docs/current/datatype-datetime.html):
     the first table, the *Resolution* column. A `timestamptz` keeps microseconds; a .NET
     `DateTime` keeps tenths of a microsecond.

   **4a. Arrange.**

   **Do:** a `[Fact]`, `UpdateStep_DoneTrue_SetsDoneAtToNow`: `client`, `created` as in T1;
   then `stepId` is the `Id` of the first step of a `GetFromJsonAsync<BatchDetailResponse>` of
   the batch (round brackets around the `await`, then `!.Steps[0].Id`).

   **Why:** step ids come from the database, so the test asks the API for one instead of
   guessing it. The `!`: T1 already proves the read works.

   **4b. Act between two clock readings.**

   **Do:** `before` is `DateTime.UtcNow`; `response` is `client.PatchAsJsonAsync` to the
   interpolated `/api/batches/{created.Id}/steps/{stepId}` with a `new
   UpdateStepRequest(true)`; `after` is `DateTime.UtcNow`.

   **Why:** "now" cannot be written into a test as a fixed value. What the test can say is that
   the time lies between the moment before the request and the moment after it. The API runs
   inside the test process (that is what `WebApplicationFactory` does), so both use the same
   clock.

   **4c. Assert the answer.**

   **Do:** `Assert.Equal(HttpStatusCode.OK, …)`; `step` is
   `ReadFromJsonAsync<BatchStepResponse>()`; `Assert.NotNull(step?.DoneAt)`; then
   `Assert.InRange(step.DoneAt.Value, before, after)`.

   **Why:** `Assert.InRange(value, low, high)` passes when `low ≤ value ≤ high`. It is the
   assert for "somewhere in this window".

   **4d. Assert it was saved.**

   **Do:** `batch` is a second `GetFromJsonAsync<BatchDetailResponse>` of the batch;
   `Assert.NotNull(batch)`; `saved` is `batch.Steps[0].DoneAt`; `Assert.NotNull(saved)`; then
   `Assert.Equal(step.DoneAt.Value, saved.Value, TimeSpan.FromMilliseconds(1))`. Last line:
   delete the batch.

   **Why:** the PATCH's answer is built from the C# object in memory; only a second read shows
   what Postgres kept. That is AC1's "a reload keeps both", at the API. The third argument of
   this `Assert.Equal` overload is a **precision**: two times closer than that count as equal.

   **Watch out:** the same `Assert.Equal` without the precision. Measured: *Assert.Equal()
   Failure: Values differ · Expected: 2026-12-05T17:35:07.7385007Z · Actual:
   2026-12-05T17:35:07.7385000Z*. Postgres dropped the last digit (the resolution from the
   reading list). The two values are the same moment as far as the app cares.

   **Watch out:** `saved!.Value` instead of `Assert.NotNull(saved)` first. When nothing was
   saved, the test then ends with *System.InvalidOperationException : Nullable object must have
   a value.*, which does not say what went wrong.

   **4e. See it fail.**

   **Do:** remove the `.AsTracking()` line from `UpdateStep` for a moment, run the test, undo.

   **Why:** measured: *Assert.NotNull() Failure: Value of type 'Nullable&lt;DateTime&gt;' does
   not have a value*, from 4d. 4c still passes: the answer has a time, but nothing was saved.
   This is the trap from lesson step 3d, now caught by a test.

   **Check yourself:** `git diff app/api/` is empty; *Passed: 23*.

   **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
   `test that ticking a step saves the time`.

5. **T4: `done: false` clears the time.**

   **Do:** a `[Fact]`, `UpdateStep_DoneFalse_ClearsDoneAt`:
   - Arrange: `client`, `created` and `stepId` as in T3; `url` is the interpolated step URL;
     `await client.PatchAsJsonAsync(url, new UpdateStepRequest(true))`, so the step is ticked.
   - Act: `response` is the same PATCH with `false`.
   - Assert: `HttpStatusCode.OK`; `step` read as in T3; `Assert.NotNull(step)`;
     `Assert.Null(step.DoneAt)`; then a second read of the batch and `Assert.Null` on its first
     step's `DoneAt` (with `!` after `batch`). Last line: delete the batch.

   **Why:** untick only means something for a ticked step, so ticking is part of the arrange.
   The `url` variable is there because the test uses it twice.

   **See it fail:** in `UpdateStep`, make the `if`'s body `step.DoneAt = DateTime.UtcNow;`
   for a moment (round 1's bug). Measured: *Assert.Null() Failure: Value of type
   'Nullable&lt;DateTime&gt;' has a value · Expected: null · Actual:
   2026-12-05T17:34:36.7348428Z*. Undo it.

   **Check yourself:** `git diff app/api/` is empty; *Passed: 24*.

   **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
   `test that unticking clears the time`.

6. **T5: a step of another batch gives 404.**

   **Do:** a `[Fact]`, `UpdateStep_StepOfAnotherBatch_Returns404Problem`:
   - Arrange: `first` and `second` are two `CreateTestBatchAsync` calls; `stepOfSecond` is the
     first step's id of `second`, read as in T3.
   - Act: `response` is a PATCH with `true` to `/api/batches/{first.Id}/steps/{stepOfSecond}`.
   - Assert: `HttpStatusCode.NotFound`, the `problem+json` content type as in T2; then read
     `second` again and `Assert.Null` on its first step's `DoneAt`.
   - Last lines: delete both batches.

   **Why:** the URL names batch `first` but a step that belongs to `second`. A 404 alone is not
   the whole story: the last assert proves the step of `second` was not ticked by mistake.

   **See it fail:** in `UpdateStep`'s query, change the lambda to `b => b.Id == stepId` (drop
   the `BatchId` check) for a moment. Measured: *Assert.Equal() Failure: Values differ ·
   Expected: NotFound · Actual: OK*. Undo it.

   **Check yourself:** `git diff app/api/` is empty; *Passed: 25*.

   **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
   `test that a step of another batch gives 404`.

7. **C1: ticking a step shows a time and moves the count.**

   **Read first (10 minutes).**
   - [Testing Library, `ByRole`](https://testing-library.com/docs/queries/byrole):
     the `name` option. It takes a string (the whole name) or a regular expression (a pattern).
   - [jest-dom, `toBeChecked`](https://github.com/testing-library/jest-dom#tobechecked) and
     [`toHaveTextContent`](https://github.com/testing-library/jest-dom#tohavetextcontent): the
     first example of each.
   - [MSW, reading the request body](https://mswjs.io/docs/http/intercepting-requests/body):
     you used `request.json()` in `batches.test.tsx`; the same works in an `http.patch`.

   **7a. The file and the test data.**

   **Do:** a new file `app/web/src/features/batches/batchPage.test.tsx`. In it, three consts:
   - `mashIn`, typed `BatchStep`: `id: 101`, `position: 0`, `title: 'Mash in'`, `planned` with
     one value `{ key: 'grist_kg', label: 'Grist', value: 3.7, unit: 'kg' }`, `doneAt: null`;
   - `boil`, typed `BatchStep`: `id: 102`, `position: 1`, `title: 'Boil'`, `planned` with one
     value `{ key: 'boil_min', label: 'Boil time', value: 60, unit: 'min' }`, `doneAt: null`;
   - `batch`, typed `BatchDetail`: `id: 7`, `number: 1`, `name: 'Session IPA'`,
     `styleCode: '21A'`, `styleName: 'American IPA'`, `brewDate: '2026-12-05'`,
     `status: 'plan'`, `og: 1.0402`, `fg: 1.008`, `abv: 4.1`, `ibu: 38.3`, `srm: 5.6`,
     `items` with four empty lists, `steps: [mashIn, boil]`.

   Then a `describe('batch page', …)` holding the tests of steps 7–9.

   **Why:** a test file per page keeps `batches.test.tsx` about the list and the form. Two steps
   are the smallest list where a count can be wrong ("1/2", not "1/1"). Typing the consts with
   your own types means a missing field is a type error here, the same check as in your
   `batches.test.tsx`. Import the types as type imports.

   **7b. Handlers that change.**

   **Do:** an `it('ticks a step: shows its time and moves the count', async () => …)`. First, two
   `let`s: `steps`, set to `[mashIn, boil]`, and `sent` typed `unknown`. Then `server.use` with:
   - `http.get('/api/batches/7', …)` returning `HttpResponse.json` of an object that spreads
     `batch` and then sets `steps` (shorthand: just `steps`);
   - `http.patch('/api/batches/7/steps/101', async ({ request }) => …)`: set `sent` to
     `await request.json()`; `ticked` is `mashIn` spread with `doneAt: '2026-12-05T13:56:00Z'`;
     set `steps` to `[ticked, boil]`; return `HttpResponse.json(ticked)`.

   **Why:** the page refetches the batch after a tick (your `onSuccess`). A fake API that always
   answers the same batch would answer the old, unticked one. So the PATCH handler changes
   `steps`, and the GET handler reads it each time it runs, like a tiny database. Your
   `batches.test.tsx` does the same with `batches` in its create test.

   **Watch out:** the GET returning `batch` instead of the spread with `steps`. Measured: the
   test fails with *Unable to find role="heading" and name "Brew day · 1/2"*: the tick worked,
   the refetch brought back the old batch.

   **7c. Act.**

   **Do:** `renderApp('/batches/7')`; `user` is `userEvent.setup()`; then `await user.click` on
   `await screen.findByRole('checkbox', { name: /^Mash in/ })`.

   **Why:** `findByRole` waits for the page to load the batch. The checkbox's **accessible
   name** is all the text of its `<label>`, run together: *Mash inGrist 3.7 kg* (measured in
   jsdom). The regular expression `/^Mash in/` means "starts with *Mash in*", so the test does
   not depend on the planned values.

   **Watch out:** `{ name: 'Mash in' }` as a string. A string has to match the whole name.
   Measured: *Unable to find role="checkbox" and name "Mash in"*.

   **7d. Assert.**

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

   **7e. See it fail.**

   **Do:** in `api.ts`, remove `useTickStep`'s `onSuccess` line for a moment, run
   `npm test -- --run`, then undo it.

   **Why:** measured: *Unable to find role="heading" and name "Brew day · 1/2"*. The tick was
   saved, but nothing told the page to load the batch again, so the count stayed at 0/2.

   **Check yourself:** `git diff app/web/src/features/batches/api.ts` is empty; *Tests 16
   passed*.

   **Commit:** `app/web/src/features/batches/batchPage.test.tsx`, message
   `test ticking a step on the batch page`.

8. **C2: a failed tick shows the message and the box goes back.**

   **Do:** an `it('shows a message and unticks the box when saving fails', …)`:
   - `server.use` with `http.get('/api/batches/7', …)` returning `HttpResponse.json(batch)`, and
     `http.patch('/api/batches/7/steps/101', …)` returning `new HttpResponse(null, { status:
     502 })`;
   - render, `userEvent.setup()`, click the *Mash in* checkbox, as in C1;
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

9. **C3: an unknown batch shows "Batch not found".**

   **Do:** an `it('shows "Batch not found" for an unknown batch', …)`: `server.use` with
   `http.get('/api/batches/999', …)` returning `HttpResponse.json` of `{ title: 'Not Found',
   status: 404 }` with `{ status: 404 }`; `renderApp('/batches/999')`; then
   `expect(await screen.findByRole('heading', { name: 'Batch not found' }))` is in the document.

   **Why:** the body is shaped like your API's problem answer; `fetchBatch` looks only at the
   status, so the body does not matter, but a realistic one keeps the test honest. No click:
   the page decides this on its own.

   **See it fail:** in `api.ts`, remove `fetchBatch`'s `if` on `404` for a moment. Measured:
   *Unable to find role="heading" and name "Batch not found"*; the printed page says
   *Loading...*. The 404 is now thrown, TanStack Query retries it (about 7 s, lesson step 5c),
   and `findByRole` gives up after its default 1 s. Undo it.

   **Check yourself:** `git diff app/web/src/features/batches/api.ts` is empty; *Tests 18
   passed*.

   **Commit:** `app/web/src/features/batches/batchPage.test.tsx`, message
   `test the not-found page`.

10. **Run everything and ask for a test review** (say "review the tests").

    **Do:** in `app/`, `dotnet build -warnaserror` and `dotnet test`; in `app/web`,
    `npm run lint`, `npm run typecheck`, `npm test -- --run`, `npm run build` and
    `npx prettier --check .`.

    **Why:** the hook ran these at each commit; once more on the finished branch is what the
    test review starts from.

    **Check yourself:** all pass; *Passed: 25*; *Tests 18 passed*; `git status` shows nothing of
    this ticket.

    No commit.

## Before you ask for a test review

- [ ] T1–T5 at the end of `BatchEndpointsTests.cs`, with the two helpers; *Passed: 25*.
- [ ] C1–C3 in `batchPage.test.tsx`; *Tests 18 passed*.
- [ ] You saw each test fail once, with the break from its step, and `git diff` shows no change
      outside the two test files.
- [ ] Every API test deletes the batches it made.
- [ ] No test compares the exact time text or depends on the order of items in a group.
- [ ] Every step is committed; `git status` shows nothing of this ticket left.
