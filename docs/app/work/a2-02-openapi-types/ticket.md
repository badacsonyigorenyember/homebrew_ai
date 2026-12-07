# a2-02 · Types generated from the API

Stage: implementing
Branch: `a2-02-openapi-types`
Milestone: M2 · Requirements: §4 API types ([SYSTEM.md](../SYSTEM.md))
Blocked by: a2-01

## Goal
The web app's API types come from the API itself, so a change on one side breaks the build on the
other instead of failing at runtime.

## What to build
- The API writes its OpenAPI document to a file at build time (check the current .NET 10 way in the
  Microsoft docs), committed at `app/api/openapi/v1.json`.
- `npm run gen:api` in `app/web` turns that file into types with `openapi-typescript`.
- A typed client with `openapi-fetch` (same project as `openapi-typescript`) that adds the base URL
  and the key in one place.
- `useHealth` and the batch hooks (a1-07 to a1-10) use the typed client; their hand-written
  response types are deleted.

## Acceptance criteria
- **AC1** Renaming `status` in the health response and rebuilding makes `npm run typecheck` fail
  where the web app uses it (try it, then undo).
- **AC2** The generated file says at the top that it is generated, and nobody edits it by hand.
- **AC3** No `any` in the API client code.
- **AC4** The existing web tests still pass.

## Tests
Not needed: the type check is the test; the existing tests cover behaviour.

## Out of scope
- Hand-written API types.

## Notes
- SYSTEM.md §4 names `openapi-typescript`; this ticket adds its sister library `openapi-fetch` (a
  Changes line goes into SYSTEM.md when the ticket ships).

## Deviations

- 2026-12-07 · AC1: no app code reads the health answer's `status` (`HealthBadge` shows the
  query's state), so the place that fails is the fake API in `src/test/server.ts`, whose health
  handler is typed from the schema (lesson step 8).
- 2026-12-07 · `BatchStatus` is deleted with the other hand-written types: the API sends
  `status` as a plain string, so the batch list's label lookup takes any string and falls back to
  the raw value. An enum on the API side would change the EF Core mapping, which this ticket does
  not ask for.
- 2026-12-07 · Needed to make the generated types usable, found while writing the lesson: the
  API's JSON number handling becomes `Strict` (otherwise every number is typed `number | string`),
  and `package.json` gets an `overrides` entry, because `openapi-typescript` 7.13.0 declares
  TypeScript `^5.x` as its peer and the project uses `~6.0.3`.
