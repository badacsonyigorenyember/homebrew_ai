# Lesson: a2-02 · Types generated from the API

## What you will build

Today the web app describes the API's answers twice: once in C# (the `…Response` records) and
once by hand in TypeScript (`HealthResponse` in `useHealth.ts`, the types at the top of
`features/batches/api.ts`). Nothing checks that the two agree. After this ticket the API writes a
description of itself, its **OpenAPI document**, every time it builds; one command turns that
document into TypeScript types; and every call the page makes goes through one typed client. A
renamed field on the API side then shows up as a red type check on the web side, not as a blank
spot on the page.

It is done when:

- **AC1** Renaming `status` in the health response and rebuilding makes `npm run typecheck` fail
  where the web app uses it (try it, then undo).
- **AC2** The generated file says at the top that it is generated, and nobody edits it by hand.
- **AC3** No `any` in the API client code.
- **AC4** The existing web tests still pass.

The ticket needs no new tests: the type check is the test, and the 22 web tests you already have
cover the behaviour. Step 10 checks the ACs by hand.

**How the pieces fit.**

```
C# records (HealthResponse, BatchDetailResponse, …) and the endpoints' Results<…> types
   │  dotnet build runs Program.cs once more, with a fake server, and asks it
   │  "which endpoints do you have, and what do they take and answer?"        steps 2, 3
   ▼
app/api/openapi/v1.json            the OpenAPI document, committed
   │  npm run gen:api  (openapi-typescript)                                   steps 4, 5
   ▼
app/web/src/lib/apiSchema.d.ts     interface paths { "/api/health": … }, components.schemas
   │  createClient<paths>(…)  (openapi-fetch)                                 step 6
   ▼
app/web/src/lib/apiClient.ts       apiClient: base URL + X-Api-Key, in one place
                                   dataOrThrow: "give me the data or throw"
   │
   ├─ features/health/useHealth.ts      fetchHealth                           step 7
   ├─ test/server.ts                    the fake /api/health, typed           step 8
   └─ features/batches/api.ts           the six batch calls + named aliases   step 9
```

