# Spike 06 — Sign-in

**Requirement:** R8

## Pass criteria

> Spike: Sign-in. Google sign-in works on the `workers.dev` URL. After the API instance restarts (deploy a new Cloud Run revision),
> the same browser stays signed in, because the Data Protection key ring is persisted.

## Result: PENDING

## Measured

- Google sign-in succeeds on `workers.dev`: pending
- Same browser still signed in after a new Cloud Run revision: pending
- Key ring rows present in `data_protection_keys`: pending

## Choices

- Key ring storage: `data_protection_keys`, encrypted with `DataProtection__KeyEncryptionKey`

## Notes

Prerequisites: `docs/setup/foundation-setup.md` items 5, 7 and 9. `GET /auth/me` is the probe:
it returns the signed-in email before and after the restart.
