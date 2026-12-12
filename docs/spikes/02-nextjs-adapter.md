# Spike 02 — Next.js adapter

**Requirement:** R4

## Pass criteria

> Spike: Next.js adapter. The Next.js App Router app is deployed to the same Worker on
> `workers.dev` and must pass all of these:
>
> - a server-rendered page
> - a Server Component that reads data from the API
> - static assets
> - an auth cookie set by the API that reaches the browser and is sent back on later requests
> - `/api/*`, `/auth/*` and `/health/*` forwarded to the API on Cloud Run
> - the Worker bundle within the Workers Free 3 MB gzip limit
>
> OpenNext is tried first. Another adapter is tried only if OpenNext fails a check.

## Result: PASS (2026-12-12), OpenNext

## Measured

- [x] Server-rendered page renders on `workers.dev` (`/signin` 200)
- [x] Server Component reads data from the API (the Dashboard renders from `/api/v1/bootstrap` once signed in)
- [x] Static assets load (`/_next/static/chunks/*.css` 200 `text/css`)
- [x] An auth cookie set by the API reaches the browser and is sent back on later requests (`/auth/me` shows the email)
- [x] `/api/*`, `/auth/*` and `/health/*` are forwarded to the API on Cloud Run (`/api/v1/bootstrap` 401 signed out, `/auth/login` 302 to Google, `/health/live` 200)
- [x] Worker bundle within 3 MB gzip (1209 KiB gzip in the CI deploy of `f52cf15`)

## Choices

- Adapter: `@opennextjs/cloudflare` (passed every check; no other adapter tried)
- `cacheComponents` is off. With it on, every page hung on workerd ("Worker's code had hung", error 1101) after the warning "Next.js cannot guarantee that Cache Components will run as expected due to the current runtime's implementation of setTimeout()". The `instant` route exports went with it, since they require Cache Components.

## Notes

Prerequisites: `docs/setup/foundation-setup.md` items 1, 5, 8 and 9. Record any failing check
verbatim, with the adapter tried, before switching.
