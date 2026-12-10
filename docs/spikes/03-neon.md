# Spike 03 — Neon

**Requirement:** R5

## Pass criteria

> Spike: Neon. An EF Core migration bundle, run over the direct connection, applies
> migrations; this is the same path R37 uses in production. The deployed API, connected over
> the pooled connection, then serves `/health/ready` reporting the database as ready. A manual
> `pg_dump` over the direct connection succeeds. The API never applies migrations itself, at
> startup or otherwise.

## Result: PENDING

## Measured

- Migration bundle applied migrations over the direct connection: pending
- `/health/ready` on the deployed API, pooled connection: pending
- `pg_dump` over the direct connection: pending
- `__EFMigrationsHistory` absent before the bundle ran (the API did not migrate): pending

## Choices

- Connection modes: pooled for the API, direct for the migration bundle and `pg_dump`

## Notes

Prerequisites: `docs/setup/foundation-setup.md` items 4, 8 and 9.
