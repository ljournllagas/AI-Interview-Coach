# Spike 03 — Neon

**Requirement:** R5

## Pass criteria

> Spike: Neon. An EF Core migration bundle, run over the direct connection, applies
> migrations; this is the same path R37 uses in production. The deployed API, connected over
> the pooled connection, then serves `/health/ready` reporting the database as ready. A manual
> `pg_dump` over the direct connection succeeds. The API never applies migrations itself, at
> startup or otherwise.

## Result: PASS (2026-12-12)

## Measured

- Migration bundle applied migrations over the direct connection: yes, `20261210074759_InitialFoundation` in deploy run 48928040399 (the linux-x64 bundle needed `dotnet restore -r linux-x64` first, NETSDK1004)
- `/health/ready` on the deployed API, pooled connection: database `ok`
- `pg_dump` over the direct connection: succeeded (`postgres:18` client, 6 tables in the schema dump)
- `__EFMigrationsHistory` absent before the bundle ran (the API did not migrate): the API was first deployed after the bundle ran (run 48927746163 failed before the API step), and no code path calls `Migrate()`

## Choices

- Connection modes: pooled for the API, direct for the migration bundle and `pg_dump`
- Project `winter-poetry-67185116` (aws-ap-southeast-1, Postgres 18): branch `production` for prod, `dev` for local

## Notes

Prerequisites: `docs/setup/foundation-setup.md` items 4, 8 and 9.
