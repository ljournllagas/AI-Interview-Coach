# Technical Architecture

**Version:** 2.3.0 | **Architecture style:** Multi-user modular monolith + managed services

## 1. Architecture goals

- Optimize for one private user, not a future SaaS platform.
- Preserve the selected .NET backend and Next.js frontend.
- Minimize always-on services and operational burden.
- Keep AI provider calls behind backend application services, except the approved direct browser-to-Gemini Live audio connection.
- Make interview persistence and recovery reliable.
- Make costs observable and bounded at the application layer.

## 2. High-level topology

```mermaid
flowchart TB
  B[Browser: Next.js + React + TypeScript]
  W[Cloudflare Worker: frontend + same-origin routing]
  C[Google Cloud Run: ASP.NET Core 10 Web API]
  DB[(Neon PostgreSQL)]
  R2[(Cloudflare R2: documents, backups, deletion ledger)]
  G[Google Gemini Developer API]
  GL[Gemini Live API]
  GH[GitHub Actions: CI/CD + weekly pg_dump]

  B --> W
  W --> C
  C --> DB
  C --> R2
  C --> G
  C -->|issue short-lived ephemeral token| B
  B <-->|direct WSS audio + transcripts| GL
  B -->|transcript / answer / heartbeat REST| W
  GH -->|weekly encrypted dump| R2
  GH -->|deploy| W
  GH -->|deploy from source| C
```

The browser never receives the permanent Gemini API key. The backend creates a short-lived ephemeral token for the direct Live API connection. Text model calls, plan generation, document semantic extraction, answer evaluation, and final report generation run through ASP.NET Core.

## 3. Component responsibilities

### Next.js frontend on Cloudflare Workers
- App shell, dashboard, setup, interview workspace, Monaco Editor, interview history at `/interviews`, progress, settings.
- There is no separate History page: `/interviews` is the full history list (status and Career Profile filters) and `/interviews/[id]` is the transcript and report view, including the Delete action on a closed Interview.
- Google sign-in initiation and same-origin API access.
- Browser microphone capture and audio playback for Gemini Live.
- Live transcript display and incremental transcript persistence.
- Draft preservation and reconnection UX.
- Use server components for static/initial page data where useful; client components for interview workspace, Monaco, microphone, and Live API.

### Cloudflare Worker routing
- Serve Next.js application.
- Proxy `/api/*`, `/auth/*`, and `/health/*` to the ASP.NET Core API on Cloud Run with `fetch()`, redirects passed back unchanged.
- Keep API same-origin to simplify cookies and CORS.
- Add the `X-Origin-Auth` shared secret to every proxied request; the API rejects any request without it, so the public Cloud Run URL cannot be used directly.
- Static assets should be served through the Workers framework adapter.

### ASP.NET Core Web API (.NET 10 LTS)
- Google OIDC and cookie authentication.
- Profile, career-profile/competency, JD, resume, interview, transcript, evaluation, profile-scoped progress, settings, and budget APIs.
- Interview plan creation and validation.
- Gemini text API orchestration.
- Gemini Live ephemeral token provisioning.
- R2 presigned URL generation and object metadata verification.
- Local PDF/DOCX text extraction.
- EF Core persistence and migrations.
- AI usage reservation, accounting, and application-side budget enforcement.
- Deletion orchestration: recent sign-in check, R2 tombstone, R2 file deletes, then one DB transaction.
- Basic in-process `BackgroundService` for retryable short jobs only; durable state remains in PostgreSQL.

### Neon PostgreSQL
- Authoritative transactional store for app metadata, interview state, transcripts, reports, skills, AI usage, audit events, and ASP.NET Data Protection keys.
- Prefer Singapore (`ap-southeast-1`) when available to reduce Philippines-to-database latency.
- Use Neon pooled connection string for the long-running API; use direct connection for `pg_dump`/restore jobs.
- Do not put database access in the browser or Next.js Worker.

### Cloudflare R2
- Private object storage for original PDF/DOCX files and weekly PostgreSQL backups.
- Browser-to-R2 direct uploads using short-lived presigned URLs. Testing environments serve the upload PUT from the API's same-origin in-memory test-storage endpoint; Production R2 behavior is unchanged.
- Same bucket with separate prefixes and separate least-privilege credentials:
  - `resumes/`
  - `backups/postgres/`
  - `deletion-ledger/`
- Do not serve private documents from a public bucket or public `r2.dev` URL.

### Gemini
- Cost-efficient model alias for document semantics and routine structured tasks.
- Stronger model alias for interview planning, adaptive technical questions, code review, and final evaluations.
- Gemini Live model alias for real-time voice.
- Model IDs, API version, and generation settings are configuration-driven and versioned.
- No alternative provider in MVP.

## 4. Career profile architecture

Career specialization is configuration/data, not a separate code path or interview engine. Implement a `CareerProfiles` domain module with versioned profile definitions, competencies, profile-to-competency mappings, skill mappings, rubric dimensions/weights, question blueprints, and optional coding-language capabilities.

