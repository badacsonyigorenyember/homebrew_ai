# Lesson: a1-09 · Brew-day checklist

## What you will build

The batch page stops being a placeholder. `/batches/:id` shows the batch's name and key numbers
(OG, FG, ABV, IBU, SRM), then "Brew day · 3/14" and the 14 brew-day steps from a1-08 as a
checklist: a tick box, the title, the planned values on one line, and the time once ticked. The
batch recipe (fermentables, hops, yeast, extras) sits beside the checklist on a wide screen and
below it on a narrow one. Two new endpoints feed it: one reads the whole batch, one ticks or
unticks a step.

It is done when:

- **AC1** Ticking a step shows its time and moves the count; a reload keeps both.
- **AC2** Unticking clears the time.
- **AC3** An unknown batch, or a step of another batch, gives 404; the view shows "Batch not
  found".
- **AC4** A failed tick shows a message and the box goes back to how it was.
- **AC5** At phone width the recipe is below the checklist and nothing scrolls sideways.

The ACs are proven by tests written after the review (`test-lesson.md`); in this lesson you
check them by hand, in steps 12 to 15.

**How the pieces fit.**

```
BatchPage (/batches/:id)
  useBatch(id) ──► GET /api/batches/{id} ──► GetBatch: batch + recipe style + items + steps     steps 2, 5
  │  null (404) ──► "Batch not found"
  ├─ BatchNumbers     OG FG ABV IBU SRM                                                        step 7
  ├─ BrewDayChecklist "Brew day · 1/14", one StepItem per step                                 step 10
  │    StepItem: its own useTickStep ──► PATCH /api/batches/{id}/steps/{stepId} {done}          steps 3, 6, 9
  │              success: the batch query is marked stale and fetched again (time, count)
  │              failure: a message under the step, the box shows the saved state again
  └─ BatchRecipe      fermentables, hops, yeast, extras                                        step 8
```

The API reads the batch with EF Core in one request and sends it as one JSON object; the UI
keeps it in TanStack Query's cache under the key `['batches', <id>]`. A tick does not change the
cache by hand: it sends the PATCH, and when the API says yes, the batch is fetched again, so what
you see is always what the database holds. While the PATCH runs, the box shows the value you
clicked (step 9 says how).

Measured 2026-11-29 with SDK 10.0.115 and your Node 26.13.0, in a scratch copy of `app/` (outside
the repo) running against your stack: Claude built the design below there, and every output and
error message quoted in this lesson comes from that run. The trial batches it made are deleted.

| Thing | Value | Note |
|---|---|---|
| Batches on your stack | 0 | step 12 makes trial batches; step 16 deletes them |
| Recipe 1155's items, by `ref.ingredient.kind` | 2 fermentable, 3 hop, 1 yeast | no extras: the Extras group shows nothing for it |
| Item kinds in the 53 brewable recipes | fermentable, hop, yeast, misc | `water_salt` is allowed by `db/010_ref_schema.sql`; no item has a null `ingredient_id` today |
| `shadcn add checkbox` | 1 file, `src/components/ui/checkbox.tsx` | no new package: `@base-ui/react` is already installed |
| API tests today | 20 passed | web tests: 15 passed |

What the two endpoints send, once built (measured with curl; shortened):

- `GET /api/batches/9`:
  `{"id": 9, "number": 1, "name": "Trial checklist", "styleCode": "session-india-pale-ale",
  "styleName": "Session India Pale Ale", "brewDate": "2026-12-05", "status": "plan", "og": 1.0402,
  "fg": 1.008, "abv": 4.1, "ibu": 38.3, "srm": 5.6, "items": {"fermentables": [{"id": 34,
  "sourceItemId": 4668, "ingredientId": 63, "rawName": "Pale Ale Malt", "usage": "mash",
  "timeMin": null, "percentage": 90.54, "amount": 3.35, "unit": "kg"}, …], "hops": […],
  "yeast": […], "extras": []}, "steps": [{"id": 32, "position": 2, "title": "Heat strike water",
  "planned": [{"key": "strike_l", "label": "Strike water", "value": 11.1, "unit": "L"},
  {"key": "strike_c", "label": "Temperature", "value": 72.7, "unit": "°C"}], "doneAt": null}, …]}`
- `PATCH /api/batches/9/steps/32` with `{"done": true}`: the step, with
  `"doneAt": "2026-11-29T12:56:29.3413961Z"` (UTC, the `Z`).
- An unknown batch: 404, `Content-Type: application/problem+json`,
  `"detail": "There is no batch with id: 999999"`.

## Steps

1. **Check where you are.**

   **Do:** from the repo root, `git branch --show-current` and `git status`.

   **Why:** the work belongs on the ticket's branch, and a clean start keeps the review diff to
   this ticket.

   **Check yourself:** the branch is `a1-09-brew-day-checklist`; `git status` is clean.

   No commit.

