# Test lesson: a1-10 · Actual values and notes

## What you will test

| # | Behaviour | AC | Level | Why this level |
|---|---|---|---|---|
| T1 | A PATCH with `actual` and `note` saves both, and a second read still has them | AC1, AC2 | API integration: `ApiFactory`, as in `BatchEndpointsTests` | Saving needs `set` on `Actual` and `Note` plus EF Core's tracking; only a real database shows what was kept |
| T2 | An unknown key gives a 400 for that key, and nothing is saved | AC3 | API integration | The field name in `errors` is the contract; the planned keys come from the database row |
| T3 | `"67"` as a string gives a 400 "Must be a number.", and nothing is saved | AC3 | API integration | Proves the `ValueKind` check: without it, a string throws and the API answers 500 |
| T4 | An actual on the Measure OG step comes back as the batch's `measuredOG` | AC5 | API integration | `MeasuredOG` finds the step by its `Source` in the database and reads its saved `actual` |
| C1 | Changing an actual and pressing Enter saves it, closes the form and shows "differs from plan" | AC1, AC4 | component: MSW, as in `batchPage.test.tsx` | Enter, the form, the request body and the refetch together are the page's own behaviour |
| C2 | A note is sent with Save and shown under the step | AC2 | component | The note's path through the form, `saveStep` and `StepItem` |
| C3 | Escape closes the form without saving, and reopening shows the old value | AC4 | component | "Restores the old values" is React throwing the form away; only rendering shows it |
| C4 | Only the step whose actual differs from its plan is marked | AC1 | component | A saved step whose values equal the plan must not be marked; the editor always sends every value, so this case is common |

Before the new tests, one helper is extracted from
`app/api.Tests/Features/Batches/BatchEndpointsTests.cs` (step 2): the step's PATCH URL is
written there three times today, and the four new API tests need it again. T1–T4 go after
`UpdateStep_StepOfAnotherBatch_Returns404Problem`, before the helpers. C1–C4 go at the end of
the `describe` in `app/web/src/features/batches/batchPage.test.tsx`.
Tests today: API 25, web 18. After this lesson: API 29, web 22.

What not to test, and why:

- **The Measured OG cell in the header.** It shows a field the way the other five numbers do
  (`KeyNumber`), and those are display only. AC5's logic is finding the OG step and its value,
  which is in the API, so T4 tests it there. The cell was checked in the browser in review round 1.
- **A blank note saved as `null`, and trimming.** No AC asks for them; review round 1 checked
  them with curl. Add a test if a later ticket depends on them.
- **The "Enter a number" message.** C1 already fails when `valueAsNumber` or `step="any"` is
  missing (measured, step 7d). A test of the message itself would test React Hook Form and Zod.
- **A failed save in the editor.** It shows `readJson`'s message the same way a failed tick
  does, and your a1-09 test *shows a message and unticks the box when saving fails* covers that
  path.
- **Phone width and the 44 px tap target.** jsdom has no layout, so it cannot measure sizes;
  round 1 measured them in the browser.

## Steps

Every step ends with the tests green and a commit. To "see it fail", you break the app's code
for one run and then put it back exactly. Check that `git diff app/api/` (or `app/web/src/`,
apart from the test file) is empty before you commit.

1. **Check where you are.**

   **Do:** `git branch --show-current`, `git status`, then `dotnet test` in `app/` and
   `npm test -- --run` in `app/web`.

   **Why:** a clean, green start, so a red test later is yours to read and not left over.

   **Check yourself:** branch `a1-10-brew-day-actuals`; nothing of this ticket uncommitted (your
   `app/web/.husky/pre-commit` change is outside it); *Passed: 25*; web *Tests 18 passed*.

   No commit.

