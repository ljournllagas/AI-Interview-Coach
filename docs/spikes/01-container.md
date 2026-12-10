# Spike 01 — Container

**Requirement:** R3

## Pass criteria

> Spike: Container. The .NET 10 API runs as a single Cloudflare Container instance (type
> `basic`) on the official .NET 10 ASP.NET runtime image. It serves `/health/live` and
> `/health/ready` through the Worker on the `workers.dev` URL. The record includes idle
> memory, cold-start time to ready, and confirmation that the Container cannot be reached
> except through the Worker.

## Result: PENDING

## Measured

- Idle memory: pending
- Cold start to ready: pending
- Unreachable except through the Worker: pending

## Choices

- Instance type: `basic` (planned; change only if the measured idle memory does not fit)
- Runtime image: the official .NET 10 ASP.NET runtime image (exact tag to be recorded here)

## Notes

Prerequisites: `docs/setup/foundation-setup.md` items 1, 4, 8 and 9.
