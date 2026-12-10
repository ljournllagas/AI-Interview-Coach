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
> - `/api/*`, `/auth/*` and `/health/*` forwarded to the Container
>
> OpenNext is tried first. Another adapter is tried only if OpenNext fails a check.

## Result: PENDING

## Measured

- [ ] Server-rendered page renders on `workers.dev`
- [ ] Server Component reads data from the API
- [ ] Static assets load
- [ ] An auth cookie set by the API reaches the browser and is sent back on later requests
- [ ] `/api/*`, `/auth/*` and `/health/*` are forwarded to the Container

## Choices

- Adapter: `@opennextjs/cloudflare` first; another adapter only if a check above fails

## Notes

Prerequisites: `docs/setup/foundation-setup.md` items 1, 5, 8 and 9. Record any failing check
verbatim, with the adapter tried, before switching.
