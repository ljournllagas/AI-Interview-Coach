# Architecture Decision Log

**Version:** 2.4.0 | **Date:** 16 December 2026

| ID | Decision | Status / Notes |
|---|---|---|
| D-001 | Single user only | Confirmed. One configured Google email; no registration, invitations, roles, tenants, or user management. |
| D-002 | Frontend | Next.js + React + TypeScript; Tailwind CSS + shadcn/ui; Monaco Editor. |
| D-003 | Frontend hosting | Cloudflare Workers. Adapter is a release-gated implementation choice: vinext is Cloudflare's current recommendation but beta; OpenNext has broad support. |
| D-004 | Backend | ASP.NET Core Web API on .NET 10 LTS. ~~In Cloudflare Containers.~~ Hosting superseded by D-050. |
| D-005 | Database | Neon PostgreSQL; Singapore region if available. |
| D-006 | File storage | Cloudflare R2; browser direct uploads via presigned URLs. |
| D-007 | AI provider | Google Gemini Developer API only in MVP. |
| D-008 | Model routing | Economy model for documents/routine tasks; stronger model for interview reasoning, follow-ups, code review, and evaluation; Gemini Live for voice. IDs config-driven. |
| D-009 | Voice transport | Browser connects directly to Gemini Live using short-lived ephemeral credentials issued by ASP.NET Core. |
| D-010 | Voice persistence | Store text transcripts; no application-side raw audio recordings. Disclose temporary provider-side Live session state when resumption is enabled. |
| D-011 | Voice recovery | App resume within 7 days; use provider session resumption only while valid, then rebuild from persisted transcript/summary. |
| D-012 | Interview duration | Maximum 120 minutes; warn at 90 minutes. |
| D-013 | Interview orchestration | Backend prepares plan/objectives/rubric/bounds; Gemini dynamically generates questions and follow-ups. |
| D-014 | Evaluation | Continuous hidden per-answer evaluation; reveal scores and coaching after interview. Rubric is versioned. |
| D-015 | Coding | Monaco + C#; Gemini code review only. No code execution in MVP. |
| D-016 | Document processing | Local .NET PDF/DOCX extraction, Gemini semantic analysis, cache approved output, manual correction fallback. |
| D-017 | Data retention | All interview history, transcripts, feedback, resumes, and JDs retained indefinitely until manual deletion. |
| D-018 | Backups | Weekly database backup, 30-day retention, no PITR dependency; same R2 bucket under separate prefix; manual restore test every six months. |
| D-019 | Backup/deletion | Keep minimal deletion tombstones in separate R2 prefix and replay after restore to prevent resurrection. |
| D-020 | Authentication | Google OIDC restricted to one verified allowlisted email; secure HTTP-only cookie. |
| D-021 | Backend architecture | Modular monolith/Clean Architecture; EF Core DbContext; no generic repository. |
| D-022 | Real-time app API | REST only in MVP. No SignalR because voice goes direct to Gemini and persistence is REST. |
| D-023 | Background work | In-process BackgroundService for short retryable work; no dedicated worker or queue. Weekly backup uses GitHub Actions schedule. |
| D-024 | AI budget | ₱500–₱1,000/month, warning at 80%, app-side hard stop for new work, reserve active interview spend. |
| D-025 | Monitoring | Basic uptime, CPU, memory, API errors, health checks, backup status, and AI budget. |
| D-026 | Security | Platform encryption at rest + selective AES-256-GCM field encryption where justified; no malware scanning in MVP. |
| D-027 | Design | Fluent Blue `#0F6CBD`, Segoe UI, neutral surfaces, light/dark/System, workspace shell, WCAG 2.2 AA. |
| D-028 | Time | Store UTC; display and monthly budget reset use Asia/Manila. |
| D-029 | Career profiles | Shared data-driven interview engine; two complete MVP profiles: .NET Backend Engineer and AI Engineer. |
| D-030 | Competencies and rubrics | Version profile-specific competencies, skill mappings, question blueprints, and rubric weights; snapshot them per session. |
| D-031 | Profile progress | Maintain independent skill/progress history per career profile; shared skills require explicit mappings. |
| D-032 | Future profiles | Solutions/Cloud Architect and Machine Learning Engineer are planned, not selectable until complete profile definitions pass acceptance tests. |
| D-033 | Python coding | C# remains the MVP editor language. AI Engineer interviews can discuss Python concepts/snippets, but dedicated Python editor/execution is deferred. |
| D-034 | Rubric per Career Profile | Every published Career Profile version carries its own Rubric; no global fallback. v1 of both MVP profiles deliberately uses 35/25/20/10/10. Rubric has its own version, bumped only when dimensions, weights or anchors change. |
| D-035 | Vocabulary | `GLOSSARY.md` is canonical. Career Profile vs Developer Profile (never bare "profile"; API `/developer-profile`). Interview (entity) vs Live Session (one Gemini connection). Mode = Interview/Learning; Channel = Text/Voice (replaces `inputMode`). |
| D-036 | Spec approach | One formal spec per roadmap phase, starting with Phase 1. Seed content (competency keys, skills, mappings, anchors, level expectations, blueprints) is drafted by Claude and reviewed by the owner before the Phase 1 spec is approved. |
| D-037 | Job descriptions | JD is optional for an Interview; without one the plan uses the Career Profile's default coverage. JDs are pasted text only. Target role/title is optional free text, defaulting to JD title or Career Profile name. |
| D-038 | AI-assessed level | Starts at Mid-level and may move openly; the report records the Assessed Level and scores against it. Excluded from trends. Baseline Interview = AI-assessed, 30 minutes, user-chosen Channel. |
| D-039 | Duration | Counts active time (pauses excluded). Wrap-up ~3 minutes before the limit; hard end at the limit; no extension in MVP. 90-minute warning only when Duration > 90. Short Interviews cover a weighted competency subset, preferring least-recent evidence. |
| D-040 | Interview lifecycle | Paused/Interrupted count as the one active Interview and block new ones. 7-day resume window from last checkpoint. Reservation released on pause, re-reserved on resume (blocked if insufficient). After 7 days → Expired (readable, not resumable, can still be Ended). Ended always gets a report (partial coverage flagged); Abandoned gets none. |
| D-041 | Learning Mode evidence | Learning Mode Interviews get a full report but never change Proficiency and are excluded from trends. Hinted Answers are flagged. |
| D-042 | Voice adaptation | Gemini Live asks questions from a plan-derived system instruction (no rubric). Backend evaluates persisted turns asynchronously; Directives are injected as context and steer later topic changes, never blocking. ~~Monaco available in voice~~ Coding exercises are text-channel only (D-065); code is reviewed statically via REST. See `adr/0002-async-voice-directives.md`. Whether ephemeral tokens can lock the system instruction is a Phase 0 spike item. |
| D-043 | Text turns | Turn generator answers immediately (including follow-ups); evaluation runs in parallel; its Directive applies one turn later. |
| D-044 | Document extraction | No approve step; saved user edits become the cached analysis. Correcting extracted text creates a new version only if the current version was used by an Interview (copy-on-write). |
| D-045 | Proficiency | Separate level-independent per-skill label from the evaluator, not derived from rubric scores. Changes only after ≥3 Qualifying Assessments from ≥2 Interviews; new label = median of last 3. See `adr/0001-proficiency-separate-from-rubric-score.md`. |
| D-046 | Deployment | No hosted dev or staging. Merge to `main` runs CI only; production deploys via manual `workflow_dispatch` of the Deploy workflow from `main` (works on any GitHub plan for a private repo). Dev = localhost + Neon dev branch. |
| D-047 | Comparable Interviews | Same Career Profile, Target Level and Rubric version, Interview Mode. Others labelled "not comparable", never trended. |
| D-048 | Discovered Skills | Added automatically after name/alias normalization, marked discovered; user can merge or hide. No approval queue. |
| D-049 | No readiness score | "Readiness" dropped from MVP; progress = Proficiency per skill + Comparable Interview score trend. |
| D-050 | Free hosting | Cloudflare Workers Free hosts Next.js and proxies `/api/*`, `/auth/*`, `/health/*` to the API on Google Cloud Run (`asia-southeast1`, scale to zero, max 1 instance), because Containers need Workers Paid. The public Cloud Run URL is locked by a shared-secret `X-Origin-Auth` header. Secrets are GitHub Actions secrets passed to Cloud Run env vars; deploys use a service-account key and `gcloud run deploy --source`. Rate limiting is removed (single user behind Google sign-in, an email allowlist and the origin lock); the public-origin redirect rule stays. See `superpowers/specs/2026-12-12-cloudflare-free-hosting-design.md`. |
| D-051 | Next.js adapter | `@opennextjs/cloudflare`, with `cacheComponents` off: Cache Components hung every page on workerd. Spike 02 passed on it (`docs/spikes/02-nextjs-adapter.md`). |
| D-052 | Gemini text models | `gemini.text.economy` = `gemini-3.5-flash-lite`; `gemini.text.reasoning` = `gemini-4-hydrogen`; rate card `2026-12-12`. `gemini-3.8-flash` rejected: 503 high demand on 2 of 3 calls and a price doubling on 2027-01-01. See `docs/spikes/05-gemini-text.md`. |
| D-053 | Cloud Run instance | 1 vCPU, 1 GiB, min 0 / max 1; measured idle memory about 140–180 MiB and cold start 2.7–4.0 s (`docs/spikes/01-container.md`). |
| D-054 | UI visual direction | "Signal Studio": Signal Mint accent (`#04785A` light / `#3DEBB0` dark) replaces Fluent Blue; Inter for UI and Space Grotesk for headings and metric numerals; the animated waveform/orb motif stands for the live coaching signal. Extracted from the Vox Mode dashboard shot by Rakibul Ism and the AI Interview Coach shot by NICKELFOX on Dribbble, not copied. The motif is decorative and stops under `prefers-reduced-motion`. Tokens stay in `docs/design-tokens.json`; see `docs/DESIGN_SYSTEM.md`. |
| D-055 | Live token constraints | Ephemeral tokens lock the model, server-side system instruction, AUDIO response modality, input/output transcription, context-window compression and session resumption via `bidiGenerateContentSetup` (`uses: 1`, 30-minute expiry, 5-minute new-session window). The browser uses the constrained socket method `BidiGenerateContentConstrained` with `{"setup":{}}`; the ordinary method rejects ephemeral tokens (1008). The resumption handle lives only in client memory. |
| D-056 | Voice client ownership | The browser owns the Live socket: PCM mic capture/playback, turn mapping, reconnect with backoff, partial segment posts, and text fallback. The server persists segments, materializes Turns through the Phase 1 evaluation/report pipeline, and steers later turns with a short background note (`turnComplete: false`) that never carries directive notes, rubric, weights or scores. |
| D-057 | Transcript segments | Voice text persists as ordered segments (`interview_transcript_segments`, unique per interview segment id, cascade delete) materialized into Turns with `questionType = live_voice` and `isFollowUp = false`. Replay is idempotent; partials never downgrade a final segment; answers arriving before their question attach on creation. |
| D-058 | Steering lag | The competency steered for Turn N uses the newest directive with sequence ≤ N−2 (one completed turn of lag), for both the Live instruction and the text generation path. A fresh directive from the just-answered Turn never steers the immediately following Turn. |
| D-059 | Voice consent | Voice consent is a separate, versioned consent (`2026-12-13`) with its own accept/withdraw surface and audit events. It gates voice creation start and Live token issuance; withdrawing it stops new voice sessions but keeps transcripts and text continuation available. |
| D-060 | Live budget | Voice reservations price from the Live rate card (audio input $3.00/1M, output $12.00/1M for `gemini-4-live`) at 1500 input / 750 output tokens per minute. Live usage is one ledger row per client usage id under `interview:<id>:live:` and counts toward the reservation; an overrun pauses with `pausedReason = budget`. |
| D-061 | Continue in text | An active voice interview can flip to the text channel in place: generate first (opening or next Turn as needed), then one conditional flip writes the channel and any generated Turn together. On AI failure nothing flips, so the client can retry; paused voice interviews resume first. |
| D-062 | Plain-language prompts | Interview questions, improved answers and report narrative use shared plain-language rules: sentences of at most 20 words, one idea per sentence, active voice, common words, one question per turn, explained technical terms, no idioms. Prompt versions bump to `voice-live-2`, `interview-turn-3`, `answer-eval-2` and `report-2`; stored interviews keep their original versions. |
| D-063 | Prompt context caps | Text turn prompts cap historical questions at 500 and answers at 800 characters and share a 2,500-character document-analysis budget; the newest answer stays in full and the report prompt stays untrimmed. |
| D-064 | Microphone gate | The voice client sends microphone frames only while RMS is above 0.012 or within a 2000 ms hold after speech, and stops sending while the tab is hidden; no reconnect or server change is involved. |
| D-065 | Coding exercises | Optional `codeWriting` fifth question type is allowed only on profiles declaring the C# static-review capability; `.NET Backend Engineer` v2 adds it at 0.20 per level while v1 and AI Engineer v1 stay unchanged. Coding exercises are text-channel only: voice plans remove `codeWriting` and renormalize the remaining four shares; voice stays `voice-live-2`. A browser-only Monaco C# editor enforces the 20,000-character cap and discloses "Static review only — your code is not compiled or run, and tests are not executed." Evaluation, report and turn prompts statically review code (including code in a `live_voice` turn and AI Engineer Python snippets discussed as text); no compiler, execution or test runner exists in MVP, and there is no Python editor. Prompt versions bump to `interview-turn-4`, `answer-eval-3` and `report-3`. See `superpowers/specs/2026-12-16-phase-3-coding-and-progress-design.md`. |
| D-066 | Skill assessments and proficiency | AI `skill_assessments` rows come only from Evaluations, mapped to the interview's exact profile version competency skills, and are replaced per Turn on re-evaluation; manual rows are append-only with a required explanation and never count as AI evidence. Proficiency is the newest manual row, else the median of the latest 3 qualifying AI rows from at least 2 Interviews (low-confidence and Learning Mode rows are stored but not qualifying); confidence is stored as a `low`/`medium`/`high` label. Historical evaluations are not backfilled, so skills start as "Not yet assessed". Discovered-skill auto-add/merge/hide remains deferred beyond Phase 3. |
| D-067 | Progress and learning recommendations | Progress and learning-recommendation APIs are scoped to the current published profile's `career_profile_id` with no shared-skill copying. Report comparable lists and `/progress/overview` share the rule that only an ended Interview whose latest report attempt is completed with a numeric overall counts; comparable cohorts require same profile, target level, rubric version and Interview Mode, excluding `ai_assessed`, and a delta requires two comparable reports. Recommendations from completed reports are tagged to planned competency/optional mapped skill, normalized, deduplicated per profile by a UTF-8 SHA-256 key over lowercased trimmed competency, skill and whitespace-collapsed title, and materialized transactionally with report completion; recurrence counts distinct source Interviews in `learning_recommendation_sources`, completed recommendations reactivate on recurrence, same-Interview retries are no-ops, and `POST /learning-recommendations/{id}/complete?careerProfileKey=` is idempotent and profile-scoped. |
| D-068 | UI v4 Stagecraft | Design system v4.0.0 keeps Signal Mint and rebuilds the shell and key surfaces as "Signal Studio / Stagecraft": ink studio rail, lit dark stage panels in both themes, Bricolage Grotesque display face (free, SIL OFL), paper `#F3F4EE` light canvas, 12/20/24px control/card/dialog radii, bento dashboard, single booking-sheet New Interview with dark session pass, stage score card on Progress, and a floating-card sign-in still-life. Only free/open resources are used (Google Fonts, Lucide, no paid assets or new runtime dependencies). Inspiration came from revisiting One Design, Libraries.dev, BoardUI, affectUI, HorizonX, Inspora and Appllama; the connected Dribbble MCP server supplies design-shot search. See `docs/DESIGN_SYSTEM.md` and `docs/design/2026-12-16-ui-ux-revisit.md`. |
| D-069 | Practice Drills | A Practice Drill is a separate `practice_drills` row for one re-attempt of a graded question from an ended Interview; it snapshots the question, competency and levels, stores one answer and normalized Evaluation JSON (Directive discarded), and never appears in Interview history, reports, comparable trends, Progress or budget reservations and writes no skill assessments. Answers persist before the AI call; evaluation uses the current Evaluation prompts and Rubric snapshot under operation id `practice-drill:<drillId>:eval:<answerId>:gen:<hex8>` with the provider and usage ledger in a child DI scope so usage rows survive a rolled-back evaluation lock transaction; a row-lock serializes concurrent evaluations and same-answerId replays ignore text. Deleting the source Interview cascades to its drills and `DELETE /data` removes them through the Interview cascade. See `docs/superpowers/specs/2026-12-16-practice-drills-design.md`. |