2. **Extract `PatchStep`, and switch three tests to it.**

   **Read first (5 minutes).**
   - [Generic methods](https://learn.microsoft.com/dotnet/csharp/programming-guide/generics/generic-methods):
     the first two examples. A method with a type parameter `<T>` works for any type, and the
     compiler infers `T` from the argument, so callers never write it.

   **2a. The helper.**

   **Do:** at the bottom of `BatchEndpointsTests`, before `GetBatch`, a
   `private static Task<HttpResponseMessage> PatchStep<T>(HttpClient client, long batchId, long stepId, T request)`.
   Its body is one expression after `=>`: `client.PatchAsJsonAsync` with the interpolated
   `/api/batches/{batchId}/steps/{stepId}` and `request`.

   **Why:** the step URL is written three times in your tests today, and each new API test
   adds one more. With a name, a typo in the URL (a1-09's round 1 had `/api/batchs/`) can only
   happen in one place. Generic, not `UpdateStepRequest`: the existing tests send an
   `UpdateStepRequest`, the new ones an **anonymous object** (step 3), and `<T>` takes both.
   `static`, like `GetBatch`: it needs only the client it is given. It returns the `Task`
   without `async` and `await`: there is nothing to do after the request, so the caller awaits
   it.

   **2b. Switch the existing tests.** In `BatchEndpointsTests.cs` (line numbers as committed):

   | Test | Lines | What changes |
   |---|---|---|
   | `UpdateStep_DoneTrue_SetsDoneAtToNow` | 269–270 | `response` is `await PatchStep(client, created.Id, stepId, new UpdateStepRequest(true))`, on one line |
   | `UpdateStep_DoneFalse_ClearsDoneAt` | 289–293 | The `url` variable goes; both PATCHes call `PatchStep` with `created.Id` and `stepId` |
   | `UpdateStep_StepOfAnotherBatch_Returns404Problem` | 314–315 | `PatchStep(client, firstBatch.Id, stepOfSecond, …)` |

   **Check yourself:** `dotnet test`: *Passed: 25*, the same tests, still green; `PatchAsJsonAsync`
   appears only inside `PatchStep`.

   **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
   `extract a helper that patches a step`.

3. **T1: actual values and a note are saved.**

   **Read first (10 minutes).**
   - [Anonymous types](https://learn.microsoft.com/dotnet/csharp/programming-guide/classes-and-structs/anonymous-types):
     the first example and "Nested anonymous types". `new { name = value, … }` makes an object
     without declaring a type for it.
   - [Dictionary initialization](https://learn.microsoft.com/dotnet/csharp/fundamentals/types/generics#dictionary-initialization):
     `["key"] = value` lines inside `new() { … }` or `new Dictionary<…> { … }`.

   **3a. Arrange.**

   **Do:** a `[Fact]`, `public async Task UpdateStep_ActualAndNote_AreSaved()`: `client` is
   `factory.CreateClient()`; `created` is `await CreateTestBatch(client)`; `rest` is the step of
   `(await GetBatch(client, created.Id)).Steps` whose `Title` is `"saccharification rest"`, found
   with `Single` and a lambda.

   **Why:** the rest step is the one AC1 talks about (planned 66.5 °C and 60 min, from the seed's
   recipe 1155). Finding it by title, not by `Steps[4]`, says which step the test uses; `Single`
   also fails loudly if there were two.

   **3b. Act.**

   **Do:** `response` is `await PatchStep(client, created.Id, rest.Id, …)` with an anonymous
   object: `actual` set to a nested anonymous object with `temp_c = 67` and `minutes = 60`, and
   `note = "Overshot strike temp"`.

   **Why:** an anonymous object, not `UpdateStepRequest`. The request's `Actual` is a dictionary
   of `JsonElement`, which is awkward to build in C#; the anonymous object is serialized to exactly
   the JSON the browser sends, `{"actual":{"temp_c":67,"minutes":60},"note":"…"}`. The names are
   the API's keys, so they are written as the keys are (`temp_c`), not in PascalCase. The web
   defaults' camel-case naming leaves names that start lower case as they are (measured: the test
   passes). Both planned values are sent, as your `StepEditor` does.

   **3c. Assert.**

   **Do:**
   - `Assert.Equal(HttpStatusCode.OK, response.StatusCode)`;
   - `saved` is the step with `Id == rest.Id`, from a new `GetBatch`;
   - `Assert.Equal` with a `new Dictionary<string, decimal>` holding `["temp_c"] = 67m` and
     `["minutes"] = 60m`, and `saved.Actual`;
   - `Assert.Equal("Overshot strike temp", saved.Note)`.

   Last line: `await DeleteBatch(created.Id);`.

   **Why:** reading the batch again shows what Postgres kept, which is AC1's and AC2's "a reload
   keeps both", at the API. xUnit compares two dictionaries by their keys and values, in any
   order. `67m` is a `decimal`, the type `Actual` holds.

   **3d. See it fail.**

   **Do:** two breaks, one at a time, each undone before the next:
   - delete line 350 of `BatchEndpoints.cs` (`step.Note = …`). Measured: *Assert.Equal() Failure:
     Strings differ · Expected: "Overshot strike temp" · Actual: null*;
   - delete line 345 (`step.Actual = …`). Measured: *Assert.Equal() Failure: Dictionaries differ ·
     Expected: [["temp_c"] = 67, ["minutes"] = 60] · Actual: []*.

   **Check yourself:** `git diff app/api/` is empty; *Passed: 26*.

   **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
   `test saving actual values and a note`.

4. **T2: an unknown key gives a 400 for that key.**

   Proves AC3 for a key the step does not plan, and that a refused request saves nothing.

   **Arrange.** A fresh test batch and its saccharification rest step, as in T1.

   <details>
   <summary>Details</summary>

   **Do:** a `[Fact]`, `UpdateStep_UnknownActualKey_Returns400ForThatKey`, starting with T1's
   three arrange lines.

   **Why:** the same step as T1, so the only difference is the key.

   </details>

   **Act.** PATCH the step with an `actual` that has one key, `bogus`, set to 1, and read the
   answer as a validation problem.

   <details>
   <summary>Details</summary>

   **Do:** `response` is `PatchStep` with `new { actual = new { bogus = 1 } }`; `problem` is
   `response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>()`, as in your
   `CreateBatch_WithoutNameAndBrewDate_Returns400PerField`.

   **Why:** 1 is a number, so only the key is wrong. No `note`: the request is about one thing.

   </details>

   **Assert.** The status is 400, the problem's error keys are exactly `Actual.bogus`, and the
   step's actual values, read again, are still empty.

   <details>
   <summary>Details</summary>

   **Do:** `Assert.Equal(HttpStatusCode.BadRequest, …)`; `Assert.NotNull(problem)`;
   `Assert.Equal(["Actual.bogus"], problem.Errors.Keys)`; `Assert.Empty` on the step's `Actual`
   from a new `GetBatch` (found by `rest.Id`, as in T1). Last line: delete the batch.

   **Why:** comparing all the keys, not `Contains`, also proves no other field was blamed. The
   last assert is the other half of a 400: the endpoint returns before `SaveChangesAsync`, so a
   new batch's `{}` is still there.

   </details>

   **See it fail:** on line 365 of `BatchEndpoints.cs`, change the condition
   `planned.All(p => p.Key != key)` to `planned.Count == 0` for a moment. Measured:
   *Assert.Equal() Failure: Values differ · Expected: BadRequest · Actual: OK*. Undo it.

   **Check yourself:** `git diff app/api/` is empty; *Passed: 27*.

   **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
   `test that an unknown actual key gives 400`.

5. **T3: a number sent as a string gives "Must be a number."**

   Proves AC3 for a value that is not a JSON number, the case the web defaults would quietly
   accept.

   **Arrange.** As in T2.

   **Act.** PATCH the step with `temp_c` set to the string `"67"`, and read the validation problem.

   <details>
   <summary>Details</summary>

   **Do:** a `[Fact]`, `UpdateStep_ActualAsString_Returns400MustBeANumber`; T2's arrange; then
   `PatchStep` with `new { actual = new { temp_c = "67" } }` and `problem` read as in T2.

   **Why:** `"67"`, not `"abc"`: lesson step 3b's point was that the web defaults read `"67"` as
   67 when the type is `decimal`. This is the value that proves your `JsonElement` and `ValueKind`
   check is doing its job.

   </details>

   **Assert.** The status is 400, the message for `Actual.temp_c` is exactly "Must be a number.",
   and the step's actual values are still empty.

   <details>
   <summary>Details</summary>

   **Do:** `Assert.Equal(HttpStatusCode.BadRequest, …)`; `Assert.NotNull(problem)`;
   `Assert.Equal(["Must be a number."], problem.Errors["Actual.temp_c"])`; then T2's
   `Assert.Empty` and the delete.

   **Why:** the message is what a client would show beside the field, so the test pins its
   exact text, full stop included (your round 2 fix).

   </details>

   **See it fail:** on line 369, delete `value.ValueKind != JsonValueKind.Number || ` for a
   moment. Measured: *Assert.Equal() Failure: Values differ · Expected: BadRequest · Actual:
   InternalServerError*. `TryGetDecimal` throws on a string element instead of answering
   `false`, which is why the `ValueKind` check comes first. Undo it.

   **Check yourself:** `git diff app/api/` is empty; *Passed: 28*.

   **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
   `test that a string actual gives 400`.

6. **T4: the Measure OG step's actual is the batch's measured OG.**

   Proves AC5 at the API: a new batch has no measured OG, and after the OG step gets an actual,
   the batch reports it.

   **Arrange.** A fresh test batch, read once; its Measure OG step; and a check that its measured
   OG is empty.

   <details>
   <summary>Details</summary>

   **Do:** a `[Fact]`, `GetBatch_OgStepHasActual_ReturnsItAsMeasuredOG`: `client`, `created`;
   `batch` is `await GetBatch(client, created.Id)`; `measureOG` is the step of `batch.Steps`
   with `Title == "Measure OG"`, found with `Single`; `Assert.Null(batch.MeasuredOG)`.

   **Why:** the name starts with `GetBatch_`, because the behaviour is in what `GetBatch`
   answers; the PATCH is only how the test gets there. The `Assert.Null` before the act shows the
   value comes from the PATCH, not from the recipe's planned OG.

   </details>

   **Act.** PATCH the Measure OG step with `og` set to 1.044.

   <details>
   <summary>Details</summary>

   **Do:** `await PatchStep(client, created.Id, measureOG.Id, new { actual = new { og = 1.044 } })`.

   </details>

   **Assert.** A new read of the batch has `measuredOG` 1.044.

   <details>
   <summary>Details</summary>

   **Do:** `Assert.Equal(1.044m, (await GetBatch(client, created.Id)).MeasuredOG)`; then delete
   the batch.

   **Why:** `1.044m` is a `decimal`; `MeasuredOG` is a `decimal?`, and `Assert.Equal` compares
   them directly.

   </details>

   **See it fail:** on line 293, change `TryGetValue("og", …)` to `TryGetValue("OG", …)` for a
   moment. Measured: *Assert.Equal() Failure: Values differ · Expected: 1.044 · Actual: null*.
   Dictionary keys are case-sensitive, and the planned key is `og`. Undo it.

   **Check yourself:** `git diff app/api/` is empty; *Passed: 29*.

   **Commit:** `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`, message
   `test the measured OG of a batch`.

7. **C1: Enter saves a changed actual and marks the step.**

   **Read first (10 minutes).**
   - [user-event, utility APIs](https://testing-library.com/docs/user-event/utility): `clear()`
     and `type()`. `type` clicks the field first, then types; inside the text, `{Enter}` presses
     the Enter key.
   - [Testing Library, types of queries](https://testing-library.com/docs/queries/about#types-of-queries):
     the table. `getBy` throws when nothing matches, `queryBy` returns `null`, and `findBy` waits.
   - [ARIA spinbutton role](https://developer.mozilla.org/docs/Web/Accessibility/ARIA/Reference/Roles/spinbutton_role):
     the first paragraph. An `<input type="number">` has the role `spinbutton`, not `textbox`.

   **7a. Handlers that change, and the act.**

   **Do:** after the *Batch not found* test, an `it('saves a changed actual with Enter and marks
   the step', async () => …)`. As in your *ticks a step* test: two `let`s, `steps` set to
   `[mashIn, boil]` and `sent` typed `unknown`; then `server.use` with
   - `http.get('/api/batches/7', …)` returning `HttpResponse.json` of `batch` spread with
     `steps`;
   - `http.patch('/api/batches/7/steps/101', async ({ request }) => …)`: set `sent` to
     `await request.json()`; `saved` is `mashIn` spread with `actual: { grist_kg: 3.9 }`; set
     `steps` to `[saved, boil]`; return `HttpResponse.json(saved)`.

   Then `renderApp('/batches/7')`; `user` is `userEvent.setup()`; `await user.click` on
   `await screen.findByRole('button', { name: /^Mash in/ })`; `grist` is
   `screen.getByRole('spinbutton', { name: /^Grist/ })`; `await user.clear(grist)`; then
   `await user.type(grist, '3.9{Enter}')`.

   **Why:** the same "tiny database" as your tick test: the PATCH changes `steps`, the refetch
   reads it. The row is a `button` since lesson step 11, and its name starts with the title.
   The field's name is its label, *Grist (kg) · planned 3.7*, so `/^Grist/` finds it without
   depending on the planned text. `getBy`, not `findBy`, for the field: the click opens the form
   in the same render. `clear` first, because the field starts with 3.7. `{Enter}` inside the
   field submits the form, as on a phone keyboard.

   **Watch out:** `{ name: 'Mash in' }` as a string for the row. The button's name is all of its
   text. Measured: *Unable to find role="button" and name "Mash in"*.

   **Watch out:** leaving out `user.clear`. The typed text goes after the 3.7 already there.
   Measured: *expected { actual: { grist_kg: 3.739 }, …(1) } to deeply equal { actual: {
   grist_kg: 3.9 }, note: '' }*.

   **7b. Assert.**

   **Do:** three `expect`s:
   - `await screen.findByText('differs from plan')` is in the document;
   - `screen.queryByRole('spinbutton')` is `.not.toBeInTheDocument()`;
   - `sent` `toEqual` `{ actual: { grist_kg: 3.9 }, note: '' }`.

   **Why:** `findByText` first: the mark shows only after the save and the refetch. `queryBy`
   for something that must be gone, because `getBy` would throw before `expect` could say
   "not". No spinbutton means the form closed (your `onSuccess: onClose`). The body proves the
   field's text became the number 3.9 under its planned key, and that the empty note is sent as
   `''`.

   **7c. See it fail.**

   **Do:** two breaks in `StepEditor.tsx`, one at a time, each undone before the next:
   - delete line 73, `step={'any'}`;
   - delete `, { valueAsNumber: true }` from line 77.

   **Why:** these are the two traps from lesson step 10. Measured, for each: *Unable to find an
   element with the text: differs from plan*. Without `step="any"`, the browser refuses 3.9
   (the default step is 1) and the form is never submitted. Without `valueAsNumber`, the value
   is the string `"3.9"`, Zod says "Enter a number" and no request is sent.

   **Check yourself:** `git diff app/web/src/features/batches/StepEditor.tsx` is empty; *Tests 19
   passed*.

   **Commit:** `app/web/src/features/batches/batchPage.test.tsx`, message
   `test saving a changed actual with Enter`.

8. **C2: a note is saved and shown.**

   **Do:** an `it('saves a note and shows it', …)`:
   - the two `let`s and handlers of C1, except that `saved` is `mashIn` spread with
     `actual: { grist_kg: 3.7 }` and `note: 'Mash pH 5.3'`;
   - render, `userEvent.setup()`, and the click on the *Mash in* row, as in C1;
   - `await user.type` into `screen.getByRole('textbox', { name: 'Note' })` the text
     `'Mash pH 5.3'`;
   - `await user.click` on `screen.getByRole('button', { name: 'Save' })`;
   - `expect(await screen.findByText('Mash pH 5.3'))` is in the document;
   - `sent` `toEqual` `{ actual: { grist_kg: 3.7 }, note: 'Mash pH 5.3' }`.

   **Why:** the note field is a plain `Input`, so its role is `textbox`, and its label is exactly
   *Note*, so a string works here. This test clicks Save, C1 pressed Enter: between them, both
   ways to save are covered. The saved `actual` is 3.7, the planned value, because the editor
   sends every field even when only the note changed; C4 checks that this does not mark the step.
   `findByText` only finds text on the page, not the value inside an input, so it passes only
   once the form is closed and `StepItem` shows the saved note.

   **See it fail:** in `api.ts` line 191, change the body to `JSON.stringify({ actual:
   request.actual })` for a moment. Measured: *expected { actual: { grist_kg: 3.7 } } to deeply
   equal { actual: { grist_kg: 3.7 }, …(1) }*. Undo it.

   **Check yourself:** `git diff app/web/src/features/batches/api.ts` is empty; *Tests 20 passed*.

   **Commit:** `app/web/src/features/batches/batchPage.test.tsx`, message
   `test saving a note`.

9. **C3: Escape cancels and keeps the old value.**

   **Read first (5 minutes).**
   - [user-event, `keyboard()`](https://testing-library.com/docs/user-event/keyboard): the first
     example. It presses keys on whatever has focus; `{Escape}` is the Escape key.
   - [jest-dom, `toHaveValue`](https://github.com/testing-library/jest-dom#tohavevalue): the
     section and its examples. A number input's value is a number, not a string.

   **9a. A handler that records a save.**

   **Do:** an `it('cancels with Escape and keeps the old value', …)`. A `let sent = false`;
   `server.use` with `http.get('/api/batches/7', …)` returning `HttpResponse.json(batch)`, and
   `http.patch('/api/batches/7/steps/101', …)` that sets `sent` to `true` and returns
   `HttpResponse.json(mashIn)`.

   **Why:** the test has to prove that nothing was saved, and "no request" leaves nothing to
   look at. A handler that only flips a flag turns it into a value the test can check at the
   end. The GET does not change, because nothing should.

   **9b. Act.**

   **Do:** render and `userEvent.setup()` as before; `mashInRow` is
   `await screen.findByRole('button', { name: /^Mash in/ })`; click it; `grist` as in C1; clear
   it and type `'4.5'` (no `{Enter}`); then `await user.keyboard('{Escape}')`.

   **Why:** the row is kept in a variable because the test clicks it twice. Focus is in the
   field after typing, so Escape's `keydown` starts there and bubbles up to the form's
   `onKeyDown`.

   **9c. Assert, reopen, assert.**

   **Do:**
   - `screen.queryByRole('spinbutton')` is not in the document;
   - `await user.click(mashInRow)`;
   - `screen.getByRole('spinbutton', { name: /^Grist/ })` `toHaveValue(3.7)`;
   - `expect(sent).toBe(false)`.

   **Why:** the first `expect` is "Escape closes". Reopening and reading 3.7 is "restores the old
   values": closing unmounted `StepEditor`, React threw away its state, and the new one started
   from the step again. `toBe(false)` proves Escape did not save on the way out.

   **Watch out:** `toHaveValue('3.7')` with quotes. Measured: *Expected the element to have
   value: 3.7 (string) · Received: 3.7 (number)*.

   **9d. See it fail.**

   **Do:** in `StepEditor.tsx`, delete line 61, `onKeyDown={onKeyDown}`, for a moment, run the
   tests, then undo it.

   **Why:** measured: *expect(element).not.toBeInTheDocument() · expected document not to contain
   element, found &lt;input …*. Escape does nothing and the form stays open.

   **Check yourself:** `git diff app/web/src/features/batches/StepEditor.tsx` is empty; *Tests 21
   passed*.

   **Commit:** `app/web/src/features/batches/batchPage.test.tsx`, message
   `test cancelling the step editor with Escape`.

10. **C4: only the step that differs from its plan is marked.**

    **Read first (5 minutes).**
    - [Testing Library, `*AllBy*` queries](https://testing-library.com/docs/queries/about#types-of-queries):
      the "Multiple Elements" columns. `findAllBy` waits and returns a list.

    **Do:** an `it('marks only the step whose actual differs from its plan', …)`:
    - `server.use` with one handler, `http.get('/api/batches/7', …)`, returning
      `HttpResponse.json` of `batch` spread with `steps` set to a list of two: `mashIn` spread
      with `actual: { grist_kg: 3.7 }`, and `boil` spread with `actual: { boil_min: 75 }`;
    - `renderApp('/batches/7')`;
    - `expect(await screen.findAllByText('differs from plan'))` `toHaveLength(1)`;
    - `expect(screen.getByRole('button', { name: /^Boil/ }))` `toHaveTextContent('differs from
      plan')`.

    **Why:** two steps with an actual each: Mash in's equals its plan (3.7), Boil's does not (75
    against 60). The data is built in the test, so no click or PATCH is needed: it tests how
    `StepItem` reads a saved step. `findAllBy`, not `findBy`: if both steps were marked,
    `findByText` would stop with *Found multiple elements with the text: differs from plan*
    (measured) before the length could be checked,
    and a count of 1 is what this test is about. The last `expect` says which step has the mark.

    **See it fail:** in `StepItem.tsx` line 29, change the lambda's body to
    `step.actual[p.key] !== undefined` (drop the comparison with `p.value`) for a moment.
    Measured: *expected [ &lt;span …(3)&gt;&lt;/span&gt;, …(1) ] to have a length of 1 but got
    2*. Every step with a saved actual would be marked, including the ones saved for a note. Undo
    it.

    **Check yourself:** `git diff app/web/src/features/batches/StepItem.tsx` is empty; *Tests 22
    passed*.

    **Commit:** `app/web/src/features/batches/batchPage.test.tsx`, message
    `test that only a differing step is marked`.

11. **Run everything and ask for a test review** (say "review the tests").

    **Do:** in `app/`, `dotnet build -warnaserror` and `dotnet test`; in `app/web`,
    `npm run lint`, `npm run typecheck`, `npm test -- --run`, `npm run build` and
    `npx prettier --check .`.

    **Why:** the hook ran these at each commit; once more on the finished branch is what the test
    review starts from.

    **Check yourself:** all pass; *Passed: 29*; *Tests 22 passed*; `git status` shows nothing of
    this ticket.

    No commit.

## Before you ask for a test review

- [ ] `PatchStep` is used by every PATCH in `BatchEndpointsTests.cs`; `PatchAsJsonAsync` appears
      only inside it; *Passed: 25* after step 2.
- [ ] T1–T4 send anonymous objects, find steps by title, read the batch again after the PATCH,
      and delete their batch; *Passed: 29*.
- [ ] T2 and T3 check that a refused request saved nothing.
- [ ] C1–C4 at the end of `batchPage.test.tsx`; *Tests 22 passed*.
- [ ] You saw each test fail once, with the break from its step, and `git diff` shows no change
      outside the two test files.
- [ ] Every step is committed; `git status` shows nothing of this ticket left.
