# Spike 06 — Sign-in

**Requirement:** R8

## Pass criteria

> Spike: Sign-in. Google sign-in works on the `workers.dev` URL. After the API instance restarts (deploy a new Cloud Run revision),
> the same browser stays signed in, because the Data Protection key ring is persisted.

## Result: PASS (2026-12-12)

## Measured

- Google sign-in succeeds on `workers.dev`: yes, after the fix that keeps Google's claim names (`MapInboundClaims = false`). Before it, every sign-in was denied as `not_allowed`, because `email` was renamed to `ClaimTypes.Email`.
- Same browser still signed in after a new Cloud Run revision: yes. Signed in at 04:53 UTC on revision 00003; `/auth/me` still showed the email after revisions 00004 and 00005.
- Key ring rows present in `data_protection_keys`: 1

## Choices

- Key ring storage: `data_protection_keys`, encrypted with `DataProtection__KeyEncryptionKey`

## Notes

Prerequisites: `docs/setup/foundation-setup.md` items 5, 7 and 9. `GET /auth/me` is the probe:
it returns the signed-in email before and after the restart.