## Important technical qualifications

### 0. Career specialization is data-driven
The interview engine is shared across career paths. Profile-specific competencies, question blueprints, rubric weights, and skill mappings are versioned reference data and are snapshotted on each interview. This avoids hardcoded role branching and preserves historical comparability. The first two published profiles are .NET Backend Engineer and AI Engineer. Solutions/Cloud Architect and Machine Learning Engineer remain planned profiles until their definitions and tests are complete.

AI Engineer interviews cover conceptual, scenario, architecture, RAG/agent design, model evaluation/safety, deployment, and MLOps topics in MVP. C# remains the only dedicated coding-editor language in MVP; Python snippets may be discussed as text, but no Python editor or code execution is promised.

### 1. Seven-day app recovery is not seven-day Gemini session resumption
Current Gemini Live documentation describes provider resumption tokens valid for about two hours after session termination. The application retains transcript/summary for seven days and rebuilds a fresh Live session after the provider handle expires.

### 2. No app audio recording is not the same as no provider-side transient audio state
Gemini Live session resumption may temporarily retain session context including audio prompts and model outputs on Google's systems. Consent must disclose this. If the requirement becomes zero audio retention anywhere, disable provider session resumption and accept reduced continuity.

### 3. Cloud Run hosting behind a Worker requires a proof of concept
Cloud Run runs any Dockerfile-built image, but this app reaches it through a Cloudflare Worker `fetch()` proxy rather than a private binding (D-050). Build and test the official .NET 10 Linux image on Cloud Run, memory use, cold start, health checks, Npgsql connectivity to Neon Singapore, the OIDC redirect and cookie round trip through the proxy, the origin lock, and deployment before committing to production. Workers Free's 10 ms CPU limit per request must be watched for server-rendered pages.

