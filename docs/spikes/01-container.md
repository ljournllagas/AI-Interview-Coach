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

## Result: PASS (2026-12-12)

## Measured

- Idle memory: 14–18% of 1 GiB (about 140–180 MiB), Cloud Monitoring `container/memory/utilizations`, revisions 00001–00004
- Cold start to ready: 2.7–4.0 s (`container/startup_latencies`: 3.39, 3.98, 3.75, 2.70 s)
- Direct `*.run.app` call without the header returns 403: yes (`/health/live` → 403)
- `/health/live` and `/health/ready` through the Worker report the deployed SHA: yes (`f52cf15`, ready with database and config `ok`)

## Choices

- Cloud Run: 1 vCPU, 1 GiB, min 0 / max 1 instances (idle memory fits with wide margin)
- Runtime image: `mcr.microsoft.com/dotnet/aspnet:10.0` (built by Cloud Build from the repo `Dockerfile`)

## Notes

Prerequisites: `docs/setup/foundation-setup.md` items 1, 4, 8 and 9.