2. **Read one batch: `GET /api/batches/{id}`**, in `app/api/Features/Batches/BatchEndpoints.cs`.

   **Read first (about 35 minutes, in this order).**
   - [Eager loading of related data](https://learn.microsoft.com/ef/core/querying/related-data/eager):
     "Eager loading", "Including multiple levels" and "Filtered include". Look at how `Include`
     and `ThenInclude` follow a navigation, and how `Where` and `OrderBy` sit inside an `Include`.
   - [Single vs. split queries](https://learn.microsoft.com/ef/core/querying/single-split-queries):
     "Cartesian explosion" and "Split queries", the first example. 2d uses it.
   - [Routing, "Route constraints"](https://learn.microsoft.com/aspnet/core/fundamentals/routing#route-constraints):
     the table; find `{id:long}`.
   - [Patterns, "Logical patterns"](https://learn.microsoft.com/dotnet/csharp/language-reference/operators/patterns#logical-patterns):
     the first example, with `is not` and `or`. 2f uses it.

   **2a. The step's response record.**

   **Do:** below the existing records at the top of the file, a positional record
   `BatchStepResponse` with `Id` (`long`), `Position` (`int`), `Title` (`string`), `Planned`
   (`List<PlannedValue>`) and `DoneAt` (`DateTime?`).

   **Why:** the UI needs the step's id (to tick it), its title and planned values (to show it)
   and its time. `Planned` is the `PlannedValue` record from `BrewDaySteps.cs`, not the raw
   `jsonb` text that `BatchStep.Planned` holds: sent as a string, the UI would get
   `"planned": "[{\"key\": …"` and have to parse JSON inside JSON. `DoneAt` is `DateTime?`
   because "not ticked" is `null`, as in the column. `Source`, `Actual` and `Note` stay out until
   a ticket needs them (a1-10 adds what it shows).

   **Check yourself:** `dotnet build` in `app/`: no warnings.

   **2b. The groups and the batch's response records.**

   **Do:** two more records:
   - `BatchItemGroups` with `Fermentables`, `Hops`, `Yeast` and `Extras`, each a
     `List<BatchItemResponse>` (the record `CreateBatch` already uses);
   - `BatchDetailResponse` with, in this order: `Id` (`long`), `Number` (`int`), `Name`
     (`string`), `StyleCode` (`string`), `StyleName` (`string?`), `BrewDate` (`DateOnly`),
     `Status` (`string`), `OG`, `FG`, `ABV`, `IBU`, `SRM` (`decimal?` each), `Items`
     (`BatchItemGroups`) and `Steps` (`List<BatchStepResponse>`).

   **Why:** the ticket asks for the items "grouped as fermentables, hops, yeast and extras", and
   a record with four named lists says so in the JSON (`"items": {"fermentables": […], …}`):
   the UI reads `items.hops` and never sorts anything. A flat list with a `kind` field would
   push the grouping into every screen that shows a recipe. `BatchItemResponse` is reused because
   an item looks the same in both answers. The style comes as code and name, like
   `BatchSummaryResponse`, so the page can show the name and fall back to the code.

   **Check yourself:** `dotnet build`: no warnings.

   **2c. The handler's signature and its route.**

   **Do:** a method `private static async Task<Results<Ok<BatchDetailResponse>,
   ProblemHttpResult>> GetBatch(long id, AppDbContext context, CancellationToken
   cancellationToken)`. For now its body returns `TypedResults.Problem(…)` with status 404 and
   a detail such as `"There is no batch with id: " + id` (2d puts the query in front of it). In
   `MapBatchEndpoints`, after the `MapGet("/", …)` line: `group.MapGet("/{id:long}", GetBatch)`
   followed by `.ProducesProblem(StatusCodes.Status404NotFound)`, as `CreateBatch` does.

   **Why:** `{id}` in the route is a *route parameter*: ASP.NET Core takes that part of the path
   and hands it to the handler's parameter of the **same name** (`id`). `:long` is a *route
   constraint*: the route only matches when that part is a whole number, so `/api/batches/abc`
   never reaches your code. Measured: it answers 404 with an **empty** body and no
   `Content-Type`, which step 5 relies on. `Results<Ok<…>, ProblemHttpResult>` is the same "one
   of these two answers" type as `CreateBatch`'s, and it is what tells the OpenAPI document both
   answers exist.

   **Watch out:** a route parameter named differently from the handler's parameter
   (`{batchId:long}` with `long id`). ASP.NET Core then looks for `id` in the query string
   instead. Keep the two names equal.

   **Check yourself:** `dotnet build`: no warnings. With the API running ("Run the API" in
   `app/README.md`), `curl -i http://localhost:5080/api/batches/1` answers 404 with your detail.

   **2d. Load the batch with everything the page shows.**

   **Do:** at the top of `GetBatch`'s body, a `var batch` = `await context.Batches`, then on its
   own lines, in this order:
   - `.Include(b => b.Recipe).ThenInclude(r => r.Style)`;
   - `.Include(b => b.Items).ThenInclude(i => i.Ingredient)`;
   - `.Include(b => b.Steps.Where(…).OrderBy(…))`: only the steps whose `Phase` is
     `"brew_day"`, ordered by `Position`;
   - `.AsSplitQuery()`;
   - `.SingleOrDefaultAsync(b => b.Id == id, cancellationToken)`.

   Then an `if` on `batch is null` that returns the 404 problem from 2c (move it there).

   **Why:** EF Core loads only the table you query. A navigation such as `batch.Recipe` or
   `batch.Items` stays empty unless you ask for it: that is **eager loading**, and `Include`
   asks for one navigation, `ThenInclude` for one more level below it. The style lives two steps
   away (batch → recipe → style) and the item's kind one step below the item (item →
   ingredient), so both chains need a `ThenInclude`. The `Where` and `OrderBy` **inside** the
   `Include` are a *filtered include*: they run in the database, so the steps arrive in
   checklist order and only the brew-day ones (M3 adds the other phases to the same table).
   `SingleOrDefaultAsync` gives the one batch or `null`, which becomes the 404 (AC3).

   `AsSplitQuery()`: with two lists in one query (items and steps), EF Core by default joins
   them in one SQL statement, which returns every item once **per step** (6 × 14 = 84 rows for
   recipe 1155): a *cartesian explosion*. A split query reads each list with its own statement.
   Measured without it, the API's output shows a warning on the first request: *Compiling a
   query which loads related collections for more than one collection navigation, either via
   'Include' or through projection, but no 'QuerySplittingBehavior' has been configured.* With
   it, the warning is gone and the steps still come in order.

   **Watch out:** leaving out the recipe's `Include`. It builds, and the request fails. Measured:
   500, and the API's output says *System.NullReferenceException: Object reference not set to
   an instance of an object.* at the line that reads `batch.Recipe.Style`: your context does not
   track queries (`Program.cs`), so a navigation you did not include stays at its `null!`.

   **Check yourself:** `dotnet build`: no warnings, though `batch` is not used after the `if`
   yet; 2f returns it.

   **2e. Turn a step and an item into their response records.**

   **Do:** two small private static methods, each one expression (`=>`), below `GetBatch`:
   - `ToStepResponse(BatchStep step)` returning a `BatchStepResponse`: the step's `Id`,
     `Position` and `Title`, then its planned values read back from text with
     `JsonSerializer.Deserialize<List<PlannedValue>>(step.Planned, JsonSerializerOptions.Web)`
     followed by `?? []`, then its `DoneAt`;
   - `ToItemResponse(BatchItem item)` returning a `BatchItemResponse` with the item's nine
     fields, in the record's order.

   **Why:** a1-08 wrote `Planned` with `JsonSerializerOptions.Web` (lower-case `key`, `label` …);
   reading it back needs the same options, or no name matches and every value comes out empty.
   `Deserialize` returns `null` for the JSON text `null`; `?? []` makes that an empty list, as
   the column's default `'[]'` means. One method per conversion, because 2f uses each in more
   than one place, and step 3 uses `ToStepResponse` again.

   **Check yourself:** `dotnet build`: no warnings.

   **2f. Group the items and answer.**

   **Do:** a private static method `ItemsOfKind(List<BatchItem> items, string kind)` returning
   `List<BatchItemResponse>`: one expression, a spread (`[.. …]`) of the items whose
   `Ingredient?.Kind` equals `kind`, each through `ToItemResponse`. Then, at the end of
   `GetBatch`:
   - a `new BatchItemGroups(…)` with `ItemsOfKind` for `"fermentable"`, `"hop"` and `"yeast"`,
     and as the fourth list the items whose `Ingredient?.Kind` is **not** one of those three,
     written as the pattern `is not ("fermentable" or "hop" or "yeast")`;
   - `return TypedResults.Ok(new BatchDetailResponse(…))` with the batch's fields, the style's
     `Code` and `Name` from `batch.Recipe.Style`, the groups, and the steps each through
     `ToStepResponse`.

   **Why:** `ref.ingredient.kind` is one of `fermentable`, `hop`, `yeast`, `misc`, `water_salt`
   (`db/010_ref_schema.sql`), and an item may have no ingredient at all (`ingredient_id` null for
   an unlisted extra). Extras are defined as "everything else", not as `misc`: then a salt, a
   free-text item or a kind added later still shows up somewhere, and no item is ever dropped.
   `?.` gives `null` when there is no ingredient, and `null` is not one of the three, so it lands
   in Extras. This grouping is display, not brewing maths, so it may live in C# (C4).

   **Check yourself:** `dotnet build`: no warnings; `dotnet test`: 20 passed. Then with the API
   running: make a trial batch from recipe 1155, as a1-08 did:
   `curl -s -H 'Content-Type: application/json' -d '{"recipeId": 1155, "name": "Trial 1", "brewDate": "2026-12-05"}' http://localhost:5080/api/batches`
   and note its `id`. `curl -s http://localhost:5080/api/batches/<id>` shows the shape at the top
   of this lesson: two fermentables, three hops, one yeast, no extras, and 14 steps with
   positions 0 to 13. Keep the batch for step 3.

   **Commit:** `git add app/api/Features/Batches/BatchEndpoints.cs`, message
   `Read one batch with its items and steps`.

3. **Tick and untick a step: `PATCH /api/batches/{id}/steps/{stepId}`**, in the same file.

   **Read first (about 20 minutes).**
   - [Tracking vs. no-tracking queries](https://learn.microsoft.com/ef/core/querying/tracking):
     "Tracking queries" and "Configuring the default tracking behavior". Your `Program.cs` sets
     the default to no-tracking.
   - [Saving data, "Approach 1: change tracking and SaveChanges"](https://learn.microsoft.com/ef/core/saving/):
     the three-step example.
   - [The `init` keyword](https://learn.microsoft.com/dotnet/csharp/language-reference/keywords/init):
     the first paragraph and example.

   **3a. Let the code change `DoneAt`.**

   **Do:** in `BatchStep.cs`, change `DoneAt`'s accessor from `init` to `set`. Only that one
   property.

   **Why:** `init` means "set once, when the object is created". Every property of your entities
   is `init`, which is right for what is never edited. `DoneAt` is the first column the app
   changes on an existing row, so it, and only it, gets a `set`. Measured with `init`, step 3e's
   assignment fails to build: *error CS8852: Init-only property or indexer 'BatchStep.DoneAt'
   can only be assigned in an object initializer, or on 'this' or 'base' in an instance
   constructor or an 'init' accessor.*

   **Check yourself:** `dotnet build`: no warnings.

   **3b. The request record.**

   **Do:** at the top of `BatchEndpoints.cs`, a record `UpdateStepRequest` with one property,
   `Done`, of type `bool?`. No `[Required]`.

   **Why:** **PATCH** is the HTTP method for "change part of this thing": the body names only the
   fields to change, and a field left out stays as it is. That is why `Done` is nullable and not
   required: `{}` changes nothing, and a1-10 adds `Actual` and `Note` to the same record without
   making every call send all three. JSON reading still checks the type: measured,
   `{"done": "yes"}` answers 400 with *Failed to read parameter "UpdateStepRequest request" from
   the request body as JSON.*

   **Check yourself:** `dotnet build`: no warnings.

   **3c. The handler's signature and its route.**

   **Do:** `private static async Task<Results<Ok<BatchStepResponse>, ProblemHttpResult>>
   UpdateStep(long id, long stepId, UpdateStepRequest request, AppDbContext context,
   CancellationToken cancellationToken)`, its body returning a 404 problem for now (3d puts the
   query in front of it). In `MapBatchEndpoints`:
   `group.MapPatch("/{id:long}/steps/{stepId:long}", UpdateStep)` with
   `.ProducesProblem(StatusCodes.Status404NotFound)`.

   **Why:** the step lives under its batch in the URL, so the path itself says "step 32 of batch
   9", and 3d checks both. Two route parameters, each matched to the handler's parameter of the
   same name; `request` has no route value with its name and is a class, so it is read from the
   body.

   **Check yourself:** `dotnet build`: no warnings.

   **3d. Find the step, tracked, within its batch.**

   **Do:** at the top of the body, a `var step` = `await context.BatchSteps`, then
   `.AsTracking()`, then `.SingleOrDefaultAsync(…)` with a condition that the step's `Id` is
   `stepId` **and** its `BatchId` is `id`. Then an `if` on `step is null` returning the 404
   problem, with a detail such as `$"Batch {id} has no step with id: {stepId}"`.

   **Why:** EF Core saves changes only to objects it **tracks**: it remembers what it loaded and
   compares on `SaveChangesAsync`. Your `Program.cs` turns tracking off for every query, which
   is right for reads; `AsTracking()` turns it back on for this one query, because this one
   changes what it loads. The `BatchId` condition is AC3's "a step of another batch": a step id
   is unique on its own, so without it `/api/batches/1/steps/32` would tick batch 9's step. One
   query and one 404 cover the unknown batch, the unknown step and the wrong pair alike.

   **Watch out:** leaving out `AsTracking()`. Nothing fails, and the tick is lost. Measured: the
   PATCH answers 200 with `"doneAt": "2026-11-29T12:57:16.6651342Z"`, and
   `select done_at from app.batch_step where id = 32` says `NULL`: `SaveChangesAsync` saw no
   tracked object and wrote nothing. The UI would show the time until the next reload.

   **Check yourself:** `dotnet build`: no warnings.

   **3e. Set or clear the time, save, answer.**

   **Do:**
   - an `if` on `request.Done is not null` whose body sets `step.DoneAt` to `DateTime.UtcNow`
     when `request.Done.Value` is true, and to `null` when it is false (a ternary);
   - `await context.SaveChangesAsync(cancellationToken);`
   - `return TypedResults.Ok(ToStepResponse(step));`

   **Why:** `DateTime.UtcNow`, not `DateTime.Now`: times are stored in UTC and shown in local
   time (SYSTEM.md §9); Npgsql refuses to write a local `DateTime` into a `timestamptz` column.
   The server's clock decides the time, not the browser's, so two devices never disagree about
   when a step was done. Ticking an already ticked step sets a new time, as the ticket says
   ("true sets `done_at` to now"). Returning the step lets a caller show it without asking
   again.

   **Check yourself:** `dotnet build`: no warnings; `dotnet test`: 20 passed. With the API
   running and the step 2 batch, take one step id from its GET, then:
   - `curl -s -X PATCH -H 'Content-Type: application/json' -d '{"done": true}' http://localhost:5080/api/batches/<id>/steps/<stepId>`:
     the step with a `doneAt` ending in `Z`; the GET shows the same time;
   - the same with `{}`: unchanged; with `{"done": false}`: `"doneAt": null` (AC2);
   - the same with a batch id that is not the step's, for example `<id>` plus 1000: 404 (AC3).

   Without `-H 'Content-Type: application/json'` the answer is *415 Unsupported Media Type*
   (measured), as in a1-07.

   **Commit:** `git add app/api/Features/Batches/BatchStep.cs app/api/Features/Batches/BatchEndpoints.cs`,
   message `Tick and untick a brew-day step`.

4. **Add the shadcn checkbox.**

   **Do:** in `app/web`, `npx shadcn@latest add checkbox`.

   **Why:** a tick box has to be reachable with Tab, toggle with Space, tell a screen reader
   "checkbox, checked", and look right in light and dark mode; the generated component (Base UI
   underneath, like your `Sheet` and `Dialog`) does all of that. Unlike `Input`, it is not a
   real `<input>`: it draws a `<span role="checkbox">` with a hidden input beside it, which is
   why step 9 uses its own props (`checked`, `onCheckedChange`), not `register` or `onChange`.

   **Check yourself:** measured, the output says *Created 1 file:* `src/components/ui/checkbox.tsx`;
   `package.json` does not change. Nothing uses it yet: lint, typecheck, tests and build pass.

   **Commit:** `git add app/web/src/components/ui/checkbox.tsx`, message
   `Add the shadcn checkbox`.

5. **Write the read side of the batch in `api.ts`**: the types, `fetchBatch` and `useBatch`, in
   `src/features/batches/api.ts`.

   **Read first (about 15 minutes).**
   - Your own `fetchBatches` and `useBatches` in `api.ts`: this step is the same shape, with a
     parameter.
   - [TanStack Query — Query keys, "Array keys with variables"](https://tanstack.com/query/latest/docs/framework/react/guides/query-keys#array-keys-with-variables)
     and [Query functions, "Query function variables"](https://tanstack.com/query/latest/docs/framework/react/guides/query-functions#query-function-variables):
     how an id goes into the key and into the function.

   **5a. The step and item types.**

   **Do:** four exported object types, the field names exactly as the JSON at the top of this
   lesson:
   - `PlannedValue`: `key`, `label`, `unit` (`string`), `value` (`number`);
   - `BatchStep`: `id`, `position` (`number`), `title` (`string`), `planned`
     (`PlannedValue[]`), `doneAt` (`string | null`);
   - `BatchItem`: `id` (`number`), `sourceItemId`, `ingredientId` (`number | null`), `rawName`,
     `usage` (`string`), `timeMin`, `percentage` (`number | null`), `amount` (`number`), `unit`
     (`string`);
   - `BatchItemGroups`: `fermentables`, `hops`, `yeast`, `extras`, each `BatchItem[]`.

   **Why:** the hand-written mirror of the C# records, as `BatchSummary` is (a2-02 generates them
   later). `doneAt` stays a string: it is a UTC moment, and step 9 turns it into a local time only
   where it is shown.

   **5b. The batch type.**

   **Do:** an exported `BatchDetail` with `id`, `number` (`number`), `name`, `styleCode`
   (`string`), `styleName` (`string | null`), `brewDate` (`string`), `status` (`BatchStatus`),
   `og`, `fg`, `abv`, `ibu`, `srm` (`number | null` each), `items` (`BatchItemGroups`) and
   `steps` (`BatchStep[]`).

   **Why:** `status` reuses your `BatchStatus` union; the numbers are `| null` because the API's
   are `decimal?`.

   **5c. `fetchBatch`.**

   **Do:** not exported: `async function fetchBatch(id: number): Promise<BatchDetail | null>`.
   Its body, in this order:
   - a `const response` = `await fetch(…)` with a template literal of `/api/batches/` and the
     id;
   - an `if`: when `response.status` is `404`, return `null`;
   - an `if`: when the response is not `ok`, throw an `Error` naming the status (as in
     `fetchBatches`), for example *Loading the batch failed: 502*;
   - `return response.json();`.

   **Why:** a batch that does not exist is an **answer**, not a failure, so it is returned as
   `null`, and the page shows "Batch not found" (AC3). Thrown as an error instead, it would be
   retried: TanStack Query retries a failed query three times, about 7 s in all (a0-04), before
   the page could say anything. The check reads the **status**, not the content type: the
   problem JSON comes only when your code answers 404, and a path like `/api/batches/abc` is
   refused by the route constraint with an empty body (2c). The 404 check comes before the `ok`
   check, because a 404 is not `ok`.

   **5d. `useBatch`.**

   **Do:** exported `useBatch(id: number)`, returning `useQuery` with `queryKey: ['batches', id]`
   and `queryFn`, an arrow function with no parameters that returns `fetchBatch(id)`.

   **Why:** `queryFn` must be a function TanStack Query can call with no arguments of yours, so
   the id goes in through an arrow function around the call. The key holds the id, so each
   batch has its own cache entry, and it starts with `'batches'`, so your `useCreateBatch`'s
   invalidation of `['batches']` also marks every open batch stale (keys match by prefix). The id
   is a `number`: step 6 builds the same key from `batch.id`, which is a number, and a key with
   `'9'` is a different key from one with `9`.

   **Check yourself:** `npm run typecheck` and `npm run lint` pass; nothing calls the hook yet.

   **Commit:** `git add app/web/src/features/batches/api.ts`, message `Add the batch query`.

6. **Write the tick side of `api.ts`**: the request type, `tickStep` and `useTickStep`.

   **Read first (about 20 minutes).**
   - Your own `createBatch` and `useCreateBatch` in `api.ts`: the same shape, with a PATCH.
   - [TanStack Query — Mutations](https://tanstack.com/query/latest/docs/framework/react/guides/mutations):
     the list of states, and that `variables` holds what was passed to `mutate`.
   - [TanStack Query — Optimistic updates, "Via the UI"](https://tanstack.com/query/latest/docs/framework/react/guides/optimistic-updates#via-the-ui):
     the idea step 9 uses. Read it now, it explains why this hook changes nothing in the cache.

   **6a. The request type and `tickStep`.**

   **Do:** an exported type `TickStepRequest` with `stepId` (`number`) and `done` (`boolean`).
   Then, not exported, `async function tickStep(batchId: number, request: TickStepRequest):
   Promise<BatchStep>`:
   - a `const response` = `await fetch(…)` with a template literal of `/api/batches/`, the
     batch id, `/steps/` and `request.stepId`, and an options object: `method: 'PATCH'`, the
     same `headers` as `createBatch`, and `body: JSON.stringify(…)` of an object with only
     `done`;
   - an `if`: when the response is not `ok`, throw an `Error` such as *Saving the step failed:
     502*;
   - `return response.json();`.

   **Why:** the body carries only `done`: `stepId` is already in the URL, and the API's
   `UpdateStepRequest` has no such field. No problem-details branch: the API's only error here is
   the 404, and the UI never sends a step it did not get from the API, so a status in the
   message is enough.

   **6b. `useTickStep`.**

   **Do:** exported `useTickStep(batchId: number)`. First line `const queryClient =
   useQueryClient();`. Then return `useMutation({…})` with:
   - `mutationFn`: an arrow function taking `request: TickStepRequest` and returning
     `tickStep(batchId, request)`;
   - `onSuccess`: an arrow function with no parameters returning
     `queryClient.invalidateQueries({ queryKey: ['batches', batchId] })`.

   **Why:** `mutate` passes one value to `mutationFn`, so the step id and `done` travel together
   in one object, and the batch id comes from the hook's parameter. After a successful tick the
   cached batch is out of date (its `doneAt` and the count); invalidating its key fetches it
   again, and returning that promise keeps the mutation pending until the fresh batch is in the
   cache, so the box never flickers back (your `useCreateBatch` does the same).

   **Watch out:** `onSettled` instead of `onSuccess`, as the TanStack docs' examples write it.
   `onSettled` also runs after a **failed** tick, and if the tick failed because the API is down,
   the refetch fails too. Measured: after the retries the whole page is replaced by *The batch
   could not be loaded: Loading the batch failed: 502*. With `onSuccess`, a failed tick changes
   nothing on the server, nothing is refetched, and the page stays (AC4).

   **Check yourself:** `npm run typecheck` and `npm run lint` pass.

   **Commit:** `git add app/web/src/features/batches/api.ts`, message `Add the tick mutation`.

7. **Write `BatchNumbers`**, the five key numbers, in `src/features/batches/BatchNumbers.tsx`.

   **Read first (about 10 minutes).**
   - [MDN — `<dl>`: the description list element](https://developer.mozilla.org/en-US/docs/Web/HTML/Reference/Elements/dl):
     the first example, and "Wrapping name-value groups in `div` elements".
   - [MDN — `Number.prototype.toFixed()`](https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Global_Objects/Number/toFixed):
     the first example.
   - [Tailwind — grid-template-columns](https://tailwindcss.com/docs/grid-template-columns):
     "Basic example" and "Responsive design".

   **7a. The number text.**

   **Do:** above the component, a function `numberText(value: number | null, digits: number):
   string` that returns `'–'` (an en dash) when `value` is `null`, else `value.toFixed(digits)`.
   One `return` with a ternary.

   **Why:** five numbers, one rule for "no value" and for the decimals: OG 1.0402 shows as
   *1.040*, as a hydrometer reads. Rounding for display is not brewing maths: the value itself is
   the SQL's.

   **7b. The props and the list.**

   **Do:** `type BatchNumbersProps` with one field, `batch` (`BatchDetail`, a type import), and
   `export function BatchNumbers({ batch }: BatchNumbersProps)`. It returns a `<dl>` with
   `className="grid grid-cols-3 gap-3 sm:grid-cols-5"` holding five `<div>`s, one per number, in
   this order: OG (3 decimals), FG (3), ABV % (1), IBU (0), SRM (1). Each `<div>` holds:
   - a `<dt>` with `className="text-xs text-muted-foreground"` and the name (`OG`, `FG`,
     `ABV %`, `IBU`, `SRM`);
   - a `<dd>` with `className="text-lg font-semibold tabular-nums"` and
     `numberText(batch.og, 3)` (and so on) in curly braces.

   **Why:** a `<dl>` is HTML's list of name–value pairs; a screen reader reads "OG, 1.040". The
   names small and grey, the numbers big, so the values stand out at arm's length on brew day.
   `grid-cols-3` puts three in a row on a phone (two rows); `sm:grid-cols-5` all five in one row
   from 640 px. `tabular-nums` gives every digit the same width, so numbers do not jump when they
   change.

   **Check yourself:** typecheck and lint pass. Not on a page yet; step 11 shows it.

   **Commit:** `git add app/web/src/features/batches/BatchNumbers.tsx`, message
   `Add the batch numbers`.

8. **Write `BatchRecipe`**, the four item groups, in `src/features/batches/BatchRecipe.tsx`.

   **8a. The item's detail text.**

   **Do:** a function `itemDetail(item: BatchItem): string`. It takes the item's `usage` with
   its underscore replaced by a space (`replace('_', ' ')`, so `dry_hop` reads *dry hop*); when
   `timeMin` is not `null` **and** greater than 0 it returns that, a space, the minutes and
   ` min` (a template literal); otherwise the usage alone.

   **Why:** a hop's time matters (*boil 60 min*), but the pipeline writes `0` for a whirlpool or
   dry hop, and *whirlpool 0 min* is noise. Both conditions are written out: `timeMin > 0` alone
   does not type-check on a `number | null`, and a bare truthiness test (`item.timeMin && …`) is
   the `0` pitfall from `BatchesPage`, here hiding behind a rule.

   **8b. One group.**

   **Do:** a component that is **not** exported, `ItemGroup`, with props `title` (`string`) and
   `items` (`BatchItem[]`) in a `type ItemGroupProps`. Its body:
   - an early return of `null` when `items.length` is 0;
   - otherwise a `<div>` with `className="flex flex-col gap-1"` holding an `<h3>` with
     `className="font-medium"` and the title, then a `<ul>` with
     `className="flex flex-col gap-1 text-sm"`, mapping each item to an `<li>` with
     `key={item.id}` and `className="flex justify-between gap-2"`. Inside each `<li>`, two
     `<span>`s:
     - the first, with `className="min-w-0 wrap-break-word"`: the item's `rawName`, `{' '}`, and
       a nested `<span>` with `className="text-muted-foreground"` holding `itemDetail(item)`;
     - the second, with `className="shrink-0 tabular-nums"`: the `amount`, a space, the `unit`.

   **Why:** a component may return `null` to draw nothing: recipe 1155 has no extras, and an
   "Extras" heading over an empty list says nothing. Four groups share one component, so their
   look cannot drift apart; it stays in this file and unexported because only `BatchRecipe` uses
   it. `justify-between` puts the name left and the amount right, like a recipe sheet.
   `min-w-0 wrap-break-word` lets a long name wrap instead of pushing the page wider (AC5), and
   `shrink-0` keeps the amount on one line.

   **8c. The recipe.**

   **Do:** `type BatchRecipeProps` with `items` (`BatchItemGroups`), and
   `export function BatchRecipe({ items }: BatchRecipeProps)`. It returns a `<section>` with
   `className="flex min-w-0 flex-col gap-3"` holding an `<h2>` with
   `className="text-lg font-semibold"` and the text "Recipe", then four `ItemGroup`s, in this
   order: title "Fermentables" with `items.fermentables`, "Hops" with `items.hops`, "Yeast" with
   `items.yeast`, "Extras" with `items.extras`.

   **Why:** four plain lines, not a `map` over an array of titles and keys: four is few enough to
   read at a glance (C7), and the order on screen is the order in the file. `min-w-0`: step 11
   puts this section in a grid, and a grid item is by default never narrower than its content,
   so a long word could widen the page; `min-w-0` lets it shrink.

   **Check yourself:** typecheck and lint pass.

   **Commit:** `git add app/web/src/features/batches/BatchRecipe.tsx`, message
   `Add the batch recipe`.

9. **Write `StepItem`**, one step of the checklist with its own tick, in
   `src/features/batches/StepItem.tsx`.

   **Read first (about 20 minutes).**
   - [shadcn — Checkbox (Base UI)](https://ui.shadcn.com/docs/components/base/checkbox):
     "Usage" and "Checked state".
   - [Base UI — Checkbox](https://base-ui.com/react/components/checkbox): the example that wraps
     `Checkbox.Root` in a `<label>`, and the `onCheckedChange` row of the API table.
   - [MDN — `<label>`](https://developer.mozilla.org/en-US/docs/Web/HTML/Reference/Elements/label):
     the second paragraph, "nest the input directly inside the label".
   - [MDN — `Date.prototype.toLocaleTimeString()`](https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Global_Objects/Date/toLocaleTimeString):
     "Using options".

   **9a. The two text functions.**

   **Do:** above the component:
   - `plannedText(planned: PlannedValue[]): string`: each value as a template literal of its
     `label`, a space, its `value`, a space, its `unit`, the pieces joined with ` · ` (a `map`,
     then `join`);
   - `doneTime(doneAt: string): string`: `new Date(doneAt)`, then `.toLocaleTimeString(…)` with
     `[]` as the first argument and `{ hour: '2-digit', minute: '2-digit' }` as the second.

   **Why:** the planned values on one line read *Strike water 11.1 L · Temperature 72.7 °C*
   (measured). `doneAt` is a UTC moment (the `Z`), so `new Date` reads it right, and
   `toLocaleTimeString` shows it in the browser's time zone (SYSTEM.md §9). `[]` means "the
   browser's own language"; the options drop the seconds. Measured in an English (US) browser:
   *01:59 PM*; yours may say *13:59*.

   **9b. The props, the mutation and the box's state.**

   **Do:** `type StepItemProps` with `batchId` (`number`) and `step` (`BatchStep`), and
   `export function StepItem({ batchId, step }: StepItemProps)`. Its first lines:
   - `const tickStep = useTickStep(batchId);`
   - `const checked` = a ternary: when `tickStep.isPending`, `tickStep.variables.done`; else
     `step.doneAt !== null`.

   **Why:** each step calls its **own** mutation, so each has its own pending state and its own
   error: tick two steps quickly and both are tracked, and a failure shows under the step it
   belongs to. One mutation in the list would remember only the last call.

   `checked` is the box's state, **derived** from two sources and stored in no `useState`:
   while the request runs, the value you clicked (the mutation's `variables`, what was passed to
   `mutate`); otherwise what the server holds. This is the docs' *optimistic update via the UI*:
   the box moves at once, and nothing in the cache is changed by hand. AC4 follows from it: when
   the request fails, the mutation is no longer pending, so the box shows the server's value
   again, which never changed.

   **Watch out:** reading `tickStep.variables` outside the `isPending` branch. Measured:
   *error TS18048: 'tickStep.variables' is possibly 'undefined'.* Before the first `mutate` there
   are no variables; inside `isPending` there always are, and TypeScript knows it (narrowing).

   **9c. The list item and the label.**

   **Do:** return (round bracket on the `return` line) an `<li>` with
   `className="flex flex-col gap-1"`. Inside it a `<label>` with
   `className="flex min-h-11 items-center gap-3 rounded-lg border px-3 py-2"`.

   **Why:** the whole row is the label, so a tap anywhere on it toggles the box: the tap target
   is the row, not the 16 px box. `min-h-11` is 2.75 rem, **44 px**, the ticket's minimum.
   Measured without it, the Chill row (no planned values, one line of text) is 42 px high.
   `items-center` centres the box and the time on the text block. The `<li>` is a column
   because 9f puts an error message under the label.

   **9d. The checkbox.**

   **Do:** the label's first child: a `Checkbox` (from `@/components/ui/checkbox`) with three
   props:
   - `checked={checked}`;
   - `disabled={tickStep.isPending}`;
   - `onCheckedChange`: an arrow function that takes `done` and calls `tickStep.mutate(…)` with
     an object of `stepId: step.id` and `done`.

   **Why:** `checked` with `onCheckedChange` makes it **controlled**: the box shows `checked`,
   and a click only reports the wish through `onCheckedChange(newValue)`. Base UI calls it with
   the new value first (a `boolean`), which is exactly what the API's `done` wants. `disabled`
   while pending stops a second click from sending a second request before the first is
   answered. Nested inside the `<label>`, Base UI links the two itself (measured: the box gets
   `aria-labelledby` pointing at the label), so a screen reader names the box by the row's text.

   **Watch out:** `onCheckedChange={tickStep.mutate}`. Measured: *error TS2322: Type
   'UseMutateFunction<BatchStep, Error, TickStepRequest, unknown>' is not assignable to type
   '(checked: boolean, eventDetails: …) => void'.* `mutate` wants the request object, and the box
   gives a `boolean`; the arrow function is where one becomes the other.

   **9e. The title, the planned values and the time.**

   **Do:** after the `Checkbox`, still in the label:
   - a `<span>` with `className="flex min-w-0 flex-1 flex-col"` holding a `<span>` with
     `className="font-medium"` and the step's `title`, then, only when `step.planned.length > 0`
     (`&&`), a `<span>` with `className="text-sm text-muted-foreground"` and
     `plannedText(step.planned)`;
   - then, only when `step.doneAt !== null`, a `<span>` with `className="text-sm tabular-nums"`
     and `doneTime(step.doneAt)`.

   **Why:** `<span>`s, not `<div>`s or `<p>`s: HTML allows only *phrasing* content (text and
   inline elements such as `<span>`) inside a `<label>`
   ([MDN, "Technical summary"](https://developer.mozilla.org/en-US/docs/Web/HTML/Reference/Elements/label#technical_summary)).
   `flex-1` lets the text take the room
   between the box and the time; `min-w-0` lets it wrap instead of pushing the time off the
   screen (AC5). The `> 0` comparison, not `step.planned.length &&`: that would draw a *0* under
   Chill. The time is **the server's** `doneAt`, not the click's moment, so it shows once the
   refetch from step 6 is in, and a reload shows the same (AC1). Inside the `doneAt !== null`
   branch TypeScript knows `doneAt` is a string, so `doneTime` accepts it.

   **9f. The error message.**

   **Do:** after the `</label>`, still in the `<li>`: when `tickStep.isError`, a `<p>` with
   `role="alert"`, `className="text-sm text-destructive"` and `tickStep.error.message`.

   **Why:** AC4's message, under the step it is about. `role="alert"` makes a screen reader read
   it out when it appears (as in `NewBatchForm`). It goes away by itself when the next tick of
   this step starts: a new `mutate` resets the error.

   **Check yourself:** typecheck and lint pass.

   **Commit:** `git add app/web/src/features/batches/StepItem.tsx`, message
   `Add the checklist step`.

10. **Write `BrewDayChecklist`**, the heading with the count and the list, in
    `src/features/batches/BrewDayChecklist.tsx`.

    **Read first (about 10 minutes).**
    - [react.dev — Choosing the State Structure, "Avoid redundant state"](https://react.dev/learn/choosing-the-state-structure#avoid-redundant-state).
    - [MDN — `Array.prototype.filter()`](https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Global_Objects/Array/filter):
      the first example.

    **10a. The count.**

    **Do:** `type BrewDayChecklistProps` with `batchId` (`number`) and `steps` (`BatchStep[]`),
    and `export function BrewDayChecklist({ batchId, steps }: BrewDayChecklistProps)`. First
    line: `const doneCount` = the number of steps whose `doneAt` is not `null` (`filter`, then
    `.length`).

    **Why:** the count is **derived**: it is computed from the steps on every render, never kept
    in a `useState`. A stored count would have to be updated by hand at every tick and untick,
    and the first time one of them forgets, the heading lies. Computed, it is always right, and
    it moves when the refetched steps arrive (AC1).

    **10b. The section, heading and list.**

    **Do:** return a `<section>` with `className="flex min-w-0 flex-col gap-3 lg:col-span-2"`
    holding:
    - an `<h2>` with `className="text-lg font-semibold"` and the text `Brew day · `, then
      `{doneCount}`, `/`, `{steps.length}`;
    - a `<ul>` with `className="flex flex-col gap-2"`, mapping each step to a `StepItem` with
      `key={step.id}`, `batchId={batchId}` and `step={step}`.

    **Why:** the heading reads *Brew day · 0/14* (the ticket's wording, and M3's dropdown label
    later). `lg:col-span-2`: step 11's grid has three columns from 1024 px; the checklist takes
    two of them and the recipe one. `min-w-0` for the grid reason in 8c. The key is the step's
    database id; each `StepItem` keeps its own mutation, and the key is how React knows which
    one belongs to which step after a refetch.

    **Check yourself:** typecheck and lint pass.

    **Commit:** `git add app/web/src/features/batches/BrewDayChecklist.tsx`, message
    `Add the brew-day checklist`.

11. **Put it together on `BatchPage`**, and fix the test it breaks.

    **11a. Read the batch from its own endpoint.**

    **Do:** in `BatchPage.tsx`, keep `const { id } = useParams();` and replace the
    `useBatches()` line with `const batch = useBatch(Number(id));`. Remove the `find` and the
    old `<h1>` return; keep the loading and error early returns, with `batch` in place of
    `batches` (and the error sentence about the batch). Remove `useBatches` from the imports.

    **Why:** a URL parameter is always a string (or `undefined`), and the hook wants a number
    (5d). `Number('9')` is `9`; `Number('abc')` and `Number(undefined)` are `NaN`, which becomes
    `/api/batches/NaN`, refused by the route constraint with a 404, so the page says "Batch not
    found", which is the truth. The list of batches is no longer read here: the page asks for
    exactly the one batch it shows, with everything it needs.

    **Watch out:** `useBatch(id)` without `Number`. Measured: *error TS2345: Argument of type
    'string | undefined' is not assignable to parameter of type 'number'.*

    **11b. Not found.**

    **Do:** after the error return, an `if` on `batch.data === null` that returns an `<h1>`
    with `className="text-2xl font-semibold"` and the text "Batch not found".

    **Why:** `null` is `fetchBatch`'s answer for a 404 (5c). After this `if`, TypeScript knows
    `batch.data` is a `BatchDetail`, so the rest reads its fields without checks (narrowing). An
    `<h1>`, as every page has one.

    **11c. The header.**

    **Do:** return (round bracket on the `return` line) a `<div>` with
    `className="flex flex-col gap-6"`. Its first child, a `<div>` holding:
    - the existing `<h1>` style with `batch.data.name`;
    - a `<p>` with `className="text-sm text-muted-foreground"`: `#`, the `number`, ` · `, the
      style name or else the style code (`??`), ` · `, the `brewDate`.

    Its second child: `<BatchNumbers batch={batch.data} />`.

    **Why:** the batch's name is the page's heading (the a1-07 test looks for it); the line under
    it says which batch, which style and which day. The brew date is shown as the API sends it,
    for the time-zone reason in your `BatchList`. `??` picks the code only when the name is
    `null`.

    **11d. The checklist and the recipe.**

    **Do:** the third child: a `<div>` with `className="grid gap-6 lg:grid-cols-3"` holding
    `<BrewDayChecklist batchId={batch.data.id} steps={batch.data.steps} />`, then
    `<BatchRecipe items={batch.data.items} />`.

    **Why:** one column below 1024 px, in the order of the markup: the checklist, then the recipe
    below it (AC5). From 1024 px (`lg:`) three columns, of which the checklist takes two (10b), so
    the recipe sits beside it. `lg`, not `md`: at 768 px the menu takes 224 px of the screen, and
    two columns in the rest would squeeze the step titles. The checklist comes first in the
    markup because it is what you use on brew day, and a screen reader reads it first.
    `batch.data.id` is a number, the same value `useBatch` got, so the tick's invalidation hits
    this page's key (5d).

    **11e. Fix the test the new page breaks.**

    **Do:** run `npm test -- --run`. Then, in `batches.test.tsx`, in the test *creates a batch
    and opens its page*:
    - above the `describe`, a `const` typed `BatchDetail` (add it to the type import from
      `'@/features/batches/api'`) for batch 7, named `Weissbier`: the same number, style and
      brew date as `firstBatch`, status `'plan'`, made-up numbers for `og` to `srm`, `items`
      with four empty arrays, and `steps` an empty array;
    - in that test's `server.use(…)`, one more handler: `http.get` for `'/api/batches/:id'`
      answering `HttpResponse.json(…)` of that const.

    **Why:** the page now calls `GET /api/batches/7` after the create, and the test's fake API
    does not know that path. Measured before the fix: *[MSW] Error: intercepted a request
    without a matching request handler: • GET /api/batches/7*, and the test fails with
    *TestingLibraryElementError: Unable to find role="heading" and name "Weissbier"*, because the
    page stays on *Loading...*. `:id` in an MSW path matches any one segment, like in a route.
    The batch is kept small (no items, no steps): this test is about creating and opening, and
    the checklist gets its own tests in the test lesson.

    **Check yourself:** `npm test -- --run`: 15 passed; typecheck and lint pass. In the browser,
    with the API and `npm run dev` running, your trial batch's page shows its name, the line
    under it, the five numbers, *Brew day · 0/14* with the 14 steps, and the recipe: beside the
    checklist on a wide window, below it on a narrow one.

    **Commit:** `git add app/web/src/features/batches/BatchPage.tsx app/web/src/features/batches/batches.test.tsx`,
    message `Show the brew-day checklist on the batch page`.

12. **Check AC1 and AC2 in the browser.**

    **Do:** on your trial batch's page, tap the row *Heat strike water* (the text, not the box).
    Then reload the page. Then tap the row again.

    **Why:** the label makes the whole row the target (9c); the reload proves the time comes from
    the database, not from the screen.

    **Check yourself:** after the tap, the box is ticked, the time shows at the right of the row,
    and the heading says *Brew day · 1/14* (AC1). After the reload, the same. After the second
    tap, the time is gone and the heading says *0/14* (AC2). The browser console shows no React
    warning.

    No commit.

13. **Check AC3.**

    **Do:** open `/batches/999999` in the browser. Then, with a second trial batch
    (`Trial 2`, the curl from 2f), PATCH one of `Trial 1`'s step ids through `Trial 2`'s batch id
    (the curl from 3e).

    **Why:** both halves of AC3: an unknown batch on the page, a step of another batch at the
    API.

    **Check yourself:** the page says *Batch not found* inside the menu layout (measured, also
    for `/batches/abc`); the PATCH answers 404 with your detail.

    No commit.

14. **Check AC4: a failed tick.**

    **Do:** open `Trial 1`'s page, then stop the API (Ctrl+C in its terminal). Tap the row
    *Mash in*. Start the API again and tap it once more.

    **Why:** a stopped API is the failure you will actually meet: the PC asleep, the API not
    started. Vite's proxy answers 502 for it.

    **Check yourself:** measured: the box ticks for a moment, then shows unticked again, and
    *Saving the step failed: 502* shows in red under the row; the heading still says the old
    count; the rest of the page stays. After the restart, the second tap ticks it and the
    message is gone.

    No commit.

15. **Check AC5 at phone width.**

    **Do:** F12, the device toolbar (Ctrl+Shift+M), width 375, on `Trial 1`'s page. In the
    console:
    `document.documentElement.scrollWidth` and
    `Math.min(...[...document.querySelectorAll('label')].map(l => l.getBoundingClientRect().height))`.

    **Why:** the first number is wider than 375 when anything pushes the page sideways; the
    second is the lowest row, the smallest tap target.

    **Check yourself:** measured: `375` and `44`. The five numbers are in two rows (three, then
    two), the checklist fills the width, and *Recipe* comes after the last step. If the width is
    more than 375, find the wide element with the inspector: usually a missing `min-w-0`.

    No commit.

16. **Clean up, run every check and ask for a review** (say "review a1-09").

    **Do:**
    - delete the trial batches, in psql as `postgres` (`app/README.md`):
      `delete from app.batch where name like 'Trial%';`
    - in `app/web`: `npx shadcn@latest add checkbox --diff`;
    - in `app/`: `dotnet format --verify-no-changes`, `dotnet build -warnaserror`, `dotnet test`;
    - in `app/web`: `npm run lint`, `npm run typecheck`, `npm test -- --run`, `npm run build`,
      `npx prettier . --check`.

    **Why:** the trial batches would push your first real batch's number up; the `--diff` proves
    the generated file is unedited (a1-01's rule); the hook ran the checks at each commit, and
    running them once more on the finished branch is what the review starts from.

    **Check yourself:** `select count(*) from app.batch` is 0; the diff says *No changes.*; every
    check passes; the list below is all ticked.

    No commit.

## Files you will touch

- `app/api/Features/Batches/BatchEndpoints.cs`: `BatchStepResponse`, `BatchItemGroups`,
  `BatchDetailResponse`, `UpdateStepRequest`; `GetBatch`, `UpdateStep` and their helpers; the
  two routes.
- `app/api/Features/Batches/BatchStep.cs`: `DoneAt` gets a `set`.
- `app/web/src/components/ui/checkbox.tsx`: new, written by `shadcn add`, unedited.
- `app/web/src/features/batches/api.ts`: the batch types, `fetchBatch`, `useBatch`,
  `TickStepRequest`, `tickStep`, `useTickStep`.
- `app/web/src/features/batches/BatchNumbers.tsx`: new; OG, FG, ABV, IBU, SRM.
- `app/web/src/features/batches/BatchRecipe.tsx`: new; `ItemGroup` and the four groups.
- `app/web/src/features/batches/StepItem.tsx`: new; one step with its tick, time and error.
- `app/web/src/features/batches/BrewDayChecklist.tsx`: new; the count and the steps.
- `app/web/src/features/batches/BatchPage.tsx`: reads `useBatch`; not found, header, numbers,
  checklist and recipe.
- `app/web/src/features/batches/batches.test.tsx`: the batch handler the create test now needs.

## Before you ask for a review

- [ ] AC1: a tapped row shows its time and the count moves; a reload keeps both.
- [ ] AC2: tapping it again clears the time and the count goes back.
- [ ] AC3: `/batches/999999` shows *Batch not found*; a step through another batch's id is 404.
- [ ] AC4: with the API stopped, a tap shows *Saving the step failed: 502* and the box is
      unticked again; the page stays.
- [ ] AC5: at 375 px, `scrollWidth` is 375, the lowest row is at least 44 px, and the recipe is
      below the checklist.
- [ ] `curl` of a PATCH with `{}` leaves the step as it was.
- [ ] No `useState` holds the count or a step's ticked state
      (`grep -rn useState src/features/batches` shows only `NewBatchDialog`).
- [ ] Only `api.ts` mentions an `/api/...` path; no component calls `fetch`.
- [ ] The trial batches are deleted; `npx shadcn@latest add checkbox --diff` says *No changes.*
- [ ] `dotnet format --verify-no-changes`, `dotnet build -warnaserror`, `dotnet test`,
      `npm run lint`, `npm run typecheck`, `npm test -- --run`, `npm run build` and
      `npx prettier . --check` pass.
- [ ] Every step is committed: `git status` shows nothing of this ticket left uncommitted, and
      `git log --oneline main..` lists your step commits.
- [ ] Could a1-10 add `Actual` and `Note` to the PATCH by touching only `UpdateStepRequest`,
      `UpdateStep` and `BatchStepResponse`?