- `ICareerProfileRepository` (or EF-backed query service) resolves an active profile and its immutable published version.
- `IInterviewPlanGenerator` receives the resolved profile snapshot, target level, JD/resume analysis, and user-selected mode.
- The plan generator selects competency coverage and question types from the profile blueprint; Gemini generates content only within that validated plan.
- Evaluation uses the rubric snapshot attached to the session. Every published profile version must carry its own rubric; there is no global fallback rubric (D-034).
- Progress queries are profile-scoped. A shared skill may map to multiple profile competencies, but evidence is attributed only through explicit mappings.
- Future profiles are added through profile data, seed/configuration, and tests; avoid role-name `switch` statements spread across the application. Use typed handlers only where a capability genuinely differs (e.g., language-specific code review).

These profiles are published with validated content and acceptance tests: `dotnet-backend-engineer` and `ai-engineer`, plus the 2027+ tracks `cloud-solutions-architect`, `platform-sre-engineer`, `security-engineer`, `data-engineer`, `ml-platform-engineer`, `engineering-manager`, `full-stack-product-engineer`, `data-scientist` and `forward-deployed-ai-engineer`. All are data-only additions using the same interview engine; see `docs/CAREER_PROFILE_RESEARCH_2027.md`.

## 5. Backend structure

Use a modular monolith with Clean Architecture boundaries, not microservices.

```text
src/
  InterviewCoach.Domain/
    CareerProfiles/  Interviews/  Skills/  Documents/  Billing/
  InterviewCoach.Application/
    CareerProfiles/  Interviews/  Documents/  Evaluation/  Progress/  AI/  Budget/
    Abstractions/
  InterviewCoach.Infrastructure/
    Persistence/  Gemini/  Storage/  DocumentParsing/  Authentication/
  InterviewCoach.Api/
    Endpoints/  Middleware/  Auth/  Health/
web/
  src/
    app/            # (app) shell: dashboard, interviews, job-descriptions, resumes, settings; signin
    components/     # app-shell, consent, deletion, documents, interviews, settings, ui
    lib/            # api, consent, documents, interviews, dates, utils
```

Guidelines:
- EF Core `DbContext` is the persistence boundary.
- Use explicit application services and query handlers where they add clarity.
- Do not add a generic repository abstraction over EF Core.
- Domain entities must not reference Gemini SDK, Cloudflare SDK, or ASP.NET types.
- Use JSONB for versioned AI payloads and flexible evaluation evidence, not as a substitute for relational modeling.

## 6. Frontend implementation

- Next.js App Router + React + TypeScript.
- Tailwind CSS + shadcn/ui, styled through the approved Fluent-inspired tokens.
- TanStack Query for server state; React state for local component state; Zustand only for genuinely cross-component client state (e.g. active interview workspace state).
- React Hook Form + Zod for forms.
- OpenAPI-generated TypeScript client; avoid hand-maintained duplicate DTOs.
- Monaco Editor for C# and Python static-review exercises.
- Vitest + React Testing Library; Playwright for critical end-to-end flows.

### Cloudflare adapter decision
Cloudflare currently recommends vinext for new Next.js-on-Workers projects, but documents it as beta. The OpenNext adapter has broad documented Next.js feature support but is now positioned for maintaining existing applications. For this project, keep the frontend standard Next.js and run a compatibility spike before selecting the adapter. Default to the most stable adapter that passes the actual app's App Router, SSR, Server Components, auth-cookie, streaming, and asset tests. Do not introduce vinext solely because it is newer.

## 7. API and real-time design

- REST API only in MVP, versioned under `/api/v1`.
- No SignalR in MVP. Direct Gemini Live connection handles audio interaction; REST persists transcripts and session state.
- Use lightweight polling for report generation and document-processing status.
- Persist each completed answer immediately; periodically persist partial transcript and current question state.
- The browser sends Live transcription events to the API with monotonically increasing sequence numbers and idempotency keys.
- Use server-generated IDs and optimistic concurrency (`row_version`/ETag) for active session state.

## 8. Interview orchestration flow

1. User configures an interview.
2. API checks AI consent and reserves estimated budget.
3. API resolves the selected published career-profile version, snapshots its competencies/rubric/blueprint plus JD/resume versions, and builds the hidden plan with objectives, coverage, difficulty, and time allocation.
4. API persists session and plan.
5. For text mode, browser sends answer to API; API saves it, then returns the next question.
6. For voice mode, API issues a constrained ephemeral token; browser connects directly to Gemini Live.
7. Browser receives question audio and native transcript; it persists transcript segments to API.
8. At answer/turn boundaries, the API saves the answer, then generates the next question and evaluates the answered Turn in parallel; the evaluation runs in a child scope with its own `AppDbContext` and stores evidence and a non-scoring directive.
9. The server applies a stored directive to a later turn (one completed turn of lag, never the immediate next question); the browser never receives scores or directives. The server remains authoritative for plan, persistence, and evaluation records; the browser must not be treated as a security boundary; every request is authorized and scoped to the signed-in user.
10. At completion, API generates the final report, persists it, reconciles AI spend, and releases unused reservation.

