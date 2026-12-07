# Lesson: a2-01 · API key and CORS

## What you will build

Today anyone who can reach port 5080 can read and change your batches. After this ticket every
`/api` request must carry a secret key in an `X-Api-Key` header, or the API answers 401 as
problem details. The page sends the key on every request, from a local env file that git never
sees. And the API tells browsers which other origins may call it: only the Tauri shell's, which
comes in M8.

It is done when:

- **AC1** No key → 401 problem details; wrong key → 401; right key → 200.
- **AC2** No real key in any committed file (`git grep` for it finds nothing).
- **AC3** A CORS preflight from an allowed origin passes; from another origin it is refused.
- **AC4** The page still shows `ok` with the API running, and the brew-day pages (a1-07 to
  a1-10) still work.

The ACs are proven by tests written after the review (`test-lesson.md`); in this lesson you
check them by hand, in step 10.

**How the pieces fit.**

```
app/web/.env.local   VITE_API_KEY=<key>   (ignored by git)                         step 2
   │ Vite puts the value into the page's code
   ▼
apiFetch(path, init)  adds  X-Api-Key: <key>  to every request                     steps 3, 4
   │ useHealth, useBatches, useBatch, … all call it
   ▼
Vite dev server  /api/* ──proxy──►  API on :5080
                                    │
                                    ├─ CORS middleware (UseCors)                   step 9
                                    │    answers browser preflights (OPTIONS) itself,
                                    │    with Access-Control-Allow-Origin only for
                                    │    App:AllowedOrigins (appsettings.json)
                                    │
                                    └─ group /api ── ApiKeyFilter                  steps 5 to 8
                                         X-Api-Key equals App:ApiKey (user secrets)?
                                           no  → 401 application/problem+json
                                           yes → the endpoint (health, recipes, batches)
```

Two different guards, for two different callers. The **API key** stops every caller that does
not know it: curl, a script, another machine on the LAN. **CORS** only matters to browsers: it
is the API telling a browser whether a page from *another* origin may read its answers. The page
you use today is served by Vite on `http://localhost:5173` and reaches the API through Vite's
proxy, so for the browser it only ever talks to its own origin and CORS never comes into play.
The Tauri app in M8 loads its page from its own origin and calls the API directly; that is what
the CORS list is for.

Measured 2026-12-06 with SDK 10.0.115 and your Node 26.13.0, in a scratch copy of `app/`
(outside the repo): Claude built the design below there, and every output and error message
quoted in this lesson comes from that run. The scratch API ran on port 5090 with a made-up key,
against your stack, only for GETs.

| Thing | Value | Note |
|---|---|---|
| API tests today | 29 passed | 7 of them use no HTTP client (database and step-generator tests) |
| Web tests today | 22 passed | |
| `fetch(` calls in the web app | 7 | step 4 lists them |
| Requests in `api/HomebrewApp.http` | 7 | step 7 |
| Tauri's page origin | `tauri://localhost` on Linux (and macOS), `http://tauri.localhost` on Windows and Android | [Tauri config, `useHttpsScheme`](https://tauri.app/reference/config/#usehttpsscheme) |

What the API answers once steps 5 to 9 are built (measured with curl; shortened):

- `GET /api/health` without the header, or with a wrong key: `HTTP/1.1 401 Unauthorized`,
  `Content-Type: application/problem+json`,
  `{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.2","title":"Missing or wrong API key","status":401,"detail":"Send the API key in the X-Api-Key header.","traceId":"…"}`.
- with the right key: `200 OK`, `{"status":"ok","database":"ok"}`.
- a preflight from `tauri://localhost`: `204 No Content` with
  `Access-Control-Allow-Origin: tauri://localhost`, `Access-Control-Allow-Headers: Content-Type,X-Api-Key`,
  `Access-Control-Allow-Methods: POST`.
- the same preflight from `http://evil.example`: `204 No Content` and no `Access-Control-…`
  header at all.
- `/openapi/v1.json` without a key: 200 (it is not under `/api`); `/api/nothing` without a key:
  404 (no endpoint matched, so the filter never ran).

## Steps

1. **Check where you are.**

   **Do:** from the repo root, `git branch --show-current` and `git status`.

   **Why:** the work belongs on the ticket's branch, and a clean start keeps the review diff to
   this ticket.

   **Check yourself:** the branch is `a2-01-api-key-and-cors`; `git status` shows nothing
   changed.

   No commit.

