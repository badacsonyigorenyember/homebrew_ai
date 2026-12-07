# a2-01 · Review

## Round 1 · 2026-12-06 · 7c7dae4

Checks: `dotnet build -warnaserror` ok (0 warnings) · `dotnet test` 29 passed ·
`dotnet format --verify-no-changes` ok · `npm run lint` ok · `npm run typecheck` ok ·
`npm test -- --run` 22 passed · `npm run build` ok · `npx prettier . --check` ok. The language
servers were not run on their own; build and typecheck report the same compiler errors (none).
The pattern skills were not run this round.

Tried on the branch's API, started on port 5090 with a made-up key (`App__ApiKey=review-key`), so
your real key was not used for any request. Only GETs and preflights; nothing was written to the
stack.

| AC | Met | How checked |
|---|---|---|
| AC1 | yes | `GET /api/health` without the header and with `X-Api-Key: wrong` → `401 application/problem+json`; with the key → `200 {"status":"ok","database":"ok"}`; `GET /api/batches` with the key → 200 |
| AC2 | **no** | `git grep -F` for the key in `app/api/http-client.private.env.json` finds that file: it is committed (finding 1) |
| AC3 | yes | Preflight `OPTIONS /api/batches` from `tauri://localhost` and from `http://tauri.localhost` → `204` with `Access-Control-Allow-Origin` set to that origin; from `http://evil.example` → `204` with no `Access-Control-Allow-Origin` |
| AC4 | **no** | The page sends the text `import.meta.env.VITE_API_KEY` as its key (finding 2). The same header by curl → 401, so the badge shows `down` and the batch pages fail to load |

