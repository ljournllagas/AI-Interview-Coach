# Implementation Checklist

## Repository and baseline
- [ ] Create `InterviewCoach.sln` and projects per technical architecture.
- [ ] Create Next.js app and import design tokens.
- [ ] Set up GitHub Actions CI.
- [ ] Establish environment-specific secrets and configuration.

## Technical proof of concept
- [ ] Deploy the .NET 10 container to Google Cloud Run behind the Worker.
- [ ] Verify 1 GiB instance memory and cold-start profile.
- [ ] Route `/api/*` through Worker to API.
- [ ] Verify Google OIDC callback and cookie persistence after an API instance restart.
- [ ] Connect Neon pooled endpoint using Npgsql.
- [ ] Verify R2 presigned upload from browser.
- [ ] Verify Gemini paid API text call and structured output.
- [ ] Verify Gemini Live ephemeral token, browser WSS, native transcription, and reconnect.
- [ ] Run a 120-minute Live session soak test with context compression and resumption.

## Product features
- [ ] Career profile catalogue and versioned competency/rubric framework.
- [ ] Seed .NET Backend Engineer and AI Engineer profile definitions and question blueprints.
- [ ] Career profile selection in interview setup; persist profile/version snapshot per session.
- [ ] Profile-specific interview planning, evaluation, progress, and learning recommendations.
- [x] Verify that profile progress never leaks or aggregates across unrelated career paths.
- [ ] Dashboard and app shell.
- [ ] Single-account Google authentication.
- [ ] Profile and AI consent.
- [ ] JD CRUD/versioning.
- [ ] Resume upload/extraction/versioning.
- [ ] Interview setup and plan generation.
- [ ] Text interview and answer persistence.
- [x] Voice interview and transcript persistence.
- [x] Seven-day recovery and text fallback.
- [ ] Hidden evaluation and final report.
- [x] C# Monaco exercises and static AI code review.
- [ ] AI Engineer profile tests for LLM, RAG, agents, evaluation/safety, deployment, and MLOps topics.
- [x] Confirm Python coding execution/editor is not represented as an MVP capability.
- [x] History and Progress & Insights.
- [ ] Manual deletion and tombstone ledger.

## Operations and release
- [x] Monthly AI budget cap, reservations, and usage reconciliation.
- [x] Weekly pg_dump to R2 and 30-day lifecycle (workflow/script/docs shipped; owner adds `NEON_DIRECT_URL` + dedicated `BACKUP_R2_*` secrets and confirms the `backups/postgres/` 30-day R2 lifecycle rule).
- [x] Restore validation and tombstone replay.
- [x] Restore drill every six months (checklist/runbook shipped in `docs/runbooks/restore-drill.md`; owner executes and records the first drill when due).
- [x] Security tests: OIDC allowlist, CSRF, cookie flags, origin lock, upload validation, prompt injection.
- [x] Accessibility and responsive tests.
- [x] End-to-end critical path tests.
- [x] Production health and backup alerts (backup failure GitHub issues, deploy health smoke, manual `check-health.yml`; owner configures external uptime/Cloudflare/Neon alerts per `docs/setup/foundation-setup.md`).
