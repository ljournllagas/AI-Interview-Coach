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
- [ ] Verify that profile progress never leaks or aggregates across unrelated career paths.
- [ ] Dashboard and app shell.
- [ ] Single-account Google authentication.
- [ ] Profile and AI consent.
- [ ] JD CRUD/versioning.
- [ ] Resume upload/extraction/versioning.
- [ ] Interview setup and plan generation.
- [ ] Text interview and answer persistence.
- [ ] Voice interview and transcript persistence.
- [ ] Seven-day recovery and text fallback.
- [ ] Hidden evaluation and final report.
- [ ] C# Monaco exercises and static AI code review.
- [ ] AI Engineer profile tests for LLM, RAG, agents, evaluation/safety, deployment, and MLOps topics.
- [ ] Confirm Python coding execution/editor is not represented as an MVP capability.
- [ ] History and Progress & Insights.
- [ ] Manual deletion and tombstone ledger.

## Operations and release
- [ ] Monthly AI budget cap, reservations, and usage reconciliation.
- [ ] Weekly pg_dump to R2 and 30-day lifecycle.
- [ ] Restore validation and tombstone replay.
- [ ] Restore drill every six months.
- [ ] Security tests: OIDC allowlist, CSRF, cookie flags, origin lock, upload validation, prompt injection.
- [ ] Accessibility and responsive tests.
- [ ] End-to-end critical path tests.
- [ ] Production health and backup alerts.
