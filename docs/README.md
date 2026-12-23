# .NET AI Interview Coach — Implementation Specification Pack

**Version:** 2.1.0  
**Prepared:** 10 December 2026  
**Status:** Approved architecture baseline; implementation adapter/model IDs require pre-build smoke tests.

This package combines the approved product requirements, visual design system, AI interviewer behavior contract, technical architecture, database design, API contract, security and operations plan, cost model, and implementation roadmap.

## Start here

1. `PRODUCT_SPEC.md` — product scope and acceptance criteria.
2. `DESIGN_SYSTEM.md` and `design-tokens.json` — UI authority and token source of truth.
3. `TECHNICAL_ARCHITECTURE.md` — system architecture and component responsibilities.
4. `CAREER_PROFILE_FRAMEWORK.md` — profile definitions, competency contract, versioning, and acceptance tests.
5. `DATABASE_SCHEMA.md` and `database/schema.sql` — data model and PostgreSQL baseline.
6. `API_SPEC.md` — REST API surface.
7. `AI_INTEGRATION.md` and `AI_INTERVIEWER_GUIDELINES.md` — Gemini integration and interview behavior.
8. `SECURITY_PRIVACY.md` — security, consent, retention, deletion, and backup rules.
9. `DEPLOYMENT_OPERATIONS.md` — deployment and operational procedures.
10. `COST_MODEL.md` — estimated infrastructure and AI costs.
11. `ROADMAP.md` — implementation sequence and release gates.
12. `DECISION_LOG.md` - confirmed decisions and important technical qualifications.
13. `CONTENT_VALIDATION.md` - curated study resource catalog and source-validated Interview Prep Bank coverage, validation method and reject counts.

## Approved product direction

A public, multi-user, multi-specialization AI Interview Coach. Any verified Google account registers into an isolated workspace with mandatory resumable onboarding (profile, Career Profile selections with a primary, Gemini API key or explicit limited mode, privacy/AI consent) and uses its own encrypted Gemini API key for AI features (the legacy owner keeps pre-multi-user data and may use the app-managed key). The product includes eight complete published Career Profiles (including .NET Backend Engineer and AI Engineer, plus 2027+ architecture, platform, security, data, ML/AI platform and engineering-management tracks), with a shared adaptive interview engine, profile-specific competency frameworks and rubrics, text and real-time voice interviews, resume/JD context, C# and Python code review (without execution), evidence-based feedback, and independent progress histories. Coding Lab provides verified C# and Python test execution; the runtime image includes the .NET 10 SDK and Python 3.11+, and Coding Lab also offers consent-gated AI coaching feedback.

## Approved stack

- Frontend: Next.js, React, TypeScript, Tailwind CSS, shadcn/ui, Monaco Editor.
- Frontend hosting: Cloudflare Workers.
- Backend: ASP.NET Core Web API on .NET 10 LTS, hosted on Google Cloud Run behind the Cloudflare Worker (Workers Free).
- Database: Neon PostgreSQL, preferably AWS Singapore (`ap-southeast-1`) if offered for the project.
- ORM: EF Core + Npgsql.
- Files: Cloudflare R2.
- AI: Google Gemini Developer API; Gemini Live for voice.
- CI/CD: GitHub Actions.

## Important implementation guardrails

- Public verified Google sign-ups are isolated per user; tenant isolation covers EF filters, raw SQL, caches, ledgers and exports; the app key is never used for non-owners and plaintext user keys are never stored, logged or returned. Out of scope: email/password, non-Google IdPs, payments, admin dashboards, sharing.
- Mandatory onboarding gate and user-owned Career Profile selections/primary before the main app; account export and deletion cover account, data and stored key.
- One .NET API container; no separate worker service, Redis, queue, vector database, or SignalR in MVP.
- REST is the application API. The browser connects directly to Gemini Live with a short-lived ephemeral token.
- Persist text transcripts, not application-side audio recordings. Gemini Live may keep temporary provider-side session state when session resumption is enabled; disclose this before consent.
- Application resume window is 7 days. Gemini's own session-resumption token is much shorter-lived; after it expires, rebuild context from persisted transcript and summary.
- Keep all application history and source documents indefinitely until manually deleted. Database backups have a separate 30-day retention policy.
- Weekly PostgreSQL backup to the same R2 bucket under a separate `backups/` prefix; no reliance on PITR.
- Monthly AI budget: configurable ₱500–₱1,000; warn at 80%; reserve budget before starting an interview; block new AI work at the application cap.
- Career specialization is data-driven. Eleven Career Profiles are published: .NET Backend Engineer, AI Engineer, Cloud & Solutions Architect, Platform & Site Reliability Engineer, Security Engineer, Data Engineer, ML & AI Platform Engineer, Engineering Manager, Full-Stack Product Engineer, Data Scientist, and Forward-Deployed AI Engineer. Research and assessments are in `CAREER_PROFILE_RESEARCH_2027.md`.
- Coding exercises use Monaco for C# (`.NET Backend Engineer`) and Python (`AI Engineer` and the five technical parity v6 profiles) static review in text interviews; Gemini reviews submitted code without execution. Coding Lab separately executes verified C# and Python challenges. Profiles without a supported static-review capability (Engineering Manager) discuss snippets as text.
- Every interview snapshots its career profile, competency framework, and rubric version; progress is kept separate by profile.
- No malware-scanning service in MVP by decision. Keep uploaded objects private and use strict file/parser limits.

## How to use with a coding agent

Give the agent this entire folder. Instruct it to read the package before coding, treat the design tokens as the only source of visual values, preserve all decisions in `DECISION_LOG.md`, and implement one roadmap phase at a time. Do not let it add infrastructure or multi-user abstractions without a documented reason.

## Source validation

Platform details and pricing were checked against official Cloudflare, Google AI, and Neon documentation on 10 December 2026. See `DECISION_LOG.md` and `COST_MODEL.md` for links and release gates. Provider model IDs and Cloudflare deployment adapters are deliberately configuration-driven because model catalogues and Workers adapters are changing quickly.
