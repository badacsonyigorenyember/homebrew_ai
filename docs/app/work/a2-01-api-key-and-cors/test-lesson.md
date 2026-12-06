# Test lesson: a2-01 · API key and CORS

## What you will test

| # | Behaviour | AC | Level | Why this level |
|---|---|---|---|---|
| T1 | A request without the key gets 401 problem details | AC1 | API integration: `ApiFactory`, as in `HealthEndpointsTests` | The answer comes from the filter on the route group, `TypedResults.Problem` and the problem-details setup together; only a real request through the app shows them |
| T2 | A request with a wrong key gets 401 problem details | AC1 | API integration | Proves the key is *compared*, not only looked for: a check that only refuses a missing header passes T1 and fails here (measured, step 5) |
| T3 | A request with the right key gets 200 | AC1 | API integration | The control: without it, a filter that refuses everything would pass T1 and T2 |
| T4 | A preflight from `tauri://localhost` is allowed, with `X-Api-Key` among the allowed headers | AC3 | API integration | The CORS middleware, the policy and `appsettings.json` together decide it; the test reads the real settings file (measured: a trailing slash in `appsettings.json` makes it fail) |
| T5 | A preflight from another origin gets no `Access-Control-Allow-Origin` | AC3 | API integration | The other half of AC3: the list is a list, not "everyone" |

Before the tests, two helpers are extracted (steps 2 and 3): the status-plus-problem check is
written four times in `BatchEndpointsTests` today and the new tests need it twice more, and four
of the new tests need a client that does *not* send the key. T1–T3 go in a new
`app/api.Tests/Security/ApiKeyFilterTests.cs`, T4–T5 in a new `app/api.Tests/Security/CorsTests.cs`:
the folder mirrors `app/api/Security/`, as `Features/Batches` mirrors the API's.

Tests today: API 29, web 22. After this lesson: API 34, web 22 (no web test changes).

What not to test, and why:

