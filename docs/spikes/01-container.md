# Spike 01 — API hosting

**Requirement:** R3

## Pass criteria

> Spike: API hosting. The API image (the repo's `Dockerfile`, official .NET 10 ASP.NET
> runtime image) runs on Google Cloud Run in `asia-southeast1`. `/health/live` and
> `/health/ready` answer through the Worker on the `workers.dev` URL with the deployed SHA. A
> direct call to the `*.run.app` URL without the `X-Origin-Auth` header gets `403`. The record
> includes idle memory and cold-start time to ready.
>
> *(Amended by 2026-12-12-cloudflare-free-hosting: was a Cloudflare Container.)*

## Result: PENDING

## Measured

- Idle memory: pending
- Cold start to ready: pending
- Direct `*.run.app` call without the header returns 403: pending

## Choices

- Cloud Run: 1 vCPU, 1 GiB, min 0 / max 1 instances (change only if the measured idle memory does not fit)
- Runtime image: the official .NET 10 ASP.NET runtime image (exact tag to be recorded here)

## Notes

Prerequisites: `docs/setup/foundation-setup.md` items 1, 4, 8 and 9.