| # | Axis | Severity | Where | Finding | Why it matters | Learn more |
|---|---|---|---|---|---|---|
| 1 | Spec (AC2) | must fix | `app/api/http-client.private.env.json`, added in commit `5612938` | The private env file, with your real key, is committed. The `.gitignore` line is there, but `.gitignore` only keeps *untracked* files out: once a file is tracked, git keeps tracking it whatever `.gitignore` says. Two things to do. (a) Stop tracking it but keep it on disk: `git rm --cached` on that path, then commit. (b) Change the key: make a new one as in lesson step 2 and put it in all three places (user secrets, `app/web/.env.local`, this file). The old key is in commit `5612938`, and it also showed up in this review session's output, so treat it as known. | A key that is in git history goes wherever the repo goes: a push to GitHub, a clone, a backup. Removing the file in a later commit does not take it out of the earlier one. A new key makes the old one worthless, and then AC2's `git grep` and `git log -S` for the *new* key find nothing. The branch is not pushed yet, so nothing has left your machine. | [gitignore: "Files already tracked by Git are not affected"](https://git-scm.com/docs/gitignore#_description) · [`git rm --cached`](https://git-scm.com/docs/git-rm#Documentation/git-rm.txt---cached) |
| 2 | Spec (AC4) | must fix | `app/web/src/lib/apiFetch.ts:6` | The value passed to `headers.set` is in quotes, so it is the 28 characters `import.meta.env.VITE_API_KEY`, not the variable's value. | Every request the page makes is refused with 401. The tests don't notice, because the fake API (MSW) ignores headers, and the type check doesn't either, because a string is a valid header value. Only the running page shows it: the badge says `down`. The strict mode from step 3 checks names you *read* from `import.meta.env`; inside quotes nothing is read. | [Vite, Env Variables and Modes, `import.meta.env`](https://vite.dev/guide/env-and-mode#env-variables) |
| 3 | Standards | nice to have | `app/api/Program.cs:18` | `string.IsNullOrEmpty`, where step 8a asks for `IsNullOrWhiteSpace`. | A key made only of spaces gets past the start-up check. No client can then match it (HTTP trims spaces around a header value), so every request gets 401 instead of the API refusing to start with a clear message. Fail fast on any value that cannot work. | [`String.IsNullOrWhiteSpace`](https://learn.microsoft.com/dotnet/api/system.string.isnullorwhitespace) |
| 4 | Standards | nice to have | `app/api/Program.cs:7` | `using Microsoft.AspNetCore.Cors.Infrastructure;` is not used: the policy builder in the lambda needs no name. Rider shows it greyed out. | Unused imports make a reader look for a use that isn't there. | [IDE0005](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/style-rules/ide0005) |
| 5 | Standards | nice to have | `app/web/src/lib/apiFetch.ts:5` | `init?.headers ?? undefined`: the `?? undefined` changes nothing, because `init?.headers` is already `undefined` when there are no headers. | Code that does nothing makes the reader wonder what case it handles. | [MDN, Optional chaining](https://developer.mozilla.org/docs/Web/JavaScript/Reference/Operators/Optional_chaining) |

Done well:

- `ApiKeyFilter` is exactly the shape the lesson asked for: the expected bytes are made once, the
  comparison is `FixedTimeEquals`, and "missing" and "wrong" get the same problem answer.
- `ApiKeyFilter.HeaderName` is the one place the header's name is written on the API side; the
  CORS policy and the test factory both use it.
- `ConfigureClient` with `base` first: all 29 existing tests send the key without a change to any
  of them.

Verdict: fixes needed

## Round 2 · 2026-12-06 · 54cec40

Checks: `dotnet build -warnaserror` ok (0 warnings) · `dotnet test` 29 passed ·
`dotnet format --verify-no-changes` ok · `npm run lint` ok · `npm run typecheck` ok ·
`npm test -- --run` 22 passed · `npm run build` ok · `npx prettier . --check` ok.

Tried with your own setup: the branch's API on 5080 with your user secrets, Vite on 5173 with your
local env file. Trial batch 19 (`Trial review a2-01`, from recipe 1155) was made for AC4 and
deleted afterwards; your batches 1 to 5 were not touched. No key was printed: keys were compared
inside a script that printed only whether they were the same.

Earlier findings:

| # | Status | How checked |
|---|---|---|
| 1 | **half fixed** | (a) done, and better than asked: the commit that added the file was folded away (`fixup`), so no commit on any branch has it (`git log --branches -S <old key>` finds nothing), and it is no longer tracked. (b) open: the user secret `App:ApiKey` is still the old key (compared in a script), so the key that was in commit `5612938` and in round 1's output still opens the API. Also, `app/api/http-client.private.env.json` is gone from disk, so `{{ApiKey}}` in `HomebrewApp.http` has no value now; make it again with the new key |
| 2 | fixed | `apiFetch.ts:6` reads `import.meta.env.VITE_API_KEY`; the built page carries the same key as the API's user secret (compared in a script); the page works (AC4 below) |
| 3 | open (nice to have) | `Program.cs:17` is still `IsNullOrEmpty` |
| 4 | fixed | the unused `using` is gone |
| 5 | fixed | `new Headers(init?.headers)` |

| AC | Met | How checked |
|---|---|---|
| AC1 | yes | the code is unchanged since round 1 apart from a removed `using`; round 1's curls and the tests cover it. With your API: no key → 401 |
| AC2 | yes | `git grep -F` for the current key finds no file; `git log --branches -S` finds no commit with the current key or the old one |
| AC3 | yes | the CORS code is unchanged since round 1, where both Tauri origins passed and another origin got no `Access-Control-Allow-Origin` |
| AC4 | yes | `/` and `/batches`: the badge reads "API ok", the five batches list. Trial batch 19's page shows its 14 steps; ticking *Strike water salts* shows 1/14 with the time; 67 over 66.5 on *saccharification rest*, Enter: "differs from plan" |

No new findings.

Verdict: fixes needed (finding 1b: change the key)

## Round 3 · 2026-12-06 · 2dee2d5

Checks: `dotnet build -warnaserror` ok (0 warnings) · `dotnet test` 29 passed ·
`dotnet format --verify-no-changes` ok. The web code is unchanged since round 2 (only
`Program.cs` changed), so round 2's web checks stand; `npm run build` was run again for the key
check below and passed.

Keys were compared inside scripts that printed only whether they were the same; none was printed.

Earlier findings:

| # | Status | How checked |
|---|---|---|
| 1 | fixed | the user secret is a new 64-character key, not the old one; `app/api/http-client.private.env.json` is back on disk with the same new key, ignored by git and not tracked; the built page carries the new key and not the old one. The branch's API (port 5090, your user secrets): new key → 200, old key → 401 `application/problem+json` |
| 2 | fixed | (round 2) |
| 3 | fixed | `Program.cs:17` is `IsNullOrWhiteSpace`; the API started with `App__ApiKey='   '` stops with *The API key 'App:ApiKey' is not set* |
| 4 | fixed | (round 2) |
| 5 | fixed | (round 2) |

| AC | Met | How checked |
|---|---|---|
| AC1 | yes | no key → 401; old key → 401 problem details; new key → 200 |
| AC2 | yes | `git grep -F` for the new key finds no file; `git log --branches -S` finds no commit with it, nor with the old key (round 2) |
| AC3 | yes | the CORS code is unchanged since round 1, where it was tried |
| AC4 | yes | tried in round 2 with the page; the page and the API now share the new key (compared in a script) |

No new findings.

Verdict: ready for tests

# Test review

## Round 1 · 2026-12-06 · 4b8d02c

Checks: `dotnet build -warnaserror` ok (0 warnings) · `dotnet test` 34 passed (29 before, plus
T1–T5) · `dotnet format --verify-no-changes` ok. No web code changed.

T1–T5 are all committed, one commit per test; T5 was committed (`4b8d02c`) while this round
ran, with the same code that was reviewed.

Break-the-code: each break was made in `app/api/` from a saved copy of the file, the five tests
run, and the copy put back; `git diff -- app/api/` was empty after every one.

| Break | Where | Failed | Message |
|---|---|---|---|
| Filter removed from the `/api` group | `Program.cs` | T1, T2 | *Expected: Unauthorized, Actual: OK* |
| Only an empty header refused (`header.Length == 0`) | `ApiKeyFilter.cs` | T2 only | *Expected: Unauthorized, Actual: OK* |
| Comparison turned around (no `!`) | `ApiKeyFilter.cs` | T3 (and T1, T2) | *Expected: OK, Actual: Unauthorized* |
| `TypedResults.Unauthorized()` instead of the problem | `ApiKeyFilter.cs` | T1, T2 | *Expected: "application/problem+json", Actual: null* |
| `X-Api-Key` left out of `WithHeaders` | `Program.cs` | T4 | *Assert.Contains() Failure: Sub-string not found* |
| `app.UseCors()` removed | `Program.cs` | T4 | *System.InvalidOperationException : The given header was not found.* |
| `AllowAnyOrigin()` instead of the list | `Program.cs` | T4, T5 | T4: *Assert.Single() Failure: The collection did not contain any matching items*; T5: *Assert.False() Failure* |
| `tauri://localhost` removed from `App:AllowedOrigins` | `appsettings.json` | T4 | *The given header was not found.* |

| Test | Behaviour | Fails when broken | Needed | Reliable |
|---|---|---|---|---|
| T1 `Request_WithoutApiKey_Returns401Problem` | AC1, no key | yes | yes | yes |
| T2 `Request_WithWrongKey_Returns401Problem` | AC1, wrong key | yes, and alone for the "only empty refused" break | yes | yes |
| T3 `Request_WithRightKey_Returns200` | AC1, right key; the control | yes | yes | yes |
| T4 `Preflight_FromTauriOrigin_IsAllowed` | AC3, allowed origin and header | yes, for four different breaks | yes | yes |
| T5 `Preflight_FromAnotherOrigin_NotAllowed` | AC3, other origin | yes | yes | yes |

The four switched `BatchEndpointsTests` still check status and content type (the
`AssertProblem` body is the two lines they had); 34 passed.

| # | Axis | Severity | Where | Finding | Why it matters | Learn more |
|---|---|---|---|---|---|---|
| 1 | Standards | should fix | `app/api.Tests/Security/CorsTests.cs:57` | `Assert.Single(values, "tauri://localhost")` is a different check from `Assert.Equal("tauri://localhost", Assert.Single(values))`, which step 7d asks for. The two-argument `Single` passes when *exactly one item equals* the value, whatever else the collection holds. Measured: `Assert.Single(new[] { "tauri://localhost", "*" }, "tauri://localhost")` passes. | Here the API never sends two values, so the test still catches every break above. But the overload reads like "the only value is X", and in a later test of a list (one batch in the answer, one step ticked) it will let extra items through without a word. `Assert.Single(collection)` returns the one item, then `Assert.Equal` checks it: "exactly one, and it is X". | [xUnit `Assert.Single`](https://api.xunit.net/v3/3.0.1/v3.3.0.1-Xunit.Assert.Single.html) |
| 2 | Standards | nice to have | `ApiKeyFilterTests.cs:15, 26, 36`, `CorsTests.cs:50, 65` | The URLs are `"api/batches"`; every other test writes `"/api/batches"`. | Both work today, because the client's base address is `http://localhost/`. A relative path without the leading `/` is resolved against the base address's path, so the two would differ if the base address ever had one. One style across the test project also makes `grep "/api/batches"` find every use. | [`HttpClient.BaseAddress`, remarks](https://learn.microsoft.com/dotnet/api/system.net.http.httpclient.baseaddress) |

Done well:

- T2's arrange removes the key and adds a wrong one, so the request carries exactly one key
  header; it is the only test that catches a filter that checks for a header but not its value.
- `CreateClientWithoutApiKey` makes the preflights the requests a browser really sends, so T4 and
  T5 also prove the key filter does not stand in a preflight's way.
- The step commits follow the lesson one by one, each green.

Verdict: fixes needed (finding 1)

## Round 2 · 2026-12-07 · ecce803

Checks: `dotnet build -warnaserror` ok (0 warnings) · `dotnet test` 34 passed ·
`dotnet format --verify-no-changes` ok. No web or API code changed since round 1.

Break-the-code for the changed assertion: `AllowAnyOrigin()` instead of the list in `Program.cs`
(from a saved copy, put back; `git diff -- app/api/` empty afterwards). T4 now fails with
*Assert.Equal() Failure: Strings differ, Expected: "tauri://localhost", Actual: "\*"*, and T5 with
*Assert.False() Failure*. After the copy went back: 34 passed.

Earlier findings:

| # | Status | How checked |
|---|---|---|
| 1 | fixed | `CorsTests.cs:19` is `Assert.Equal("tauri://localhost", Assert.Single(…))`: exactly one value, and it is the origin |
| 2 | half fixed (nice to have) | the three `GetAsync` calls in `ApiKeyFilterTests.cs` use `"/api/batches"`; the two `HttpRequestMessage`s at `CorsTests.cs:10` and `:25` still use `"api/batches"` |

No new findings.

Verdict: ready to ship (finding 2 is optional; the two remaining paths work)

## Round 3 · 2026-12-07 · c48d50e

Checks (the ship checks, run fresh on the branch): `dotnet build` ok (0 warnings) ·
`dotnet test` 34 passed · `npm run lint` ok · `npm run typecheck` ok · `npm test -- --run` 22
passed · `npm run build` ok.

Earlier findings: 2 fixed. The "fix path" commit (`3136a9e`, rewritten after round 2) also
changes `CorsTests.cs:10` and `:25` to `"/api/batches"`; every path in `api.Tests/Security/` now
starts with `/`.

No new findings.

Verdict: ready to ship