### 4. Next.js adapter is not locked to a beta
Cloudflare recommends vinext for new Workers deployments but identifies it as beta. Keep standard Next.js and choose the adapter after compatibility tests. Do not couple app logic to the adapter.

### 5. AI budget is enforced at application level
The app can reserve, estimate, and stop new requests, but provider invoice timing, pricing changes, context accounting, and usage metadata mean it cannot guarantee an exact external bill cap. Configure provider quotas/alerts too.

## Official references checked 10 Dec 2026

- Cloudflare Next.js guide: https://developers.cloudflare.com/workers/framework-guides/web-apps/nextjs/
- Cloudflare OpenNext guide: https://developers.cloudflare.com/workers/framework-guides/web-apps/opennext/
- Cloudflare Workers limits (checked 12 Dec 2026): https://developers.cloudflare.com/workers/platform/limits/
- Google Cloud Run pricing and free tier: https://cloud.google.com/run/pricing
- Cloudflare Workers pricing: https://developers.cloudflare.com/workers/platform/pricing/
- Cloudflare R2 pricing: https://developers.cloudflare.com/r2/pricing/
- Gemini Live overview: https://ai.google.dev/gemini-api/docs/live
- Gemini Live ephemeral tokens: https://ai.google.dev/gemini-api/docs/live-api/ephemeral-tokens
- Gemini Live WebSocket guide: https://ai.google.dev/gemini-api/docs/live-api/get-started-websocket
- Gemini Live session management: https://ai.google.dev/gemini-api/docs/live-session
- Gemini pricing: https://ai.google.dev/gemini-api/docs/pricing/
- Neon pricing: https://neon.com/pricing
- Neon regional latency dashboard: https://neon.com/demos/regional-latency