- **That every endpoint needs the key.** The filter sits on the `/api` group, and adding it to a
  group is the same as adding it to each endpoint (ASP.NET Core's job). Your existing HTTP tests
  already reach every route with the key: 18 of them failed with 401 before your factory sent it
  (lesson step 8c). T1–T3 prove the filter's three answers on one route.
- **That the comparison takes the same time for every key.** Timing is noisy on a test machine,
  and `FixedTimeEquals` is the framework's promise. Review round 1 checked that the code calls it.
- **The API refusing to start without a key.** No AC asks for it, and review round 3 checked it by
  hand (`App__ApiKey='   '` stops with the message). A test for it would start a second app per run
  for a message.
- **`http://tauri.localhost`.** It goes through the same `WithOrigins` list as
  `tauri://localhost`; one allowed origin proves the list is read. Review round 1 tried both.
- **The page sending the key (`apiFetch`).** The ticket's tests are the API's. In Vitest the key
  comes from your own `.env.local`, which a fresh clone does not have, so a test of the header's
  value would depend on the machine. Review round 2 saw the page work with the key.
- **What the browser does with a refused preflight.** That is the browser's behaviour; the API's
  part is leaving the header out, which T5 checks.

## Steps

Every step ends with the tests green and a commit. To "see it fail", you break the app's code
for one run and then put it back exactly. Check that `git diff app/api/` is empty before you
commit.

1. **Check where you are.**

   **Do:** `git branch --show-current`, `git status`, then `dotnet test HomebrewApp.slnx` in
   `app/`.

   **Why:** a clean, green start, so a red test later is yours to read and not left over.

   **Check yourself:** branch `a2-01-api-key-and-cors`; nothing under `app/` uncommitted;
   *Passed: 29*.

   No commit.

2. **Extract `AssertProblem`, and switch four tests to it.**

   **Read first (5 minutes).**
   - [Extension members](https://learn.microsoft.com/dotnet/csharp/programming-guide/classes-and-structs/extension-methods):
     the first example. You have written extension methods already: `MapHealthEndpoint(this
     IEndpointRouteBuilder endpoints)` is one. This time the `this` parameter is an
     `HttpResponseMessage`, so a test reads `response.AssertProblem(…)`.

   **2a. The helper.**

   **Do:** a new file `app/api.Tests/HttpResponseMessageExtensions.cs`, namespace `HomebrewApp.Tests`,
   with a `public static class HttpResponseMessageExtensions` holding one method:
   `public static void AssertProblem(this HttpResponseMessage response, HttpStatusCode expectedStatus)`.
   Its body is the two lines your tests write today: `Assert.Equal` of `expectedStatus` and the
   response's status code, then `Assert.Equal` of `"application/problem+json"` and the content
   type's media type, exactly as at `BatchEndpointsTests.cs:124`.

   **Why:** "an error is a 401 *and* problem details" is one fact, written as two lines in four
   places today and needed twice more by T1 and T2. A name says what is checked, and a later change
   (say, also checking the body's `status`) happens in one place. An extension method, not a
   private method in one test class, because two test classes use it. The class is named after
   the type it extends plus `Extensions`, the .NET convention (`HttpClientJsonExtensions` holds
   your `PostAsJsonAsync`), so the file is found by the type it is about. The namespace
   `HomebrewApp.Tests` is the parent of every test class's namespace, so no test needs a `using`
   for it. It stays `Assert` inside: when it fails, xUnit still shows *Expected* and *Actual*.

   **2b. Switch the existing tests.** In `app/api.Tests/Features/Batches/BatchEndpointsTests.cs`
   (line numbers as committed), each pair of lines becomes one `response.AssertProblem(…)` line
   with the status from the first line:

   | Test | Lines | Status |
   |---|---|---|
   | `CreateBatch_RecipeWithoutProcess_Returns400Problem` | 123–124 | `HttpStatusCode.BadRequest`; the `Assert.Contains("process", …)` after it stays |
   | `CreateBatch_UnknownRecipe_Returns404Problem` | 136–137 | `HttpStatusCode.NotFound` |
   | `GetBatch_UnknownId_Returns404Problem` | 257–258 | `HttpStatusCode.NotFound` |
   | `UpdateStep_StepOfAnotherBatch_Returns404Problem` | 313–314 | `HttpStatusCode.NotFound`; the `Assert.Null` after it stays |

   **Check yourself:** `dotnet test`: *Passed: 29*, the same tests, still green;
   `grep -rn "problem+json" app/api.Tests` finds only `HttpResponseMessageExtensions.cs`.

   **Commit:** `git add app/api.Tests/HttpResponseMessageExtensions.cs app/api.Tests/Features/Batches/BatchEndpointsTests.cs`,
   message `extract a problem details assertion`.

3. **A client that does not send the key: `CreateClientWithoutApiKey`**, in
   `app/api.Tests/ApiFactory.cs`.

   **Do:** a public method `CreateClientWithoutApiKey()` returning `HttpClient`, next to your
   `ConfigureClient` override. In words: make a client with `CreateClient()`, remove the key
   header from its `DefaultRequestHeaders` (by `ApiKeyFilter.HeaderName`), return it.

   **Why:** every client the factory makes sends the key now (your `ConfigureClient`), and that is
   right for all the tests that test something else. T1, T2, T4 and T5 need the opposite: T1 and T2
   to be refused, T4 and T5 because a browser's preflight never carries custom headers, so a
   preflight with the key would not be the request a browser sends. Four uses, so a name on the
   factory, where clients are made. Removing from a normal client, rather than making one some
   other way, keeps everything else about it the same as your other tests' clients.

   **Check yourself:** `dotnet build HomebrewApp.slnx -warnaserror` succeeds; `dotnet test`:
   *Passed: 29*. Nothing uses it yet; step 4 does.

   **Commit:** `git add app/api.Tests/ApiFactory.cs`, message
   `add a test client without the API key`.

4. **T1: no key, 401 problem details.** In a new file `app/api.Tests/Security/ApiKeyFilterTests.cs`.

   Proves AC1's first case: a request without the header is refused with problem details.

   **The class.** A test class for the filter, in the shared API collection, getting the factory
   through its constructor, like your other HTTP test classes.

   <details>
   <summary>Details</summary>

   **Do:** namespace `HomebrewApp.Tests.Security`; `[Collection(nameof(ApiCollection))]` on
   `public class ApiKeyFilterTests(ApiFactory factory)`, as `HealthEndpointsTests` is.

   **Why:** the collection makes all API test classes share one `ApiFactory`, so one database
   container serves the whole run instead of one per class.

   </details>

   **Arrange.** A client without the key.

   <details>
   <summary>Details</summary>

   **Do:** a `[Fact]`, `public async Task Request_WithoutApiKey_Returns401Problem()`; `client` is
   `factory.CreateClientWithoutApiKey()`.

   </details>

   **Act.** A plain GET of the batch list.

   <details>
   <summary>Details</summary>

   **Do:** `response` is `await client.GetAsync("/api/batches")`.

   **Why:** any route under `/api` would do; the batch list needs no data and changes nothing.
   Not `/api/health`: `HealthEndpointsTests` already uses it for the database, and here the route
   is only the way in.

   </details>

   **Assert.** The answer is a 401 in problem details.

   <details>
   <summary>Details</summary>

   **Do:** `response.AssertProblem(HttpStatusCode.Unauthorized)`.

   </details>

   **See it fail:** in `app/api/Program.cs`, remove `.AddEndpointFilter(new ApiKeyFilter(apiKey))`
   from the group for one run (end the `MapGroup` line with `;`). T1 fails with
   *Assert.Equal() Failure: Values differ, Expected: Unauthorized, Actual: OK*. Put it back.
   (Measured too: returning `TypedResults.Unauthorized()` instead of the problem fails T1 on the
   second line, *Expected: "application/problem+json", Actual: null*.)

   **Check yourself:** `git diff app/api/` is empty; `dotnet test`: *Passed: 30*.

   **Commit:** `git add app/api.Tests/Security/ApiKeyFilterTests.cs`, message
   `test that a request without the API key gets 401`.

5. **T2: a wrong key, 401 problem details.**

   Proves AC1's second case: the key is compared, not only looked for.

   **Arrange.** A client without the key, then the header added back with a made-up wrong value.

   <details>
   <summary>Details</summary>

   **Do:** a `[Fact]`, `public async Task Request_WithWrongApiKey_Returns401Problem()`; `client` is
   `factory.CreateClientWithoutApiKey()`; then `client.DefaultRequestHeaders.Add` with
   `ApiKeyFilter.HeaderName` and `"wrong-api-key"`.

   **Why:** removing first and then adding keeps exactly one key header. Adding a second value to
   a client that already sends the right key would send both, and the test would be about two
   headers instead of a wrong one.

   </details>

   **Act and Assert.** As T1: the same GET, the same 401 problem check.

   **See it fail:** in `app/api/Security/ApiKeyFilter.cs`, change the `if` condition for one run
   so it only refuses an empty header: `header.Length == 0`. T2 fails with *Expected:
   Unauthorized, Actual: OK*; T1 still passes. That is why T2 is its own test. Put it back.

   **Check yourself:** `git diff app/api/` is empty; `dotnet test`: *Passed: 31*.

   **Commit:** `git add app/api.Tests/Security/ApiKeyFilterTests.cs`, message
   `test that a wrong API key gets 401`.

6. **T3: the right key, 200.**

   Proves AC1's third case, and is the control for T1 and T2.

   **Arrange, Act, Assert.** The factory's normal client, which sends the test key; the same GET;
   status 200.

   <details>
   <summary>Details</summary>

   **Do:** a `[Fact]`, `public async Task Request_WithApiKey_Returns200()`; `client` is
   `factory.CreateClient()`; the same GET; `Assert.Equal(HttpStatusCode.OK, response.StatusCode)`.

   **Why:** a filter that refused *every* request would pass T1 and T2. This test is the one that
   says the right key gets through, on the same route, so the three tests together pin down the
   filter's whole behaviour.

   </details>

   **See it fail:** in `ApiKeyFilter.cs`, remove the `!` before `CryptographicOperations` for one
   run. T3 fails with *Expected: OK, Actual: Unauthorized* (and T1 and T2 fail too: every answer is
   turned around). Put it back.

   **Check yourself:** `git diff app/api/` is empty; `dotnet test`: *Passed: 32*.

   **Commit:** `git add app/api.Tests/Security/ApiKeyFilterTests.cs`, message
   `test that the right API key gets 200`.

7. **T4: a preflight from Tauri's origin is allowed.** In a new file
   `app/api.Tests/Security/CorsTests.cs`.

   **Read first (10 minutes).**
   - [`HttpRequestMessage`](https://learn.microsoft.com/dotnet/api/system.net.http.httprequestmessage):
     the remarks and the constructor that takes an `HttpMethod` and a URL string. Until now you
     used `GetAsync` and `PostAsJsonAsync`, which build the request for you; a preflight needs the
     `OPTIONS` method and three headers of your own, so you build it and send it with
     `client.SendAsync`.
   - [`HttpHeaders.GetValues`](https://learn.microsoft.com/dotnet/api/system.net.http.headers.httpheaders.getvalues)
     and [`HttpHeaders.Contains`](https://learn.microsoft.com/dotnet/api/system.net.http.headers.httpheaders.contains):
     what each returns, and what `GetValues` does when the header is missing (it throws).

   **7a. The class.**

   **Do:** namespace `HomebrewApp.Tests.Security`, `[Collection(nameof(ApiCollection))]` on
   `public class CorsTests(ApiFactory factory)`.

   **Why:** CORS is not the key filter; its own class keeps each file about one guard, and the
   test names read as "ApiKeyFilter: request without key…", "Cors: preflight from…".

   **7b. Arrange: the request a browser sends.**

   **Do:** a `[Fact]`, `public async Task Preflight_FromTauriOrigin_IsAllowed()`. `client` is
   `factory.CreateClientWithoutApiKey()`. `request` is a `new HttpRequestMessage` with
   `HttpMethod.Options` and `"/api/batches"`. Then three `request.Headers.Add` lines:
   - `"Origin"`, `"tauri://localhost"`;
   - `"Access-Control-Request-Method"`, `"POST"`;
   - `"Access-Control-Request-Headers"`, `"content-type,x-api-key"`.

   **Why:** this is what the browser asks before the Tauri app creates a batch: "may a page from
   `tauri://localhost` send a `POST` with these two headers?" The names are lower case and
   comma-separated because that is how browsers send them; the API compares them without regard
   to case. No key, because the browser never sends one on a preflight; so this test also proves
   the key filter does not stand in the preflight's way. `tauri://localhost` comes from your
   `appsettings.json`: the test runs against the real settings file.

   **7c. Act.**

   **Do:** `response` is `await client.SendAsync(request)`.

   **7d. Assert: the two answers a browser looks for.**

   **Do:**
   - the response header `Access-Control-Allow-Origin` has exactly one value, `"tauri://localhost"`:
     `Assert.Single` on `response.Headers.GetValues(…)` gives that one value (and fails if there
     are none or two), and `Assert.Equal` compares it;
   - the response header `Access-Control-Allow-Headers` has one value that contains `"X-Api-Key"`:
     `Assert.Contains` with `Assert.Single` of its values.

   **Why:** a browser sends the real request only when the origin is echoed back *and* every header
   it asked for is allowed. The header check is not extra: with `X-Api-Key` left out of
   `WithHeaders`, the origin is still echoed and only this line fails (measured, below). No check
   of the status: a refused preflight is a `204` too, so the status says nothing.

   **See it fail:**
   - in `Program.cs`, change `.WithHeaders("Content-Type", ApiKeyFilter.HeaderName)` to
     `.WithHeaders("Content-Type")` for one run: T4 fails with *Assert.Contains() Failure:
     Sub-string not found*. Put it back.
   - remove `app.UseCors();` for one run: T4 fails with *System.InvalidOperationException : The
     given header was not found.* (the answer is a 405 with no CORS headers). Put it back.

   **Check yourself:** `git diff app/api/` is empty; `dotnet test`: *Passed: 33*.

   **Commit:** `git add app/api.Tests/Security/CorsTests.cs`, message
   `test that a preflight from Tauri is allowed`.

8. **T5: a preflight from another origin gets no allow header.**

   Proves AC3's second half: an origin that is not on the list is refused.

   **Arrange and Act.** The same preflight as T4, from `http://other.example`.

   <details>
   <summary>Details</summary>

   **Do:** a `[Fact]`, `public async Task Preflight_FromOtherOrigin_HasNoAllowOriginHeader()`; the
   same three header lines as T4 with `"http://other.example"` as the origin; `SendAsync`.

   **Why:** the three header lines are written twice now, in T4 and T5. Twice is left as it is
   (the extraction rule starts at three); each test reads as the exact request a browser sends.

   </details>

   **Assert.** The answer has no `Access-Control-Allow-Origin` header at all.

   <details>
   <summary>Details</summary>

   **Do:** `Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"))`.

   **Why:** "refused" in CORS *is* the missing header: the server answers 204 either way, and the
   browser stops because the header is not there. `Contains`, not `GetValues`, because missing is
   the expected case here and `GetValues` would throw.

   </details>

   **See it fail:** in `Program.cs`, replace `WithOrigins(allowedOrigins)` with `AllowAnyOrigin()`
   for one run: T5 fails with *Assert.False() Failure, Expected: False, Actual: True* (and T4 with
   *Expected: "tauri://localhost", Actual: "\*"*). Put it back.

   **Check yourself:** `git diff app/api/` is empty; `dotnet test`: *Passed: 34*.

   **Commit:** `git add app/api.Tests/Security/CorsTests.cs`, message
   `test that a preflight from another origin is refused`.

## Before you ask for a test review

- [ ] T1–T5 each failed once in "See it fail", for the reason the step names, and the app's code
      is back as it was (`git diff main -- app/api/` shows only the ticket's changes).
- [ ] `grep -rn "problem+json" app/api.Tests` finds only `HttpResponseMessageExtensions.cs`.
- [ ] Each test name says the behaviour and the result
      (`Request_WithoutApiKey_Returns401Problem`), and each test has one Act.
- [ ] No test uses your real key: the tests know only `ApiFactory.TestApiKey` and
      `"wrong-api-key"`.
- [ ] `dotnet format --verify-no-changes`, `dotnet build -warnaserror` and `dotnet test` (34
      passed) pass.
- [ ] Every step is committed: `git status` shows nothing of this ticket left uncommitted, and
      `git log --oneline main..` lists your step commits.
