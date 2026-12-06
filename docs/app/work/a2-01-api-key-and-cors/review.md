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
