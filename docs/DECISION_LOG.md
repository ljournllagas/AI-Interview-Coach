# Architecture Decision Log

**Version:** 2.1.0 | **Date:** 10 December 2026

| ID | Decision | Status / Notes |
|---|---|---|
| D-001 | Single user only | Confirmed. One configured Google email; no registration, invitations, roles, tenants, or user management. |
| D-002 | Frontend | Next.js + React + TypeScript; Tailwind CSS + shadcn/ui; Monaco Editor. |
| D-003 | Frontend hosting | Cloudflare Workers. Adapter is a release-gated implementation choice: vinext is Cloudflare's current recommendation but beta; OpenNext has broad support. |
| D-004 | Backend | ASP.NET Core Web API on .NET 10 LTS in Cloudflare Containers. |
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

## Important technical qualifications

### 0. Career specialization is data-driven
The interview engine is shared across career paths. Profile-specific competencies, question blueprints, rubric weights, and skill mappings are versioned reference data and are snapshotted on each interview. This avoids hardcoded role branching and preserves historical comparability. The first two published profiles are .NET Backend Engineer and AI Engineer. Solutions/Cloud Architect and Machine Learning Engineer remain planned profiles until their definitions and tests are complete.

AI Engineer interviews cover conceptual, scenario, architecture, RAG/agent design, model evaluation/safety, deployment, and MLOps topics in MVP. C# remains the only dedicated coding-editor language in MVP; Python snippets may be discussed as text, but no Python editor or code execution is promised.

### 1. Seven-day app recovery is not seven-day Gemini session resumption
Current Gemini Live documentation describes provider resumption tokens valid for about two hours after session termination. The application retains transcript/summary for seven days and rebuilds a fresh Live session after the provider handle expires.

### 2. No app audio recording is not the same as no provider-side transient audio state
Gemini Live session resumption may temporarily retain session context including audio prompts and model outputs on Google's systems. Consent must disclose this. If the requirement becomes zero audio retention anywhere, disable provider session resumption and accept reduced continuity.

### 3. Cloudflare Container hosting requires a .NET proof of concept
Cloudflare Containers accepts Dockerfile-built images and documents HTTP/WebSocket forwarding. The product docs do not constitute a Microsoft .NET-specific managed hosting guarantee. Build and test the official .NET 10 Linux container image, memory use, cold start, health checks, Npgsql connectivity, and deployment before committing to production.

### 4. Next.js adapter is not locked to a beta
Cloudflare recommends vinext for new Workers deployments but identifies it as beta. Keep standard Next.js and choose the adapter after compatibility tests. Do not couple app logic to the adapter.

### 5. AI budget is enforced at application level
The app can reserve, estimate, and stop new requests, but provider invoice timing, pricing changes, context accounting, and usage metadata mean it cannot guarantee an exact external bill cap. Configure provider quotas/alerts too.

## Official references checked 10 Dec 2026

- Cloudflare Next.js guide: https://developers.cloudflare.com/workers/framework-guides/web-apps/nextjs/
- Cloudflare OpenNext guide: https://developers.cloudflare.com/workers/framework-guides/web-apps/opennext/
- Cloudflare Containers limits: https://developers.cloudflare.com/containers/platform/limits/
- Cloudflare Containers pricing: https://developers.cloudflare.com/containers/platform/pricing/
- Cloudflare Container WebSocket example: https://developers.cloudflare.com/containers/examples/websocket/
- Cloudflare Workers pricing: https://developers.cloudflare.com/workers/platform/pricing/
- Cloudflare R2 pricing: https://developers.cloudflare.com/r2/pricing/
- Gemini Live overview: https://ai.google.dev/gemini-api/docs/live
- Gemini Live ephemeral tokens: https://ai.google.dev/gemini-api/docs/live-api/ephemeral-tokens
- Gemini Live WebSocket guide: https://ai.google.dev/gemini-api/docs/live-api/get-started-websocket
- Gemini Live session management: https://ai.google.dev/gemini-api/docs/live-session
- Gemini pricing: https://ai.google.dev/gemini-api/docs/pricing/
- Neon pricing: https://neon.com/pricing
- Neon regional latency dashboard: https://neon.com/demos/regional-latency