2. **Make a key and store it where the API and the page read it.**

   **Do:** in one terminal, from the `app/` folder:
   - `API_KEY=$(openssl rand -hex 32)` makes a random key and keeps it in a shell variable;
   - `dotnet user-secrets set --project api "App:ApiKey" "$API_KEY"` gives it to the API;
   - `printf 'VITE_API_KEY=%s\n' "$API_KEY" > web/.env.local` gives it to the page.

   **Why:** the key is a secret, so it lives only in files outside git.
   - **User secrets** you already use for `ConnectionStrings:App` (`app/README.md`, "Run the
     API"): a JSON file in your home folder that the API reads in the `Development` environment.
     The colon in `App:ApiKey` is how .NET configuration names a key inside a section: section
     `App`, key `ApiKey`. On the server in M8 the same key comes from an environment variable,
     written `App__ApiKey` (a double underscore stands for the colon), and the code does not
     change ([Configuration, environment variables](https://learn.microsoft.com/aspnet/core/fundamentals/configuration/#non-prefixed-environment-variables);
     [Safe storage of app secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets)).
   - **`.env.local`** is Vite's file for values that belong to one machine. Vite reads it on
     every start; only names that begin with `VITE_` reach the page's code, so a plain
     `API_KEY=` line would be invisible there
     ([Vite, Env Variables and Modes, ".env Files"](https://vite.dev/guide/env-and-mode#env-files)).
     `app/web/.gitignore` already ignores `*.local`, so git never sees it.
   - **`-hex 32`**: 32 random bytes written as 64 characters `0-9a-f`. That is far too many to
     guess, and the characters need no quoting in a header, a JSON file, an env file or a shell.

   **Watch out:** a value that reaches the page is *not* hidden from whoever has the page: Vite
   writes it into the built JavaScript (measured: after `npm run build` the key is in plain text in
   the one `.js` file under `dist/assets/`). That is accepted here, because the page only runs on your own
   machines (C1, C2), and a2-05's settings page replaces this file. Never put a secret the page
   does not need behind a `VITE_` name.

   **Check yourself:** `dotnet user-secrets list --project api` shows `App:ApiKey = …` beside
   your connection string. `git status` shows nothing: `.env.local` is ignored. Keep this terminal
   open; steps 7, 8 and 10 use `$API_KEY` again. In a new terminal, get it back with
   `API_KEY=$(dotnet user-secrets list --project api | sed -n 's/^App:ApiKey = //p')`.

   No commit.

3. **Tell TypeScript about `VITE_API_KEY`**, in a new file `app/web/src/vite-env.d.ts`.

   **Read first (about 10 minutes).**
   - [Vite, Env Variables and Modes, "IntelliSense for TypeScript"](https://vite.dev/guide/env-and-mode#intellisense-for-typescript):
     the `vite-env.d.ts` example, and the comment about `strictImportMetaEnv`.
   - [TypeScript, Declaration Merging, "Merging Interfaces"](https://www.typescriptlang.org/docs/handbook/declaration-merging.html#merging-interfaces):
     the first example (two `Box` interfaces).

   **3a. The variable's type.**

   **Do:** in the new file, an `interface` named `ImportMetaEnv` with one member: `VITE_API_KEY`,
   marked `readonly`, of type `string`. No `import` line in this file.

   **Why:** in code, `import.meta.env` is the object Vite fills from the env files. Its type,
   `ImportMetaEnv`, comes from `vite/client` (listed under `types` in `tsconfig.app.json`), and it
   knows only Vite's own names. A `.d.ts` file holds types and no code. Writing an interface with
   the same name *adds* your member to Vite's interface: TypeScript merges two interface
   declarations of one name into one. `readonly` because the page cannot change an env value. The
   file must have no `import`: an import turns it into a module, and its interface then is a new,
   separate one instead of an addition to the global one.

   **3b. Make unknown names an error.**

   **Do:** above it, an `interface` named `ViteTypeOptions` with one member, `strictImportMetaEnv`,
   of type `unknown`.

   **Why:** without it, Vite's `ImportMetaEnv` lets any name through as `any`, so a typo such as
   `VITE_API_KY` type-checks and sends the header `undefined`. With this switch only the names you
   declared exist (the Vite page above calls it the strict mode). Step 4 shows the error it gives.

   **Check yourself:** `npm run typecheck` in `app/web` passes. Nothing uses the type yet.

   **Commit:** `git add app/web/src/vite-env.d.ts`, message `type the VITE_API_KEY env variable`.

4. **One function that every API call goes through: `apiFetch`**, in a new file
   `app/web/src/lib/apiFetch.ts`.

   The same `fetch` call is written seven times, and each one now needs the same header. That is
   an extraction: one exported function in its own module, because two files use it (`api.ts`
   and `useHealth.ts`). It adds the header and calls `fetch`; everything else about the request
   stays with the caller.

   **Read first (about 15 minutes).**
   - [MDN, `Headers`](https://developer.mozilla.org/docs/Web/API/Headers): the description, the
     constructor (`new Headers(init)`) and the `set()` method.
   - [MDN, `RequestInit`](https://developer.mozilla.org/docs/Web/API/RequestInit): what the second
     argument of `fetch` may hold; find `headers`.
   - [MDN, Spread syntax, "Spread in object literals"](https://developer.mozilla.org/docs/Web/JavaScript/Reference/Operators/Spread_syntax#spread_in_object_literals):
     the `mergedObj` example, and which value wins when both objects have the same key.

   **4a. The signature and the headers.**

   **Do:** an exported async function `apiFetch` with the parameters `path` (`string`) and `init`,
   optional, of type `RequestInit`, returning `Promise<Response>`: the same parameters `fetch`
   takes, so each caller changes only the function's name. In the body, first a `const headers`:
   a `new Headers` made from the caller's headers. Read them as `init?.headers` (optional chaining:
   `undefined` when there is no `init`, instead of an error). Then call `set` on it with the
   name `'X-Api-Key'` and the value `import.meta.env.VITE_API_KEY`.

   **Why:** the callers pass headers as a plain object (`{ 'Content-Type': 'application/json' }`)
   or not at all. `new Headers(...)` accepts either, and `undefined` too, and gives one object you
   can add to without changing the caller's. `set` (not `append`) so there is exactly one key
   header, whatever the caller passed.

   **Watch out:** `npm run typecheck` fails until 4b: *error TS6133: 'path' is declared but its
   value is never read.* and *error TS2355: A function whose declared type is neither 'undefined',
   'void', nor 'any' must return a value.* Expected; 4b uses `path` and returns.

   **4b. The call.**

   **Do:** return the result of `fetch` with `path` and a new options object: everything in
   `init` (spread, `...init`), then `headers` (the shorthand for `headers: headers`).

   **Why:** spreading `init` keeps the method and the body of `createBatch`, `tickStep` and
   `saveStep`. The later key wins in an object literal, so writing `headers` *after* the spread
   replaces the caller's headers with your merged ones, which still contain theirs.

   **Check yourself:** misspell the name for a moment, `VITE_API_KY`: `npm run typecheck` says
   *error TS2551: Property 'VITE_API_KY' does not exist on type 'ImportMetaEnv'. Did you mean
   'VITE_API_KEY'?* That is 3b at work. Put the name back.

   **4c. Switch every caller.**

   **Do:** replace `fetch(` with `apiFetch(` in each of these places, and import `apiFetch` in the
   two files:

   | Place | What it calls |
   |---|---|
   | `app/web/src/features/health/useHealth.ts:8` | `fetchHealth`: `/api/health` |
   | `app/web/src/features/batches/api.ts:131` | `fetchBatches`: `/api/batches` |
   | `app/web/src/features/batches/api.ts:137` | `fetchBrewableRecipes`: `/api/recipes/brewable` |
   | `app/web/src/features/batches/api.ts:143` | `createBatch`: `POST /api/batches` |
   | `app/web/src/features/batches/api.ts:157` | `fetchBatch`: `/api/batches/{id}` |
   | `app/web/src/features/batches/api.ts:170` | `tickStep`: `PATCH …/steps/{stepId}` |
   | `app/web/src/features/batches/api.ts:186` | `saveStep`: `PATCH …/steps/{stepId}` |

   **Why:** "change a thing together with everything it uses": a caller left on plain `fetch`
   would be the one request that gets 401 once step 8 is in, and only that page would break.

   **Check yourself:** `grep -rn "fetch(" app/web/src --include=*.ts --include=*.tsx` lists only
   `apiFetch.ts` and the seven `apiFetch(` calls. `npm run lint`, `npm run typecheck`,
   `npm test -- --run` (22 passed) and `npm run build` pass; the tests' fake API (MSW) does not
   look at headers. Then restart `npm run dev` (Ctrl+C, start it again) so it reads `.env.local`,
   start the API, open `http://localhost:5173`: the badge says `ok`. In the browser's developer
   tools, Network tab, click the `health` request: under Request Headers there is `x-api-key`
   with your key. The API does not check it yet; it ignores headers it does not know.

   **Commit:** `git add app/web/src/lib/apiFetch.ts app/web/src/features/health/useHealth.ts app/web/src/features/batches/api.ts`,
   message `send the API key with every API request`.

5. **The key check: `ApiKeyFilter`**, in a new file `app/api/Security/ApiKeyFilter.cs`, namespace
   `HomebrewApp.Security`. It is written and built here, and used in step 8.

   **Read first (about 20 minutes).**
   - [Filters in Minimal API apps](https://learn.microsoft.com/aspnet/core/fundamentals/minimal-apis/min-api-filters):
     the start of "Work with filters" (what `next` is, and the `Results.Problem` example that
     stops before the handler), and the part where the same filter is written as a class that
     implements `IEndpointFilter`.
   - [`CryptographicOperations.FixedTimeEquals`](https://learn.microsoft.com/dotnet/api/system.security.cryptography.cryptographicoperations.fixedtimeequals):
     the `ReadOnlySpan<byte>` overload and its Remarks.

   **Endpoint filter or middleware?** The ticket asks the lesson to compare them; here is why the
   filter.
   - A **middleware** (`app.Use(...)`) runs for *every* request that reaches it: `/api`,
     `/openapi/v1.json`, unknown paths, browser preflights. It would decide by comparing the path
     as a string (`StartsWith("/api")`), and it would have to be placed after `UseCors`, or it
     would answer the browser's preflight (which never carries custom headers) with 401.
   - An **endpoint filter** runs only when routing has matched an endpoint and that endpoint is
     about to run. Put on a **route group**, it belongs to every endpoint mapped into that group,
     including the ones later tickets add, without a path string. Preflights are answered by the
     CORS middleware before any endpoint runs, so they never reach it, and an unknown path stays a
     404 (both measured).

   The filter is the smaller and safer of the two here. Middleware is the right tool for things
   that must see every request (logging, CORS itself).

   **5a. The class.**

   **Do:** a public class `ApiKeyFilter` with a primary constructor that takes `string apiKey`,
   implementing the interface `IEndpointFilter`.

   **Why:** the key is read once at start-up (step 8) and handed to the filter, as `AppDbContext`
   gets its connection string; the filter itself never reads configuration. A primary constructor
   you know from your test classes (`HealthEndpointsTests(ApiFactory factory)`).

   **Watch out:** the build now fails: *error CS0535: 'ApiKeyFilter' does not implement interface
   member 'IEndpointFilter.InvokeAsync(EndpointFilterInvocationContext, EndpointFilterDelegate)'*.
   Expected; 5b adds it.

   **5b. The method the interface asks for.**

   **Do:** a public async method `InvokeAsync(EndpointFilterInvocationContext context,
   EndpointFilterDelegate next)` returning `ValueTask<object?>`. For now its body only awaits
   `next(context)` and returns that.

   **Why:** `next` is "the rest of the pipeline": the next filter, or the endpoint itself.
   Awaiting it and returning its result lets the request through unchanged; returning something
   else *instead* stops it, and that something becomes the response. `ValueTask` is a lighter
   `Task` for methods that often finish without waiting; the interface fixes it, you only match it.

   **Watch out:** the build fails again, now with *error CS9113: Parameter 'apiKey' is unread.*
   (a warning, which `-warnaserror` and the pre-commit hook treat as an error). Expected; 5c
   reads it.

   **5c. The header's name and the expected bytes.**

   **Do:** two members at the top of the class:
   - a public `const string HeaderName` with the value `"X-Api-Key"`;
   - a private readonly `byte[]` field `_expected`, set to `apiKey` turned into bytes with
     `Encoding.UTF8.GetBytes`.

   **Why:** the header name is written in one place; step 8's test factory and step 9's CORS
   policy use `ApiKeyFilter.HeaderName` too. The comparison in 5d works on bytes, and the key never
   changes, so it is turned into bytes once, when the filter is made, not on every request.

   **Check yourself:** `dotnet build HomebrewApp.slnx -warnaserror` in `app/` succeeds.

   **5d. Compare, and refuse.**

   **Do:** at the start of `InvokeAsync`, before the `next` call:
   - read the header from `context.HttpContext.Request.Headers`, by indexing it with
     `HeaderName`, and turn the result into a string with `ToString()` (a missing header gives
     `""`);
   - compare its UTF-8 bytes with `_expected` using `CryptographicOperations.FixedTimeEquals`;
   - when they differ, return `TypedResults.Problem` with `statusCode:` set to
     `StatusCodes.Status401Unauthorized`, `title:` `"Missing or wrong API key"` and `detail:`
     `"Send the API key in the X-Api-Key header."` (named arguments, as in your `CreateBatch`).

   **Why:**
   - **Fixed-time comparison** is the pattern for comparing secrets. `==` on strings stops at the
     first character that differs, so a wrong key that starts right takes a tiny bit longer to
     refuse; measured over many requests, that difference can leak the key character by
     character. `FixedTimeEquals` takes the same time whatever the content (it only stops early
     when the lengths differ, which tells nothing about the characters). The usual mistake is
     `sent == apiKey`: it works, and it is the line a security review flags first.
   - **Problem details**, because that is the API's error format (SYSTEM.md §9); `TypedResults.Problem`
     writes `application/problem+json` with `type`, `title`, `status` and `detail`, as your 400s
     do. `TypedResults.Unauthorized()` would send a 401 with an empty body.
   - **401 Unauthorized** means "you did not prove who you are"; 403 Forbidden would mean "I know
     who you are, and you may not". A missing or wrong key is the first.
   - **One answer for "missing" and "wrong"**: telling them apart would only help someone guessing.

   **Check yourself:** `dotnet build HomebrewApp.slnx -warnaserror` succeeds;
   `dotnet test HomebrewApp.slnx`: 29 passed. Nothing uses the filter yet.

   **Commit:** `git add app/api/Security/ApiKeyFilter.cs`, message
   `add the API key endpoint filter`.

6. **Map every endpoint under one `/api` group**, in `app/api/Program.cs` and the three feature
   files.

   A move only: the URLs stay exactly as they are, but `/api` is written once, on a group, so that
   step 8 has one place to hang the filter on.

   **The group.** `Program.cs` makes a route group for `/api` and maps the three features onto it
   instead of onto `app`.

   <details>
   <summary>Details</summary>

   **Do:** after `var app = builder.Build();` and the OpenAPI block, a `var api` set to
   `app.MapGroup("/api")`. The chain at `Program.cs:35` to `37` starts from `api` instead of `app`.

   **Why:** a `RouteGroupBuilder`, which `MapGroup` returns, is also an `IEndpointRouteBuilder`, so
   your `MapHealthEndpoint` and the others accept it as they are; you already use groups in
   `RecipeEndpoints` and `BatchEndpoints`. Groups nest: a group inside the `/api` group adds its
   prefix to `/api`
   ([Route groups](https://learn.microsoft.com/aspnet/core/fundamentals/minimal-apis/route-handlers#route-groups)).

   </details>

   **The features.** Each feature drops `/api` from its own path, because the group now adds it.

   <details>
   <summary>Details</summary>

   **Do:**
   - `app/api/Features/Health/HealthEndpoints.cs:13`: `"/api/health"` becomes `"/health"`;
   - `app/api/Features/Recipes/RecipeEndpoints.cs:23`: `"/api/recipes"` becomes `"/recipes"`;
   - `app/api/Features/Batches/BatchEndpoints.cs:93`: `"/api/batches"` becomes `"/batches"`.

   `BatchEndpoints.cs:211`, the `Location` of a created batch, stays `$"/api/batches/{batch.Id}"`:
   it is a URL sent to the client, not a route, and the client needs the whole path.

   </details>

   **Watch out:** a feature that keeps its `/api` is now at `/api/api/…`. The tests say so with
   *Assert.Equal() Failure: Values differ, Expected: Created, Actual: NotFound* (measured with
   `BatchEndpoints` left as it was).

   **Check yourself:** `dotnet build HomebrewApp.slnx -warnaserror` succeeds;
   `dotnet test HomebrewApp.slnx`: 29 passed. The tests call the full URLs, so they prove no
   route moved.

   **Commit:** `git add app/api/Program.cs app/api/Features/Health/HealthEndpoints.cs app/api/Features/Recipes/RecipeEndpoints.cs app/api/Features/Batches/BatchEndpoints.cs`,
   message `map every endpoint under one /api group`.

7. **Let `HomebrewApp.http` send the key**, without writing the key into it.

   **Do:**
   - in `app/.gitignore`, at the end, a comment line and then the line
     `http-client.private.env.json`;
   - a new file `app/api/http-client.private.env.json`: a JSON object with one environment,
     `"dev"`, that holds one variable, `"ApiKey"`, whose value is your key (print it with
     `echo $API_KEY`);
   - in `app/api/HomebrewApp.http`, under the request line of each of the seven requests, a
     header line `X-Api-Key: {{ApiKey}}`. On the POSTs it goes next to `Content-Type`, before the
     empty line that starts the body.

   **Why:** `.http` files are committed, so the key cannot be in one. Rider's HTTP client reads
   variables from two files beside the `.http` file: `http-client.env.json` for shared values and
   `http-client.private.env.json` for secrets, which, as JetBrains says, has to be kept out of
   git yourself ([HTTP Client variables, "Environment variables"](https://www.jetbrains.com/help/rider/HTTP-Client-variables.html)).
   The `.gitignore` line comes first, so the file is ignored before it exists. This step comes
   before step 8 so the `.http` file never stops working: the API ignores the header until then.

   **Check yourself:** `git check-ignore -v app/api/http-client.private.env.json` prints the
   `.gitignore` line; `git status` lists `.gitignore` and `HomebrewApp.http` but not the private
   file. In Rider, open `HomebrewApp.http`, pick `dev` in the **Run with** list at the top, and run
   the health request: 200, and the request shown in the run's output has the `X-Api-Key` line.

   **Commit:** `git add app/.gitignore app/api/HomebrewApp.http`, message
   `send the API key from the .http file`.

8. **Require the key on every `/api` route**, in `app/api/Program.cs`, and let the tests send it,
   in `app/api.Tests/ApiFactory.cs`.

   From this step on a request without the key gets 401. The page and the `.http` file already
   send it (steps 4 and 7); the tests learn it here, in the same commit, so they never go red.

   **Read first (about 10 minutes).**
   - [`WebApplicationFactory<TEntryPoint>.ConfigureClient`](https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.mvc.testing.webapplicationfactory-1.configureclient):
     what it is called for.
   - [`HttpClient.DefaultRequestHeaders`](https://learn.microsoft.com/dotnet/api/system.net.http.httpclient.defaultrequestheaders):
     the summary.

   **8a. Read the key at start-up.**

   **Do:** in `Program.cs`, after the connection string: a `var apiKey` read from
   `builder.Configuration["App:ApiKey"]`; then, when `string.IsNullOrWhiteSpace(apiKey)`, throw an
   `InvalidOperationException` whose message names `App:ApiKey` and points to
   `app/README.md`, "Run the API", as the connection string's message does.

   **Why:** fail fast: an API without a key must not start, and the message says what to do, as
   for the connection string. `IsNullOrWhiteSpace` and not only "missing": an empty key would let
   in every request without the header, because a missing header reads as `""` and `""` equals
   `""`.

   **Watch out:** `dotnet test` now fails 22 tests with your message, for example *System.InvalidOperationException
   : The API key 'App:ApiKey' is not set. …*: the tests' API has no key yet. Expected; 8c gives it
   one.

   **8b. Put the filter on the group.**

   **Do:** the `MapGroup("/api")` from step 6 gets `.AddEndpointFilter(new ApiKeyFilter(apiKey))`
   chained on (import `HomebrewApp.Security`).

   **Why:** a filter on a group is added to every endpoint in it, now and later
   ([Route groups](https://learn.microsoft.com/aspnet/core/fundamentals/minimal-apis/route-handlers#route-groups):
   "Adding filters or metadata to a group results in the same behavior as adding them individually
   to each endpoint"). Passing a ready instance keeps it plain: the key you read in 8a goes
   straight in, with no service registration.

   **8c. The tests' key.**

   **Do:** in `ApiFactory`, a public `const string TestApiKey` (a made-up value such as
   `"test-api-key"`), and in `ConfigureWebHost` a second `UseSetting` line that sets `App:ApiKey`
   to it, next to the connection string's.

   **Why:** the tests' API gets its configuration the way it gets its connection string, and a
   made-up key is no secret, so it may be committed. `public` because the test lesson's key tests
   need it.

   **Watch out:** writing the `UseSetting` line before the constant exists gives *error CS0103:
   The name 'TestApiKey' does not exist in the current context*. With both in, the start-up error
   is gone and 18 tests fail with *Assert.Equal() Failure: Values differ … Actual: Unauthorized*:
   the API wants the key, and the clients do not send it yet. Expected; 8d.

   **8d. Every client sends it.**

   **Do:** in `ApiFactory`, override `ConfigureClient(HttpClient client)`: call
   `base.ConfigureClient(client)` first, then add the header to `client.DefaultRequestHeaders`,
   with `ApiKeyFilter.HeaderName` as the name and `TestApiKey` as the value (import
   `HomebrewApp.Security`).

   **Why:** `ConfigureClient` is the factory's hook for "every client I make": `CreateClient()`
   calls it, so all your existing tests send the key without a change. Calling `base` first is the
   habit for overriding a virtual method you did not write: whatever the factory does there, now
   or in a later version, still happens. Measured: a factory made by `WithWebHostBuilder`, as in
   your database-down health test, calls your override too.

   **Check yourself:** `dotnet build HomebrewApp.slnx -warnaserror` succeeds;
   `dotnet test HomebrewApp.slnx`: 29 passed. Restart the API (`dotnet run --project api` from
   `app/`), then from a second terminal:
   - `curl -i http://localhost:5080/api/health` → `HTTP/1.1 401 Unauthorized`,
     `Content-Type: application/problem+json`, the body as in "What you will build";
   - `curl -i -H "X-Api-Key: $API_KEY" http://localhost:5080/api/health` → `200 OK`.

   The page still says `ok`, because step 4 sends the key.

   **Commit:** `git add app/api/Program.cs app/api.Tests/ApiFactory.cs`, message
   `require the API key on every /api route`.

9. **Allow only the app's origins through CORS**, in `app/api/appsettings.json` and
   `app/api/Program.cs`.

   **Read first (about 20 minutes).**
   - [MDN, Cross-Origin Resource Sharing](https://developer.mozilla.org/docs/Web/HTTP/Guides/CORS):
     the first part (what an origin is), "Preflighted requests", and the first table of "The HTTP
     response headers".
   - [Enable CORS in ASP.NET Core](https://learn.microsoft.com/aspnet/core/security/cors):
     "CORS with default policy and middleware", "Set the allowed request headers", "Preflight
     requests" (the part about a denied preflight) and "Automatic preflight request code".

   **What CORS is.** An *origin* is scheme, host and port together: `http://localhost:5173`,
   `tauri://localhost`. A browser lets a page read answers from its own origin. Before a page sends
   a request to *another* origin with a custom header such as `X-Api-Key`, the browser first asks
   the server with a **preflight**: an `OPTIONS` request that says the page's origin, the method
   and the header names it wants to send, and carries no key. If the answer has
   `Access-Control-Allow-Origin` with that origin, the browser sends the real request; if not, it
   stops and the page sees a network error. The server never blocks anything: a refused preflight
   is still a `204`, just without the allow headers (measured), and a non-browser client such as
   curl ignores all of this. So CORS protects *your users' browsers* from other sites; the key
   protects the API.

   **9a. The origins, in configuration.**

   **Do:** in `appsettings.json`, a new section `"App"` with one key, `"AllowedOrigins"`, whose
   value is a JSON array of two strings: `"tauri://localhost"` and `"http://tauri.localhost"`.

   **Why:** those are the origins Tauri gives the app's page (see the table in "What you will
   build"); the browser page needs none, because of Vite's proxy. They are not secret, so they go
   in the committed settings file, and the server can add or replace them later with environment
   variables (`App__AllowedOrigins__0`, …) without a code change. The user secret `App:ApiKey` and
   this `App:AllowedOrigins` end up in one `App` section: .NET merges all its configuration sources.

   **Watch out:** an origin has no path and no trailing slash. `"tauri://localhost/"` never
   matches, and the preflight is refused with no error anywhere (the CORS page above, "Set the
   allowed origins", says so).

   **9b. The policy.**

   **Do:** in `Program.cs`, before `builder.Build()`:
   - a `var allowedOrigins` read with `builder.Configuration.GetSection("App:AllowedOrigins")`
     and `.Get<string[]>()`, falling back to an empty array (`?? []`) when the section is missing;
   - `builder.Services.AddCors`, whose options call `AddDefaultPolicy` with a policy that is
     `.WithOrigins(allowedOrigins)`, `.WithHeaders("Content-Type", ApiKeyFilter.HeaderName)` and
     `.AllowAnyMethod()`.

   **Why:** a *default* policy applies to every endpoint, which is what you want for one API with
   one client; named policies are for APIs that treat endpoints differently. The origins are an
   exact list, never `AllowAnyOrigin`: that would let any website's script call the API from your
   browser. The headers are the two the page sends, so a preflight for anything else is refused.
   Methods are open on purpose: the origin list and the key are the guard, and a list of methods
   here would silently break a later ticket's `DELETE` only inside Tauri, where it is hardest to
   notice. An empty list when the section is missing means "no other origin", the safe default.

   **9c. The middleware.**

   **Do:** `app.UseCors();` after `builder.Build()` and the OpenAPI block, before the `/api`
   group.

   **Why:** `AddCors` only registers the policy; `UseCors` puts the CORS middleware into the
   request pipeline, where it answers preflights itself, before any endpoint (and so before your
   filter) runs.

   **Watch out:** without `UseCors` every preflight gets `405 Method Not Allowed`: no endpoint
   handles `OPTIONS` (measured).

   **Check yourself:** `dotnet build HomebrewApp.slnx -warnaserror` succeeds;
   `dotnet test HomebrewApp.slnx`: 29 passed. Restart the API, then send a preflight the way a
   browser would:

   `curl -i -X OPTIONS -H 'Origin: tauri://localhost' -H 'Access-Control-Request-Method: POST' -H 'Access-Control-Request-Headers: content-type,x-api-key' http://localhost:5080/api/batches`

   → `204 No Content` with `Access-Control-Allow-Origin: tauri://localhost`. The same command
   with `Origin: http://evil.example` → `204 No Content` and no `Access-Control-…` header.

   **Commit:** `git add app/api/appsettings.json app/api/Program.cs`, message
   `allow only the app's origins through CORS`.

10. **Check the four ACs by hand.**

    **Do:**
    - **AC1:** with the API running, the three curls: no header and `-H 'X-Api-Key: wrong'` both
      give `401` with `Content-Type: application/problem+json`; `-H "X-Api-Key: $API_KEY"` gives
      `200`.
    - **AC2:** from the repo root, `git grep -F "$API_KEY"` prints nothing, and
      `git log --all -p -S "$API_KEY" | head` prints nothing (no commit ever had it).
    - **AC3:** the two preflights of step 9.
    - **AC4:** `npm run dev` and the API running: the badge says `ok`; the batch list loads; a
      new batch can be made (name it `Trial key`); its page shows the steps; ticking a step and
      saving an actual value work; a reload keeps them. Delete the trial batch afterwards (psql
      as `postgres`, `delete from app.batch where name like 'Trial%';`, as `app/README.md` says).

    **Why:** the tests in the test lesson prove AC1 and AC3 on every run; this is the one look
    with your own key, your own page and your stack.

    No commit.

## Files you will touch

- `app/web/src/vite-env.d.ts`: new; `ViteTypeOptions` (strict) and `ImportMetaEnv` with
  `VITE_API_KEY`.
- `app/web/src/lib/apiFetch.ts`: new; `apiFetch`, which adds the `X-Api-Key` header.
- `app/web/src/features/health/useHealth.ts` and `app/web/src/features/batches/api.ts`: the
  seven `fetch` calls become `apiFetch`.
- `app/api/Security/ApiKeyFilter.cs`: new; `HeaderName`, the expected bytes, `InvokeAsync`.
- `app/api/Program.cs`: the key read at start-up, the CORS policy, `UseCors`, the `/api` group
  with the filter.
- `app/api/Features/Health/HealthEndpoints.cs`, `Recipes/RecipeEndpoints.cs`,
  `Batches/BatchEndpoints.cs`: paths without `/api`.
- `app/api/appsettings.json`: `App:AllowedOrigins`.
- `app/api/HomebrewApp.http`: `X-Api-Key: {{ApiKey}}` on every request.
- `app/.gitignore`: `http-client.private.env.json`.
- `app/api.Tests/ApiFactory.cs`: `TestApiKey`, the `App:ApiKey` setting, `ConfigureClient`.
- Not committed, ever: `app/web/.env.local`, `app/api/http-client.private.env.json`, the user
  secret `App:ApiKey`.

## Before you ask for a review

- [ ] AC1: no key and a wrong key give 401 `application/problem+json`; your key gives 200.
- [ ] AC2: `git grep -F "$API_KEY"` and `git log --all -p -S "$API_KEY"` find nothing.
- [ ] AC3: the `tauri://localhost` preflight has `Access-Control-Allow-Origin`; another origin's
      has none.
- [ ] AC4: the badge says `ok`; list, new batch, batch page, ticking and actual values work; the
      trial batch is deleted.
- [ ] `grep -rn "fetch(" app/web/src --include=*.ts --include=*.tsx` shows only `apiFetch.ts`
      and `apiFetch(` calls.
- [ ] `grep -rn '"/api' app/api/Features` shows only the `Location` in `CreateBatch`.
- [ ] The key comparison is `FixedTimeEquals`, not `==`; an empty `App:ApiKey` stops the API at
      start-up.
- [ ] `dotnet format --verify-no-changes`, `dotnet build -warnaserror`, `dotnet test` (29
      passed), `npm run lint`, `npm run typecheck`, `npm test -- --run` (22 passed),
      `npm run build` and `npx prettier . --check` pass.
- [ ] Every step is committed: `git status` shows nothing of this ticket left uncommitted, and
      `git log --oneline main..` lists your step commits.
