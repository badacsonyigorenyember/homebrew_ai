This folder will hold the desktop and mobile app for the homebrew assistant.
Currently, I'm using Ubuntu 26.04 as operating system and all the tools are installed to that.

## Toolchain

| Tool                       | Version  | Install command                                                                                                                                                                                  | Version command          |
|----------------------------|----------|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|--------------------------|
| .NET SDK                   | 10.0.114 | `sudo apt-get install -y dotnet-sdk-10.0`                                                                                                                                                        | `dotnet --list-sdks`     |
| nvm                        | 0.40.3   | `curl -o- https://raw.githubusercontent.com/nvm-sh/nvm/v0.40.3/install.sh \| bash`                                                                                                              | `nvm --version`          |
| Node.js                    | 26.13.0  | `nvm install 26.13.0` <br> `nvm alias default 26`                                                                                                                                                | `node -v`                |
| npm                        | 11.20.0  | comes with Node.js                                                                                                                                                                               | `npm -v`                 |
| typescript                 | 7.0.2    | `npm install -g typescript`                                                                                                                                                                      | `npm ls -g --depth=0`    |
| typescript-language-server | 6.0.3    | `npm install -g typescript-language-server`                                                                                                                                                      | `npm ls -g --depth=0`    |
| csharp-ls                  | 0.28.0   | `dotnet tool install --global csharp-ls`                                                                                                                                                         | `csharp-ls --version`    |
| IDE (Rider)                | 2026.2.4 | install tar from [website](https://www.jetbrains.com/rider/download/?section=linux) <br> `sudo tar -xzf jetbrains-rider-*.tar.gz -C /opt/` <br> start: `"/opt/JetBrains Rider-2026.2.4/bin/rider.sh"` | Help > About             |

## Run the API

Once per machine, give the API its database connection string. The API reads Postgres as the
role `app_api`; how that role and its password are set up is in
[`docs/OPERATIONS.md`](../docs/OPERATIONS.md) §4. The connection string goes into the API's
user secrets, a file in your home folder that is never committed. From the `app/` folder, in
the terminal where `APP_API_PASSWORD` holds the role's password:

```bash
dotnet user-secrets set --project api "ConnectionStrings:App" "Host=localhost;Port=5432;Database=postgres;Username=app_api.<POOLER_TENANT_ID>;Password=$APP_API_PASSWORD"
```

Replace `<POOLER_TENANT_ID>` with the value from the repo root's `.env`
(`grep ^POOLER_TENANT_ID= .env`). `dotnet user-secrets list --project api` shows the stored
value. Without this key the API stops at start-up with an `InvalidOperationException`. The tests
don't need it ([Run the API tests](#run-the-api-tests)).

Also once per machine, give the API its key. Every request under `/api` must carry it in an
`X-Api-Key` header, and the web page and the `.http` file send it from their own ignored files
(below). Make a random one and store it, from the `app/` folder, in one terminal:

```bash
API_KEY=$(openssl rand -hex 32)
```

```bash
dotnet user-secrets set --project api "App:ApiKey" "$API_KEY"
```

```bash
printf 'VITE_API_KEY=%s\n' "$API_KEY" > web/.env.local
```

The last line gives the web page the same key ([Run the web app](#run-the-web-app)). In a new
terminal, get the key back with
`API_KEY=$(dotnet user-secrets list --project api | sed -n 's/^App:ApiKey = //p')`. Without
`App:ApiKey`, or with a blank one, the API stops at start-up with
`The API key 'App:ApiKey' is not set.` To change the key, run the three lines again and update
`api/http-client.private.env.json` (below).

Then, from the `app/` folder:

```bash
dotnet run --project api
```

It uses the `http` profile in `api/Properties/launchSettings.json`: it listens on
`http://localhost:5080` and runs in the `Development` environment. Wait for
`Now listening on: http://localhost:5080` in the output.

Every `/api` request below needs the header `X-Api-Key: <your key>`. Without it, or with a wrong
key, the API answers `401` as problem details (`application/problem+json`, title
`Missing or wrong API key`). The check is an endpoint filter on the `/api` route group
(`api/Security/ApiKeyFilter.cs`), so every endpoint mapped into the group in `api/Program.cs`
gets it; the OpenAPI document is outside the group and needs no key.

| What                                | URL                                                                                                                                         |
|-------------------------------------|---------------------------------------------------------------------------------------------------------------------------------------------|
| Health check                        | `http://localhost:5080/api/health` (answers `{"status":"ok","database":"ok"}`; `"database":"down"` when the API cannot connect to Postgres) |
| OpenAPI document (Development only) | `http://localhost:5080/openapi/v1.json`                                                                                                     |
| Recipes that can be brewed          | `GET http://localhost:5080/api/recipes/brewable`: the recipes with a saved process, newest first                                            |
| Batches                             | `GET http://localhost:5080/api/batches`: every batch, latest brew date first                                                                |
| New batch                           | `POST http://localhost:5080/api/batches` with `{"recipeId": …, "name": "…", "brewDate": "yyyy-mm-dd"}`: copies the recipe into a batch with its brew-day steps |
| One batch                           | `GET http://localhost:5080/api/batches/{id}`: the batch with its numbers, its items grouped as `fermentables`, `hops`, `yeast` and `extras`, and its brew-day steps in order, each with its `planned` and `actual` values, `note` and `doneAt`. `measuredOG` is the `og` actual value of the Measure OG step, `null` until it has one |
| Update a step                       | `PATCH http://localhost:5080/api/batches/{id}/steps/{stepId}` with any of `done`, `actual` and `note`; answers the step. `{"done": true}` sets the step's `doneAt` to now (UTC), `{"done": false}` clears it. `{"actual": {"temp_c": 67, "minutes": 60}}` replaces the step's actual values with the ones sent (`{}` clears them); each key must be one of the step's planned keys. `{"note": "…"}` saves the note; a blank note is saved as `null`. A field that is left out stays as it is |

Errors come back as problem details (`application/problem+json`): 400 with a message per field
when `recipeId`, `name` or `brewDate` is missing, 400 for a recipe without a process or without an
OG, 400 when the process lacks a key the steps need (the message names the key and the object it
belongs in, for example `'strike_l'` at `$.mash.volumes`), 404 for an unknown recipe. Reading a
batch: 404 for an unknown id (`There is no batch with id: …`); an id that is not a number is a
404 with no body, because no route matches. Updating a step: 404 for an unknown batch or step, or a
step of another batch (`Batch 15 has no step with id: …`), 400 when `done` is not `true` or
`false`, 415 without `Content-Type: application/json`. An `actual` key the step does not plan, or
a value that is not a JSON number (`"67"` in quotes included), is a 400 with a message per key,
under `Actual.<key>`: `The step has no planned value 'bogus'.` or `Must be a number.`; nothing is
saved then.

The tick time comes from the `TimeProvider` registered in `api/Program.cs` (`TimeProvider.System`,
the real clock), not from `DateTime.UtcNow`, so the tests can fix it
([Run the API tests](#run-the-api-tests)).

The brew-day steps are saved as `app.batch_step` rows, phase `brew_day`, dated the brew date, in
order from strike water salts to pitching the yeast. Each row's `planned` holds the values copied
from the process (`[{"key": "strike_l", "label": "Strike water", "value": 11.1, "unit": "L"}, …]`)
and its `source` names where they came from (`mash.volumes.strike_l`, `boil.additions[0]`, or
`chill` and `og` for the two steps that copy nothing from the process).

Check it from a second terminal with `curl -H "X-Api-Key: $API_KEY" http://localhost:5080/api/health`,
or open `api/HomebrewApp.http` in Rider and run its requests. Stop the API with Ctrl+C.

The `.http` file sends `X-Api-Key: {{ApiKey}}`. Rider reads `ApiKey` from
`api/http-client.private.env.json`, which `.gitignore` keeps out of git: a JSON object with one
environment, `"dev"`, holding `"ApiKey"` and your key. Create it once per machine, then pick `dev`
in the **Run with** list at the top of the `.http` file.

**CORS.** A browser page from another origin may call the API only if its origin is in
`App:AllowedOrigins` in `api/appsettings.json`: today `tauri://localhost` and
`http://tauri.localhost`, the origins of the Tauri app (M8). The policy allows the
`Content-Type` and `X-Api-Key` headers and any method. A preflight from another origin is
answered `204` without `Access-Control-Allow-Origin`, so the browser stops there. The web page in
development needs no entry, because it reaches the API through Vite's proxy
([Run the web app](#run-the-web-app)). To check a preflight by hand:
`curl -i -X OPTIONS -H 'Origin: tauri://localhost' -H 'Access-Control-Request-Method: POST' -H 'Access-Control-Request-Headers: content-type,x-api-key' http://localhost:5080/api/batches`
answers with `Access-Control-Allow-Origin: tauri://localhost`.

On a server, the same settings come from environment variables, with `__` for each `:`:
`App__ApiKey`, and `App__AllowedOrigins__0`, `App__AllowedOrigins__1`, … for the origins.

The `.http` file's "Create a batch" request writes a real batch to your stack's database, and
the next batch number is the highest so far plus one. Delete trial batches afterwards, in psql as
`postgres` (`docker exec -it supabase-db psql -U postgres -d postgres`):
`delete from app.batch where name like 'Trial%';` (their items and steps go with them).

`dotnet run` doesn't reload code changes; stop and start it again, or use
`dotnet watch --project api`, which restarts on save.

## Run the API tests

Docker must be running. From the `app/` folder:

```bash
dotnet test HomebrewApp.slnx
```

The tests never touch your stack's database. Each run starts its own throwaway Postgres container
from `supabase/postgres:15.8.1.085`, the image the stack already uses, so nothing new is
downloaded. It applies `db/010_ref_schema.sql`, `db/015_app.sql`, `db/060_app_api_role.sql` and
`db/061_app_batch.sql`, then `api.Tests/TestData/seed.sql` (two recipes copied from the stack's
recipe 1155, one with its saved process from `recipe-1155-process.json`). The API under test
connects as `app_api` with a made-up password, so the user secret above is not needed. The container is removed at the end of
the run; `docker ps -a --filter label=org.testcontainers=true` lists nothing a few seconds later.
The list of SQL files, with why each is needed, is in `api.Tests/ApiFactory.cs`.
`BrewDayStepsTests` checks the step generator directly against `recipe-1155-process.json` and
uses no container.

`ApiFactory` also replaces the API's clock: its `Clock`, a `FakeTimeProvider` from the
`Microsoft.Extensions.TimeProvider.Testing` package, stands still at 2026-12-05 14:00:00 UTC, so
a test that ticks a step knows the exact time to expect (`factory.Clock.GetUtcNow()`). All API
tests share it, and none moves it.

The API under test gets a made-up key, `ApiFactory.TestApiKey`, and every client from
`factory.CreateClient()` sends it (`ConfigureClient` in `ApiFactory`), so tests of other features
never think about it. `factory.CreateClientWithoutApiKey()` gives a client without the header,
for the key tests and for CORS preflights, which browsers send without custom headers. The key
and CORS tests are in `api.Tests/Security/`; the CORS tests read the real
`api/appsettings.json`. `response.AssertProblem(HttpStatusCode.…)`
(`api.Tests/HttpResponseMessageExtensions.cs`) checks a status and `application/problem+json`
together.

## Checks before every commit

The pre-commit hook (`web/.husky/pre-commit`, installed by `npm ci` in `app/web`) runs the API's
checks first, then the web app's, and refuses the commit at the first one that fails. It runs only
the side the commit touches, decided from the staged paths: the API checks for `api/`,
`api.Tests/`, `HomebrewApp.slnx` and the repo's `db/` (the API tests load those SQL files), the web
checks for `web/`, both for `.editorconfig`, and none for a commit of docs only:

| Check                                                | What it does                                                                                                                         | To fix                                                                                          |
|------------------------------------------------------|--------------------------------------------------------------------------------------------------------------------------------------|-------------------------------------------------------------------------------------------------|
| `dotnet format HomebrewApp.slnx`                     | rewrites the C# code to match `.editorconfig` (whitespace, final newlines, the style rules set to `warning` or `error`), then stages the `.cs` files you had staged again, so the fixes go into the commit | nothing to fix; look at the diff after the commit. A file you staged only in part (`git add -p`) goes in whole. Files you did not stage are fixed but stay unstaged |
| `dotnet build HomebrewApp.slnx -warnaserror`         | builds both projects; a warning counts as an error (the zero-warnings rule)                                                          | fix the warning                                                                                 |
| `dotnet test HomebrewApp.slnx --no-build`            | runs the API tests on that build, against a throwaway database container                                                             | start Docker if it is stopped; otherwise fix the test or the code                               |
| the npm checks                                       | see [Run the web app](#run-the-web-app)                                                                                              | `npm run cleanup` in `app/web`                                                                  |

Which side runs is decided by the staged paths, but the checks themselves run on the files in the
working folder, not only on what is staged. `dotnet format` doesn't know Rider's own
`resharper_…` settings (such as attributes on their own line); Rider's **Code | Reformat Code**
applies those.

## Run the web app

From the `app/web/` folder, once after cloning or after `package-lock.json` changes:

```bash
npm ci
```

Then start the dev server:

```bash
npm run dev
```

It serves the page at `http://localhost:5173` and updates it on save. Stop it with Ctrl+C.

The page sends the API key from `web/.env.local` (a line `VITE_API_KEY=<your key>`; made in
[Run the API](#run-the-api)). Vite reads that file when the dev server starts, so restart
`npm run dev` after creating or changing it. Git ignores it (`*.local` in `web/.gitignore`).
Every request to the API goes through `apiClient` (`web/src/lib/apiClient.ts`), which adds the
`X-Api-Key` header and the page's own origin as the base URL; `web/src/vite-env.d.ts` declares
`VITE_API_KEY`, and a misspelled name is a type error. The client is typed from the API's
OpenAPI document ([Generated API types](#generated-api-types)). With a missing or wrong key the API answers 401 and the badge shows "API down". The
value is not hidden from the page's users: `npm run build` writes it into the JavaScript in
`dist/assets/`. That is fine for a page that runs only on your own machines; the settings page
(a2-05) replaces this file.

The page asks the API for its health, so start the API too ([Run the API](#run-the-api)); the
order doesn't matter. The dev server forwards every request whose path starts with `/api` to the
API at `http://localhost:5080`, so the page only ever talks to its own address. That address is
set in one place: `server.proxy` in `web/vite.config.ts` (`npm run preview` uses the same
proxy). While the API is stopped, the badge shows "API down" and the dev server's terminal
prints `http proxy error: /api/health` with `ECONNREFUSED`.

`/batches` lists the batches from `GET /api/batches`: a table from 768 px wide, cards below
that. Its **New Batch** button opens a dialog (full screen below 640 px) that picks a recipe from
`GET /api/recipes/brewable`, creates the batch with `POST /api/batches`, and opens
the new batch's page. A batch created there is as real as one from the `.http` file; delete trial
batches the same way ([Run the API](#run-the-api)).

`/batches/<id>` reads the batch from `GET /api/batches/{id}`: its name, number, style and brew
date, the OG, Measured OG, FG, ABV, IBU and SRM, the brew-day checklist ("Brew day · 3/14") and
the recipe, beside the checklist from 1024 px wide and below it on narrower screens. Ticking a
step's box sends the `PATCH`, then shows the time it was ticked; if saving fails, the row shows
"Saving the step failed: <status>" and the box goes back. Tapping the rest of a step's row opens
it for editing: a number field per planned value, starting at the saved actual or else the
planned value, and a note. Enter or **Save** sends `actual` and `note` and closes it; Escape or
**Cancel** closes it without saving, and the fields start again from the saved values next time.
A step whose actual value differs from its planned one shows "differs from plan", and its note
shows under it. An unknown batch shows "Batch not found".

| Script | What it does |
|---|---|
| `npm run dev` | dev server with hot reload; does not check types |
| `npm run build` | type-checks, then writes the optimised app to `dist/` |
| `npm run preview` | serves the built `dist/` to look at it |
| `npm run lint` | ESLint over the project |
| `npm run typecheck` | the TypeScript type check on its own, no output files |
| `npm run format` | Prettier rewrites every file in its layout |
| `npm test` | Vitest in watch mode: runs the tests, then again on every save; quit with `q` |
| `npm test -- --run` | runs the tests once and exits (what the review and ship checks use) |
| `npm run cleanup` | lint, typecheck, tests once, build, then format; stops at the first that fails |
| `npm run gen:api` | writes the API types `src/lib/apiSchema.d.ts` from `../api/openapi/v1.json` ([Generated API types](#generated-api-types)) |

The project pins TypeScript `~6.0.3` in `package.json`, not the global 7.0.2 from the Toolchain
table: `typescript-eslint` 8.72 supports TypeScript below 6.1 only. Scripts and `npx tsc` use the
project's version; a bare `tsc` in the terminal uses the global one. `openapi-typescript` 7.13.0
asks for TypeScript `^5.x`, so `npm ci` would refuse the install (`ERESOLVE`); the `overrides`
entry in `package.json` gives it the project's TypeScript instead.

Tests sit next to the component they test (`StatusBadge.test.tsx` beside `StatusBadge.tsx`).
They run in jsdom, a browser page simulated inside Node, so no browser is needed;
`src/test/setup.ts` loads the jest-dom matchers and clears the page after each test.

No test talks to the real API. MSW answers every request in Node. `setup.ts` starts it as soon as
the file loads, not in `beforeAll`: `apiClient` keeps the `fetch` it finds when it is created, so
MSW has to be in place before that. `src/test/server.ts` holds the default answers (health `ok`,
typed from the schema, and an empty batch list); a request nothing answers fails, and MSW
prints `[MSW] Error: intercepted a request without a matching request handler`. A test that needs
other data adds handlers with `server.use(…)`; `setup.ts` removes them after the test.
`src/test/renderApp.tsx` draws the whole app, with its query client and an in-memory router, at
the path it is given; the batch list and form tests are in
`src/features/batches/batches.test.tsx`, the batch page's in `src/features/batches/batchPage.test.tsx`.

## Generated API types

The web app's types for the API are not written by hand; they come from the API's OpenAPI
document, so a change on one side breaks the type check on the other.

1. Every `dotnet build` of the API writes the document to `api/openapi/v1.json` (the
   `Microsoft.Extensions.ApiDescription.Server` package; the folder and file name are set in
   `api/HomebrewApp.csproj`). The build prints `Writing document named 'v1' to …`. To write it, the
   build starts the API without a server and without your user secrets; the block at the top of
   `api/Program.cs` gives it placeholder `ConnectionStrings:App` and `App:ApiKey` values for that
   run only. The API's JSON numbers are strict (`api/Program.cs`), so the document describes
   numbers as numbers, not as number-or-string.
2. `npm run gen:api` in `app/web` turns that file into `web/src/lib/apiSchema.d.ts`
   (`openapi-typescript`). The file says at the top that it is generated: never edit it by hand.
   Prettier skips it (`web/.prettierignore`).
3. `web/src/lib/apiClient.ts` is the one client (`openapi-fetch`, typed with that file): paths,
   parameters and bodies are checked against the document, and every answer is typed.
   `dataOrThrow` gives a call's data or throws `<failure text>: <status>`. The feature files name
   the shapes they use from the schema (`features/batches/api.ts`, `features/health/useHealth.ts`).

Both generated files are committed. After changing an endpoint or a response in the API:

```bash
dotnet build HomebrewApp.slnx
```

then, from `app/web`:

```bash
npm run gen:api
```

```bash
npm run typecheck
```

The type check then shows every place in the web app (and in the fake API in
`web/src/test/server.ts`) that no longer fits. Commit `v1.json` and `apiSchema.d.ts` with the
change.