Two tools from one project ([openapi-ts.dev](https://openapi-ts.dev/introduction)):
**openapi-typescript** is a command that reads the document and writes types; it adds nothing to
the page. **openapi-fetch** is a small library that the page does ship: a `fetch` wrapper whose
`GET`, `POST` and `PATCH` only accept paths that are in the document, and whose answers have the
document's types.

Measured 2026-12-07 with SDK 10.0.115, Node 26.13.0 and npm 11.20.0, in scratch copies of
`app/` and `db/` outside the repo: Claude built the design below there, and every output and error
message quoted in this lesson comes from that run.

| Thing | Value | Note |
|---|---|---|
| API tests today | 34 passed | still 34 after step 3 |
| Web tests today | 22 passed | still 22 after step 9 |
| `Microsoft.AspNetCore.OpenApi` | 10.0.14 | already in `HomebrewApp.csproj` |
| `dotnet add package Microsoft.Extensions.ApiDescription.Server` without `--version` | picks 11.0.0 | the .NET 11 line; step 2 pins 10.0.14 |
| `openapi-typescript` / `openapi-fetch` | 7.13.0 / 0.17.0 | the latest on npm |
| `apiSchema.d.ts` | 433 lines | for the API as it is today |
| Places that call `apiFetch` | 7 | `useHealth.ts` and six functions in `batches/api.ts` |

## Steps

1. **Check where you are.**

   **Do:** from the repo root, `git branch --show-current` and `git status`.

   **Why:** the work belongs on the ticket's branch, and a clean start keeps the review diff to
   this ticket.

   **Check yourself:** the branch is `a2-02-openapi-types`; `git status` shows nothing changed.

   No commit.

2. **Make the API write its OpenAPI document when it builds.**

   **Read first (about 10 minutes).**
   - [Generate OpenAPI documents, "Generate OpenAPI documents at build time"](https://learn.microsoft.com/aspnet/core/fundamentals/openapi/aspnetcore-openapi?view=aspnetcore-10.0#generate-openapi-documents-at-build-time):
     what the package does, then "Modify the output directory" and "Modify the output file name",
     then "Customize runtime behavior during build-time document generation" (the
     `GetDocument.Insider` example).
   - [Configuration in ASP.NET Core, "Memory Configuration Provider"](https://learn.microsoft.com/aspnet/core/fundamentals/configuration/?view=aspnetcore-10.0#memory-configuration-provider):
     the short `AddInMemoryCollection` example.

   **What OpenAPI is.** A JSON file in a fixed, language-neutral format that lists an API's paths,
   for each path the methods, and for each method what it takes (path parameters, body) and what
   it answers (per status code, a **schema**: the JSON's fields and their types). Your API
   already makes one: `AddOpenApi()` and `MapOpenApi()` in `Program.cs` serve it at
   `/openapi/v1.json` while the API runs in Development. That document is built from what the C#
   code says: the records, and the `Results<Ok<…>, ProblemHttpResult>` return types plus
   `.ProducesProblem(…)` on each endpoint. That is why a2-01 and the a1 tickets used typed
   results: they are what makes this ticket possible.

   2a. **Add the package that writes the document at build time.**

   **Do:** from `app/`, `dotnet add api package Microsoft.Extensions.ApiDescription.Server --version 10.0.14`.
   Then `dotnet build api`.

   **Why:** the served document only exists while the API runs. The web app's types have to come
   from a file that is in git, so that the page can be type-checked without starting the API.
   This package adds a step to `dotnet build`, after compiling: it starts `Program.cs` with a fake
   server that never listens, asks it for the document, and writes the document to disk. A fake
   server and not a static read of the code, because some of the document (endpoint filters,
   transformers) only exists once `Program.cs` has run. The version is pinned to 10.0.14, the
   same as `Microsoft.AspNetCore.OpenApi`, because without `--version` the command picks 11.0.0,
   which belongs to .NET 11.

   **See it fail (expected):** the build fails with
   *error : System.InvalidOperationException: Connection string 'ConnectionStrings:App' is not set. In development, store it in the API's user secrets; see app/README.md, "Run the API".*
   That is your own message from `Program.cs`. The document generator runs `Program.cs` without
   your user secrets (they are only read in the `Development` environment, and the generator does
   not run in it), so the first configuration check you wrote stops it. 2b fixes it.

   2b. **Give the document generator placeholder settings.**

   **Do:** in `Program.cs`, right after the line that creates `builder` and before the connection
   string is read, add an `if` whose condition is: the name of the entry assembly equals
   `"GetDocument.Insider"`. The entry assembly's name is
   `Assembly.GetEntryAssembly()?.GetName().Name` (`Assembly` is in `System.Reflection`; the `?.`
   is there because `GetEntryAssembly()` can return null). Inside the `if`, one call:
   `builder.Configuration.AddInMemoryCollection(…)` with a new `Dictionary<string, string?>` of
   two entries, `"ConnectionStrings:App"` → `"Host=unused"` and `"App:ApiKey"` → `"unused"`. Put
   a one-line comment above the `if` that says why it exists.

   **Why:** while the generator runs, the entry point of the process is the generator's own
   assembly, `GetDocument.Insider`, not your API; that is how `Program.cs` can tell the two runs
   apart. The generator only needs the endpoints and their types: it never opens a database
   connection and never receives a request, so any value passes. Adding placeholder values keeps
   the two checks you wrote untouched: when the API really runs, a missing connection string or
   key still stops it at once. The obvious alternative, skipping the checks while generating,
   leaves `apiKey` null further down, and the generator then fails one line later (measured:
   *System.ArgumentNullException: Value cannot be null. (Parameter 's')* from
   `ApiKeyFilter`'s constructor, which hashes the key). The in-memory collection is one more configuration source,
   like `appsettings.json` and user secrets; added last, it is read last and wins.

   **Check yourself:** `dotnet build api` succeeds, and `api/obj/HomebrewApp.json` exists (the
   default place and name).

   2c. **Write the document to `app/api/openapi/v1.json`.**

   **Do:** in `HomebrewApp.csproj`, in the existing `PropertyGroup`, two properties:
   `OpenApiDocumentsDirectory` with the value `openapi`, and `OpenApiGenerateDocumentsOptions`
   with the value `--file-name v1`. Build again.

   **Why:** `obj/` is ignored by git; the document has to be committed, so it moves to a folder
   of its own next to the project (the path is relative to the `.csproj`). `v1` is the name the
   document already has at `/openapi/v1.json`; the default file name would be the project's name.

   **Check yourself:** `dotnet build api` succeeds and `api/openapi/v1.json` exists. Open it:
   under `components` → `schemas` → `HealthResponse` you see `status` and `database`, both
   `"type": "string"`, both listed under `required`. Under `BatchStepResponse`, `id` is
   `"type": ["integer", "string"]` with a `pattern`. Step 3 is about that.

   **Watch out:** from now on every `dotnet build` (and every test run, since the test project
   builds the API) rewrites `v1.json`. It only changes when the API's shape changes, and then it
   belongs in the same commit as the C# change. The pre-commit hook builds the API after you
   staged your files, so a `v1.json` you forgot to stage stays changed in the working tree after
   the commit: check `git status` after committing an API change.

   **Commit:** `git add app/api/HomebrewApp.csproj app/api/Program.cs app/api/openapi/v1.json`,
   message `write the OpenAPI document at build time`.

3. **Make numbers plain numbers in the document.**

   **Read first (5 minutes):**
   [Include OpenAPI metadata, "Numeric types"](https://learn.microsoft.com/aspnet/core/fundamentals/openapi/include-metadata?view=aspnetcore-10.0#numeric-types):
   the two tables, and the sentence above each.

   **Do:** in `Program.cs`, among the other `builder.Services` calls, call
   `builder.Services.ConfigureHttpJsonOptions(…)` with a lambda that sets
   `options.SerializerOptions.NumberHandling` to `JsonNumberHandling.Strict`
   (`JsonNumberHandling` is in `System.Text.Json.Serialization`). Build.

   **Why:** ASP.NET Core's JSON settings for web apps accept numbers written as strings
   (`"5"` as well as `5`), and the OpenAPI document tells the truth about that: every C# `int`,
   `long` and `decimal` becomes `["integer", "string"]` or `["number", "string"]`. Turned into
   TypeScript, that is `number | string` on every id, every gravity, every amount, and
   `batch.og.toFixed(3)` in `BatchNumbers.tsx` would no longer type-check, because a string has
   no `toFixed`. Your page never sends a number as a string, so the API can stop accepting them.
   `ConfigureHttpJsonOptions` is the one place for the JSON settings of minimal APIs; the OpenAPI
   document reads the same settings
   ([Minimal API responses, "Configure JSON serialization options globally"](https://learn.microsoft.com/aspnet/core/fundamentals/minimal-apis/responses?view=aspnetcore-10.0#configure-json-serialization-options-globally)).

   **Check yourself:** `git diff app/api/openapi/v1.json` shows the `pattern` lines gone and
   `"type": "integer"` / `"type": "number"` in their place (`"type": ["null", "number"]` for the
   nullable ones). `dotnet test` from `app/`: 34 passed, as before.

   **Commit:** `git add app/api/Program.cs app/api/openapi/v1.json`, message
   `describe numbers as numbers in the OpenAPI document`.

4. **Install openapi-typescript and openapi-fetch.**

   **Do:** from `app/web`:
   - `npm pkg set 'overrides.openapi-typescript.typescript=$typescript'` (single quotes, so the
     shell leaves `$typescript` alone);
   - `npm install -D openapi-typescript`;
   - `npm install openapi-fetch`.

   **Why:**
   - `openapi-typescript` 7.13.0 says it works with TypeScript `^5.x` (a *peer dependency*: a
     package it expects you to have, not one it brings). You have `~6.0.3`, so a plain install
     stops with *npm error ERESOLVE unable to resolve dependency tree* and
     *Could not resolve dependency: peer typescript@"^5.x" from openapi-typescript@7.13.0*. The
     generator works with TypeScript 6 (measured: the same output, and `npm ci` passes). An
     **override** in `package.json` tells npm "for `openapi-typescript`, use the project's own
     `typescript`"; `$typescript` means "the version my `package.json` asks for", so the
     override follows when you upgrade TypeScript
     ([npm, package.json, "overrides"](https://docs.npmjs.com/cli/v11/configuring-npm/package-json#overrides)).
     Not `--legacy-peer-deps`: that flag would be needed again on every install, and `npm ci`
     on a fresh clone would fail without it.
   - `-D` (a dev dependency) for the generator, because only you run it; `openapi-fetch` is a
     normal dependency, because it runs in the page.

   **Check yourself:** `package.json` has the two packages and an `overrides` object;
   `npm ls openapi-typescript` shows 7.13.0 with no `invalid` and no `ERR`.

   **Commit:** `git add app/web/package.json app/web/package-lock.json`, message
   `add openapi-typescript and openapi-fetch`.

5. **Generate the types with `npm run gen:api`.**

   **Read first (5 minutes):**
   [openapi-typescript, CLI](https://openapi-ts.dev/cli): the first example and the flags table
   (find `--empty-objects-unknown`); then
   [Advanced, "Be specific in your schema"](https://openapi-ts.dev/advanced#be-specific-in-your-schema),
   the first table.

   **Do:**
   - a script in `package.json`, named `gen:api`, that runs `openapi-typescript` with three
     arguments: the input `../api/openapi/v1.json`, `-o src/lib/apiSchema.d.ts`, and the flag
     `--empty-objects-unknown`. (`npm pkg set scripts.gen:api="…"` writes it for you.)
   - one line in `app/web/.prettierignore`: `src/lib/apiSchema.d.ts`.
   - `npm run gen:api`.

   **Why:**
   - A script, so the command and its flags are written down once and are the same every time.
   - A `.d.ts` file holds only types, no code that runs (the openapi-fetch docs use the same
     ending). Nothing from it reaches the built page.
   - `--empty-objects-unknown`: the PATCH request's `actual` is a `Dictionary<string, JsonElement>`
     in C# (`JsonElement` so that the API can answer "Must be a number." itself). The document
     can only say "an object" about it, with no field types. openapi-typescript never writes
     `any`; for an object it knows nothing about, it writes `Record<string, never>`, "an object
     that may hold nothing", and your page's `{ og: 1.052 }` would not fit (step 9f). With the
     flag it writes `Record<string, unknown>`: any keys, values to be checked by whoever reads
     them.
   - Prettier would reformat the file (4-space indents, double quotes: measured, `prettier --check .`
     says *[warn] src/lib/apiSchema.d.ts*), and the next `gen:api` would undo it. A generated file
     is never formatted or edited by hand; it is regenerated.

   **Check yourself:** the command prints
   *🚀 ../api/openapi/v1.json → src/lib/apiSchema.d.ts* and a time. The file starts with the
   comment *This file was auto-generated by openapi-typescript. Do not make direct changes to the
   file.* (AC2). Find `HealthResponse: {`: two fields, `status: string;` and `database: string;`.
   Find `BatchStepResponse`: `note: null | string;`, `actual: { [key: string]: number; };`. Find
   `UpdateStepRequest`: `actual?: null | Record<string, unknown>;`. The file is not used yet, so
   `npm run typecheck`, `npm run lint` and `npx prettier --check .` all pass.

   **Commit:** `git add app/web/package.json app/web/.prettierignore app/web/src/lib/apiSchema.d.ts`,
   message `generate the API types`.

6. **Build the typed client and its "data or throw" helper**, in a new file
   `app/web/src/lib/apiClient.ts`. Nothing uses them yet; steps 7 and 9 do.

   **Read first (about 15 minutes).**
   - [openapi-fetch, Getting started](https://openapi-ts.dev/openapi-fetch/): "Basic usage" (the
     `createClient<paths>`, `GET`, `{ data, error }` example).
   - [openapi-fetch, API, "createClient"](https://openapi-ts.dev/openapi-fetch/api#createclient):
     the options table. `baseUrl`, and the last row: any `fetch` option, `headers` among them.
   - [TypeScript Handbook, Indexed Access Types](https://www.typescriptlang.org/docs/handbook/2/indexed-access-types.html):
     the first two examples, `Person["age"]`. Step 7 uses this construct.
   - Try in the [TypeScript Playground](https://www.typescriptlang.org/play): declare
     `type Box = { inner: { size: number } }`, then `type Size = Box['inner']['size']` and hover
     `Size`.

   6a. **The client.**

   **Do:** an exported constant `apiClient`, made by `createClient<paths>({ … })`. `createClient`
   is the default import of `openapi-fetch` (no curly braces). `paths` is a type import from
   `@/lib/apiSchema`. Two options:
   - `baseUrl`: `window.location.origin`;
   - `headers`: an object with one entry, `'X-Api-Key'` → `import.meta.env.VITE_API_KEY`.

   **Why:**
   - `createClient<paths>` is a generic call, like a C# `Create<T>()`: the type argument is the
     whole `paths` interface, and from it the client knows every path, method, parameter and
     answer. That is where the checking happens: `apiClient.GET('/api/helth')` is a type error.
   - `headers` here is the "one place" for the key: every request the client sends carries it,
     as `apiFetch` did.
   - `baseUrl`: openapi-fetch glues `baseUrl` and the path into a full URL and builds a `Request`
     from it. In the browser, `window.location.origin` is `http://localhost:5173`, so requests go
     through Vite's proxy exactly as today. An empty `baseUrl` would work in the browser, but not
     in the tests: they run in Node, where a `Request` needs a full URL (measured: *TypeError:
     Failed to parse URL from /api/health*). In jsdom, `window.location.origin` is a real origin,
     `http://localhost:3000`, and MSW matches the handlers' `/api/…` paths against it. When the
     page later talks to the API on the server (M8), the base URL changes here and nowhere else.

   **Check yourself:** `npm run typecheck` and `npm run lint` pass. Hover `apiClient` in the
   editor: `Client<paths, `…`>`.

   6b. **The helper `dataOrThrow`.**

   **Do:** below the client, an exported generic function
   `dataOrThrow<T>(result: { data?: T; response: Response }, failure: string): T`. Body, in
   words: if `result.data` is `undefined`, throw a new `Error` whose message is the `failure`
   text, a colon and a space, then `result.response.status` (a template literal, as in today's
   `readJson`); otherwise return `result.data`.

   **Why:** every call in the app does the same three things: send, check, return the data or
   throw with a readable message. Today that check is written in `useHealth.ts:11` and in
   `readJson` (`features/batches/api.ts:123`), and it works on a raw `Response`. openapi-fetch
   returns something else: an object `{ data, error, response }` where exactly one of `data` and
   `error` is set. So the check moves to one exported function, next to the client, used from two
   files. The places it replaces:

   | Place | What it replaces | When |
   |---|---|---|
   | `features/health/useHealth.ts:11` | the `if (!response.ok)` and `response.json()` in `fetchHealth` | step 7 |
   | `features/batches/api.ts:123` | `readJson`, deleted, and its six callers | step 9 |

   It checks `data`, not `error`, and that is on purpose. openapi-fetch reads the error body if
   there is one; an error answer with an empty body (the API key filter's 401 when the key is
   missing, a 204-style answer) gives `error: undefined` *and* `data: undefined` (read in
   openapi-fetch 0.17.0's source). "No data" is the one test that catches every failure.

   The parameter's type `{ data?: T; response: Response }` is written by you, not imported:
   it asks only for the two fields the helper reads, and every result of `GET`, `POST` and
   `PATCH` fits it, with `T` taken from that call's `data`. Hover a call in step 7 to see `T`
   filled in.

   **Watch out:** the tempting version is the docs' `if (error) throw …` with `response.status`
   in the message. For `/api/health`, the document lists no error answer at all, so TypeScript
   decides that the "error" branch can never happen and types everything in it as `never`
   (measured: *error TS2339: Property 'status' does not exist on type 'never'.*). At run time a
   401 or 500 still happens. Another reason to test `data`.

   **Check yourself:** `npm run typecheck` and `npm run lint` pass. `grep -n "any" src/lib/apiClient.ts`
   finds nothing (AC3).

   **Commit:** `git add app/web/src/lib/apiClient.ts`, message `add the typed API client`.

7. **Move `useHealth` to the client.**

   7a. **`fetchHealth` through `apiClient`.**

   **Do:** in `features/health/useHealth.ts`:
   - Replace the hand-written `type HealthResponse = { … }` with an exported alias:
     `export type HealthResponse` = the `HealthResponse` entry of the generated schemas. Written
     out: `components`, then `['schemas']`, then `['HealthResponse']` (the indexed access from
     6's reading list); `components` is a type import from `@/lib/apiSchema`.
   - `fetchHealth` keeps its signature (`async`, no parameters, `Promise<HealthResponse>`). Its
     body becomes one `return`: `dataOrThrow` called with the awaited `apiClient.GET('/api/health')`
     and the same failure text as today, `An error happened during health check`.
   - Remove the `apiFetch` import.

   **Why:** the name `HealthResponse` stays, so nothing else changes, but its shape now comes from
   the API. `export` because step 8 needs it. A type alias pointing into `components`, not a copy:
   a copy is the hand-written type you are deleting. The path `'/api/health'` is checked against
   `paths`: misspell it and the type check fails.

   **See it fail (expected):** `npm run typecheck` passes, but `npm test -- --run` fails the
   App test *shows "API ok" when the API answers* with
   *TestingLibraryElementError: Unable to find an element with the text: API ok.* 7b explains and
   fixes it.

   7b. **Start the fake API before the client is created.**

   **Do:** in `src/test/setup.ts`, the `server.listen({ onUnhandledFrame: 'error' })` call moves
   out of `beforeAll(…)` and becomes a plain statement at the top level of the file, in the same
   place. Remove the `beforeAll` import that is no longer used.

   **Why:** MSW intercepts requests by putting its own `fetch` in place of the global one when
   `listen()` runs. openapi-fetch takes the global `fetch` once, when `createClient` runs, and
   keeps it. `createClient` runs when `apiClient.ts` is first imported, which is when the test
   file's imports load, and that is *before* any `beforeAll`. So the client kept the real `fetch`,
   which tried `http://localhost:3000` for real (measured: *TypeError: fetch failed*). The
   openapi-fetch docs say the same: *"server.listen must be called before `createClient`"*
   ([openapi-fetch, Testing](https://openapi-ts.dev/openapi-fetch/testing)). Vitest runs the
   setup file before it imports a test file, so a top-level `listen` comes first. `afterEach`
   and `afterAll` stay as they are.

   **Check yourself:** `npm test -- --run`: 22 passed. Then the real thing: start the API
   (`dotnet run --project api` from `app/`) and `npm run dev`; the badge says `ok`. Stop the API:
   within a few seconds it says `down`. That proves the key still reaches the API: without it the
   API answers 401 and the badge would say `down` with the API running.

   **Commit:** `git add app/web/src/features/health/useHealth.ts app/web/src/test/setup.ts`,
   message `fetch the health check through the typed client`.

8. **Let the fake health answer follow the schema.**

   **Do:** in `src/test/server.ts`, give the `/api/health` handler three type arguments:
   `http.get<never, never, HealthResponse>('/api/health', …)`. `HealthResponse` is a type import
   from `@/features/health/useHealth`. Run `npm run typecheck`, then fix what it reports.

   **Why:** nothing in the page reads the `status` field of the health answer: `HealthBadge` shows
   the *query's* state (`pending`, `error`, `success`), which only depends on the API answering.
   The one place that writes that field is the fake API in the tests, and a fake that drifts from
   the real API makes tests pass against an API that does not exist. MSW's `http.get` takes three
   type arguments: the path parameters, the request body, and the response body; `never` says
   "this handler has none". With the third one set, the object you pass to `HttpResponse.json`
   must have the response's shape ([MSW, "Error responses", the type-safe example](https://mswjs.io/docs/http/mocking-responses/error-responses)).
   This is where AC1 shows (step 10).

   **See it fail (expected):** *error TS2345: Argument of type '{ status: string; }' is not
   assignable to parameter of type '{ status: string; database: string; }'. Property 'database'
   is missing in type '{ status: string; }' but required in type '{ status: string; database:
   string; }'.* The fake has been missing a field the real API sends. Add `database: 'ok'`.

   **Check yourself:** `npm run typecheck` passes; `npm test -- --run`: 22 passed.

   **Commit:** `git add app/web/src/test/server.ts`, message
   `type the fake health answer from the schema`.

9. **Move the batch calls to the client.** All in `features/batches/api.ts`, plus one change in
   `BatchList.tsx`. The hooks (`useBatches` … `useSaveStep`) do not change: they call the same
   functions with the same names.

   9a. **Point the type names at the schema.**

   **Do:** below the imports, a local alias `type Schemas = components['schemas'];`
   (`components` is a type import from `@/lib/apiSchema`). Then replace each hand-written type
   with an exported alias of the same name, `Schemas['…']`:

   | Name in the app | Schema |
   |---|---|
   | `BatchSummary` | `BatchSummaryResponse` |
   | `BrewableRecipe` | `BrewableRecipeResponse` |
   | `CreateBatchRequest` | `CreateBatchRequest` |
   | `CreatedBatch` | `BatchResponse` |
   | `ProblemDetails` | `HttpValidationProblemDetails` |
   | `PlannedValue` | `PlannedValue` |
   | `BatchStep` | `BatchStepResponse` |
   | `BatchItem` | `BatchItemResponse` |
   | `BatchItemGroups` | `BatchItemGroups` |
   | `BatchDetail` | `BatchDetailResponse` |

   Delete `BatchStatus`. Keep `ApiProblemError` (a class, not an API type), `TickStepRequest` and
   `SaveStepRequest` as they are.

   **Why:**
   - The names stay because nine files import them (components and both test files): they keep
     working, and the test fixtures (`firstBatch`, `Weissbier`, `mashIn`, …) are now checked
     against the API's shapes too.
   - `Schemas` is local (no `export`), a short name for this file only.
   - `ProblemDetails` points at the *validation* problem, the one with `errors`: the 400 answer
     has that shape, and the 404's plain `ProblemDetails` fits it too, because `errors` is
     optional. `NewBatchForm` reads `error.problem.errors`, so this keeps it working.
   - `TickStepRequest` and `SaveStepRequest` stay hand-written because they are not API shapes:
     they are what *your hooks* take, the `stepId` that goes into the URL plus the body.
   - `BatchStatus` goes because the API does not have it: in C#, `Status` is a `string`, and so
     the schema says `status: string`. The union was a promise the API never made.

   **See it fail (expected):** `npm run typecheck` reports one error, in `BatchList.tsx` line 1:
   *error TS2305: Module '"@/features/batches/api"' has no exported member 'BatchStatus'.*
   Everything else already fits the generated shapes. 9b fixes it.

   9b. **Let the status label cope with any string.**

   **Do:** in `BatchList.tsx`, remove `BatchStatus` from the import; `statusLabels` becomes a
   `Record<string, string>` with the same seven entries; both places that show the label show
   `statusLabels[batch.status]`, or, when that is `undefined`, the raw `batch.status` (the `??`
   operator, as in `recipe.styleName ?? recipe.styleCode` in `NewBatchForm.tsx`).

   **Why:** the API may send any string, so the lookup has to work for any string. The `??`
   fallback means a status the page does not know yet (a new one added in M3) shows up as its
   raw value instead of an empty cell. Making the API describe the seven values as an enum would
   mean a C# enum, mapped to the text column through EF Core: a change to the database mapping
   that this ticket does not ask for.

   **Check yourself:** `npm run typecheck` passes; `npm test -- --run`: 22 passed. The batch
   functions still use `apiFetch`; that is fine for one more sub-step.

   9c. **The two list calls.**

   **Do:** `fetchBatches` and `fetchBrewableRecipes` keep their signatures. Each body becomes one
   `return` of `dataOrThrow`, with the awaited `apiClient.GET(…)` for `'/api/batches'` and
   `'/api/recipes/brewable'`, and the same failure texts as today.

   **Why:** same pattern as `fetchHealth` in `useHealth.ts`. The explicit return types stay:
   they say what the function promises, and now the compiler checks that promise against the
   document.

   **Check yourself:** `npm run typecheck` passes; `npm test -- --run`: 22 passed.

   9d. **`createBatch`.**

   **Do:** signature unchanged. Body:
   - `const result =` the awaited `apiClient.POST('/api/batches', { body: request })`;
   - if `result.error` is not `undefined` *and* the answer's `Content-Type` header (read from
     `result.response.headers`) is `application/problem+json`, throw a new `ApiProblemError`
     with `result.error`;
   - otherwise return `dataOrThrow(result, 'Creating the batch failed')`.

   Remove the `Content-Type` request header and the `JSON.stringify`: the client does both.

   **Why:** the second argument of `POST` is an object; `body` in it is checked against the
   document's `CreateBatchRequest`. openapi-fetch turns it into JSON and sets the header itself.
   The two error cases are kept apart, as today: a problem-details answer becomes an
   `ApiProblemError`, so the form can put each message under its field; anything else, a 500 with
   a text body or a 401 with no body, becomes the plain `Error` from `dataOrThrow`. Keep the
   variable named `result` rather than destructuring `{ data, error, response }`: you pass the
   whole object to `dataOrThrow` at the end.

   **Check yourself:** `npm run typecheck` passes; `npm test -- --run`: 22 passed (the test
   *shows the API's message under the field it is about* covers the problem-details case).

   9e. **`fetchBatch`.**

   **Do:** signature unchanged. `const result =` the awaited
   `apiClient.GET('/api/batches/{id}', { params: { path: { id } } })`. If
   `result.response.status` is 404, return `null`; otherwise return
   `dataOrThrow(result, 'Loading the batch failed')`.

   **Why:** the path is written with the placeholder `{id}`, exactly as in the document, and the
   value goes in `params.path`; openapi-fetch puts it into the URL. That way `'/api/batches/{id}'`
   is a key of `paths` and is checked, which a template literal `` `/api/batches/${id}` `` could
   not be. `{ id }` is the shorthand for `{ id: id }`. 404 first, because "no such batch" is an
   answer the page shows (`BatchPage`'s *Batch not found*), not an error.

   **Check yourself:** `npm run typecheck` passes; `npm test -- --run`: 22 passed.

   9f. **`tickStep` and `saveStep`.**

   **Do:** signatures unchanged. Each returns `dataOrThrow` of the awaited
   `apiClient.PATCH('/api/batches/{id}/steps/{stepId}', { … })`, with
   `params: { path: { id: batchId, stepId: request.stepId } }` and a `body`: for `tickStep`
   `{ done: request.done }`, for `saveStep` `{ actual: request.actual, note: request.note }`.
   Same failure text as today for both.

   **Why:** two path parameters this time, both under `params.path`, named as in the path. The
   body is checked against `UpdateStepRequest`, which is why step 5 needed
   `--empty-objects-unknown`.

   **Watch out:** generated without that flag, `saveStep`'s body fails with *error TS2322: Type
   'Record<string, number>' is not assignable to type '{} & { [x: string]: undefined; }'.*
   (measured). If you see that, check the `gen:api` script, rerun it, and look at
   `UpdateStepRequest` in `apiSchema.d.ts` again.

   **Check yourself:** `npm run typecheck` passes; `npm test -- --run`: 22 passed.

   9g. **Remove what nothing uses any more.**

   **Do:** delete `readJson` and the `apiFetch` import from `features/batches/api.ts`, and delete
   the file `src/lib/apiFetch.ts`.

   **Why:** "change a thing together with everything it breaks": `readJson` is replaced by
   `dataOrThrow`, `apiFetch` by `apiClient`, and copies left behind would be the next person's
   question ("which one do I use?"). `grep -rn "apiFetch\|readJson" src` finding nothing shows
   no caller is left.

   **Check yourself:** the grep finds nothing; `npm run lint`, `npm run typecheck`,
   `npm test -- --run` (22 passed) and `npm run build` pass. With the API and `npm run dev`
   running: the batch list loads, a new batch can be created, its page opens, a step ticks and
   unticks, an actual value saves. Those are the five calls you just moved.

   **Commit:** `git add app/web/src/features/batches/api.ts app/web/src/features/batches/BatchList.tsx app/web/src/lib/apiFetch.ts`,
   message `fetch the batches through the typed client`. (Adding a deleted file's path stages
   its deletion.)

10. **Prove the ACs by hand.**

    **Do:**
    - **AC1.** In `app/api/Features/Health/HealthEndpoints.cs`, rename the record's `Status`
      parameter to `State`. From `app/`: `dotnet build api`; from `app/web`: `npm run gen:api`,
      then `npm run typecheck`. Measured (the line and column depend on your layout):
      *src/test/server.ts(7,25): error TS2353: Object literal may only specify known
      properties, and 'status' does not exist in type '{ state: string; database: string; }'.*
      Then undo all three files:
      `git restore app/api/Features/Health/HealthEndpoints.cs app/api/openapi/v1.json app/web/src/lib/apiSchema.d.ts`
      from the repo root, and `npm run typecheck` passes again.
    - **AC2.** The first lines of `apiSchema.d.ts` (step 5's check), and `.prettierignore`
      lists it.
    - **AC3.** `grep -n "any" src/lib/apiClient.ts src/features/batches/api.ts src/features/health/useHealth.ts`
      finds nothing.
    - **AC4.** `npm test -- --run`: 22 passed.

    **Why:** AC1 is the reason for the whole ticket: a change on the API side, made the way you
    would make it (C# first, then build, then generate), stops the web side at the type check.
    Undo it before anything is committed.

    No commit.

## Files you will touch

- `app/api/HomebrewApp.csproj`: the `Microsoft.Extensions.ApiDescription.Server` package, the
  output folder and file name.
- `app/api/Program.cs`: placeholder settings while the document is generated; strict number
  handling.
- `app/api/openapi/v1.json`: new, written by `dotnet build`, committed.
- `app/web/package.json`, `app/web/package-lock.json`: the two packages, the override, the
  `gen:api` script.
- `app/web/.prettierignore`: the generated file.
- `app/web/src/lib/apiSchema.d.ts`: new, written by `npm run gen:api`, committed, never edited.
- `app/web/src/lib/apiClient.ts`: new, `apiClient` and `dataOrThrow`.
- `app/web/src/lib/apiFetch.ts`: deleted.
- `app/web/src/features/health/useHealth.ts`: `HealthResponse` alias, `fetchHealth` on the client.
- `app/web/src/test/setup.ts`: `server.listen` at the top level.
- `app/web/src/test/server.ts`: the typed health handler.
- `app/web/src/features/batches/api.ts`: aliases, the six calls on the client, `readJson` gone.
- `app/web/src/features/batches/BatchList.tsx`: the status label for any string.

## Before you ask for a review

- [ ] AC1 to AC4 checked as in step 10, and the AC1 rename undone (`git status` shows no change
      in `HealthEndpoints.cs`, `v1.json` or `apiSchema.d.ts`).
- [ ] From `app/`: `dotnet build` and `dotnet test` pass (34).
- [ ] From `app/web`: `npm run lint`, `npm run typecheck`, `npm test -- --run` (22) and
      `npm run build` pass; `npm run gen:api` leaves `git status` clean (the committed types
      match the committed document).
- [ ] The page works against the real API: badge `ok`, list, new batch, tick, save.
- [ ] Ask yourself: is there any type left in the web app that describes what the API sends,
      written by hand? Is any call to the API not going through `apiClient`?
- [ ] Every step is committed: `git status` shows nothing of this ticket left uncommitted.