## 9. Gemini Live lifecycle constraints

- Audio input: PCM 16-bit, 16 kHz, mono as required by the current Live API interface.
- Audio output: PCM 16-bit, 24 kHz as documented for current conversational models.
- WebSocket connection lifetime is about 10 minutes; handle `goAway` and reconnect before disconnect.
- Audio-only context reaches limits at roughly 15 minutes without context compression; enable context-window compression for sessions up to 120 minutes.
- Store latest session-resumption handle and acknowledge/replay unacknowledged client messages where supported.
- Provider session-resumption handle is short-lived (current docs: 2 hours after termination). The app's 7-day resume window is implemented by reconstructing from persisted transcript and summary after provider state expires.
- Default ephemeral token lifetime is short (current docs: 30 minutes for connection use; new-session start window defaults to 1 minute). Issue just-in-time, one-use tokens and refresh when required.
- Do not persist provider resumption handles as long-term application session state after they expire; encrypt while valid and clear after expiry.
- Provider-side session resumption may temporarily retain audio/context on Google's systems. The app stores no audio recordings; disclose this distinction in consent.

## 10. Data and consistency

- PostgreSQL is the source of truth.
- R2 stores binary objects only; database stores object keys, hashes, metadata, and extracted text.
- Use immutable resume and JD versions so historical interviews remain reproducible.
- Version and snapshot career profiles, competencies, profile mappings, and rubrics. Historical sessions must not be affected by later profile edits.
- Keep career-profile progress isolated by `career_profile_id`; expose cross-profile aggregation only as a future explicit feature.
- Use JSONB for AI plan, evaluation evidence, and report payloads with explicit schema versions.
- Use idempotency keys for answer saves, evaluation creation, report generation, and budget reservations.
- Deletion writes the R2 tombstone (`deletion-ledger/YYYY/MM/<type>/<id>.json`) before removing rows, deletes Resume files next, then removes rows, inserts the tombstone row and writes an id-only audit event in one transaction. A tombstone or file-delete failure aborts with 502 before any row changes; the tombstone unique key makes a concurrent or replayed write a no-op.
- Avoid Redis and distributed cache; use process-local memory cache only for non-sensitive, recomputable data.
- Global search uses no external search index, vector store or cache: static catalogs (Prep Bank, Interview Drills, Coding Lab challenges, current published competencies) are filtered in process, and user-owned tables use user-scoped EF Core `ILIKE` with escaped literal patterns, SQL match-tier ordering and deterministic tie-breakers before a bounded 250-row per-type window with exact `CountAsync` totals (latest completed parseable interview reports compute exact counts in memory), merged round-robin in fixed type order. No new persistence, background work, AI call, package or runtime dependency is introduced.
- The glossary is a server-owned embedded JSON catalog (`content/glossary/glossary.json`, embedded in Infrastructure) loaded once by `GlossaryCatalog` through an injectable single-resource loader seam that fails fast on missing, duplicate, unreadable or malformed resources (never an empty fallback). Read-only `GlossaryQueries` resolves current-published profile/competency display names and version-matched Prep Bank question text once per request (one per current published profile, no writes, logging or AI) into bare ordered read-only views. The authenticated layout fetches `/api/v1/glossary` best-effort in parallel and wraps the shell in a client `GlossaryProvider` (failure/non-array passes `[]`); the client `MarkdownView` adds a per-text-node `remarkGlossaryTerms` plugin that retags matches with `data.hName="span"`/`data.hProperties` and renders a thin wrapper over the already-installed `@base-ui/react/popover` for non-modal inline explainers. No database schema, migration, new persisted data, AI call, consent version, package or runtime dependency is introduced.

## 11. Reliability and failure handling

- DB transient failure: bounded retry for safe operations; then return a clear error. Do not buffer unsaved data in a hidden local queue.
- Gemini text failure: bounded exponential retry; preserve the answer; a failed evaluation writes no row and can be retried from the Turn's evaluate route.
- Gemini Live failure: persist last transcript segment, offer reconnect or text continuation.
- Cloud Run cold start: Worker waits for `/health/ready`; frontend shows a short reconnect/loading state.
- If report generation fails, the Interview stays ended with the latest report `pending`/`failed`; allow retry without duplicating answers.
- Deployment: do not deploy during an active interview; if unavoidable, persist state and show maintenance/recovery UI.

## 12. Explicitly excluded infrastructure

No Redis, RabbitMQ, MassTransit, SignalR, separate worker container, Kubernetes, vector database, external search index, self-hosted code runner, malware-scanning SaaS, multi-tenant authorization layer, or event-bus architecture in MVP.
