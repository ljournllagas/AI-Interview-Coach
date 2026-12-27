# Career Profile and Competency Framework

**Version:** 2.1.0 | **Status:** Approved MVP design

## 1. Purpose

Provide multiple engineering interview paths without creating separate interview engines. A career profile is a versioned configuration that supplies competency coverage, skill mappings, target-level expectations, question-type mix, rubric dimensions/weights, and optional coding-language capabilities.

## 2. Published profiles

The framework publishes eleven selectable Career Profiles: the two original MVP profiles detailed here plus nine 2027+ in-demand tracks summarized in §4 and researched in `docs/CAREER_PROFILE_RESEARCH_2027.md`.

### .NET Backend Engineer (`dotnet-backend-engineer`)

Competency groups:
- C# language and runtime: types, generics, memory/GC concepts, LINQ, async/await, concurrency.
- ASP.NET Core and API engineering: middleware, DI, authentication/authorization, REST, validation, versioning.
- Data engineering: SQL, relational modeling, indexing, transactions, EF Core, query performance.
- Distributed/backend systems: messaging, caching concepts, idempotency, consistency, resilience, microservices trade-offs.
- Quality and security: testing, observability, OWASP, secure coding, performance.
- Cloud and architecture: Azure/cloud fundamentals, deployment, scalability, reliability, system design.

### AI Engineer (`ai-engineer`)

Competency groups:
- Software engineering for AI: Python fundamentals and ecosystem concepts, API design, data handling, testing, maintainability.
- ML foundations: supervised/unsupervised concepts, model training/inference, neural networks, overfitting, metrics.
- LLM foundations: tokens, context windows, inference, model selection, embeddings, model limitations.
- Retrieval-augmented generation: ingestion, chunking, embedding, vector/hybrid search, metadata filters, reranking, grounding, citations.
- Prompting and orchestration: structured outputs, tool/function calling, agent patterns, state, workflows, orchestration trade-offs.
- Evaluation and safety: offline/online evaluation, datasets, quality metrics, hallucination mitigation, guardrails, prompt injection, privacy.
- Production AI systems: deployment, MLOps/LLMOps, observability, latency, caching, cost/quotas, reliability, scaling, cloud AI services.

The profile should test applied reasoning, not simply vocabulary. Questions should ask the candidate to design, diagnose, evaluate, and justify systems under realistic constraints.

## 3. Initial competency coverage defaults

These are seed defaults for the first published profile versions, not immutable global weights. They can be tuned after interview-quality testing and may be adjusted within bounded limits by a job description. Each profile version must still validate to a total of 100%.

### .NET Backend Engineer

| Competency | Initial coverage weight |
|---|---:|
| C# and .NET runtime | 20% |
| ASP.NET Core and API engineering | 15% |
| SQL, data modeling, and EF Core | 15% |
| Distributed systems and backend architecture | 20% |
| Testing, security, and code quality | 15% |
| Cloud, observability, performance, and reliability | 15% |

### AI Engineer

| Competency | Initial coverage weight |
|---|---:|
| LLM fundamentals and architecture | 20% |
| RAG, embeddings, and retrieval systems | 20% |
| Agents, tool calling, and orchestration | 15% |
| Python and software engineering for AI | 15% |
| Model evaluation, safety, and reliability | 15% |
| Deployment, observability, and MLOps/LLMOps | 15% |

The competency categories above are parent groupings. Each is decomposed into stable competency keys and skills in seed data. The evaluation rubric is a separate profile-specific set of scoring dimensions; coverage weights must not be confused with rubric dimension weights.

## 4. 2027+ published profiles

The first six tracks below were added from 2027+ labor-market and job-posting research (`docs/CAREER_PROFILE_RESEARCH_2027.md`), chosen for demand and for adjacency to a .NET Backend Engineer's career roadmap. Each is a complete, versioned profile with 18 competencies in v1, 19 in v2, 20 in v3, 21 in v4 and 22 in v5 (23 for Engineering Manager in current v6) across 6 categories (some categories hold four in v2/v3/v4/v5/v6), explicit skill mappings, four-level expectations, scenario seeds, a question-type mix (Engineering Manager v2 adds behavioral; v3-v6 use concept/scenarioDesign/behavioral only; five technical v6 profiles add `codeWriting: 0.10` with Python static-review capability), and its own five-dimension rubric (Engineering Manager uses role-native dimension names).

- `cloud-solutions-architect` — Cloud & Solutions Architect: cloud architecture and platform foundations, networking/identity/security architecture, data/integration/AI solution architecture, cost/reliability/operational excellence, modernization/governance/leadership, delivery/assurance/AI-assisted engineering. Strongest direct progression from .NET backend and Azure experience.
- `platform-sre-engineer` — Platform & Site Reliability Engineer: cloud infrastructure and networking, containers/platform engineering, reliability and observability, automation/capacity/reliability patterns, platform security/cost/AI infrastructure, developer enablement/ownership/governance.
- `security-engineer` — Security Engineer: security foundations and risk, cloud and infrastructure security, application security and secure SDLC, detection/response/AI security, security engineering and data protection, security program and advisory.
- `data-engineer` — Data Engineer: data modeling and storage, pipelines and orchestration, data quality/governance/security, analytics and AI enablement, platform reliability and cost, architecture/AI/stakeholder delivery.
- `ml-platform-engineer` — ML & AI Platform Engineer: ML and deep-learning foundations, ML systems and MLOps, AI platform and infrastructure, evaluation/safety/governance, software and data engineering for ML, cost/reliability/enablement. Complements `ai-engineer` (LLM applications) by covering the training, serving, evaluation and platform lifecycle.
- `engineering-manager` — Engineering Manager: people leadership and team development, technical leadership and AI-native engineering, delivery and execution, product/stakeholders/budget, operational excellence and accountability, organization/influence/self-growth.

Three more tracks were added on 24 December 2026, each with 22 competencies in v1 across 6 categories and its own rubric weights. The market evidence is in the same research document.

- `full-stack-product-engineer` — Full-Stack Product Engineer: product work across the browser and the API. Complements `dotnet-backend-engineer` by covering the user-facing side. The code runner supports C# and Python only, so the Coding Lab is in C#. TypeScript and React are covered in text and diagrams, and each Interview Drill has a TypeScript sample (D-169).
- `data-scientist` — Data Scientist: statistics, experiments, causal inference and machine learning for decisions. Complements `data-engineer` (pipelines) and `ml-platform-engineer` (training and serving platforms).
- `forward-deployed-ai-engineer` — Forward-Deployed AI Engineer: discovery, delivery and adoption of AI in customer environments. Complements `ai-engineer` (building LLM applications) with customer-facing work.

No profiles remain in a planned-only state. New profiles must continue to follow §5 and pass validator, seed-content, publisher and API tests.

## 5. Profile schema contract

Each published profile version contains:
- Stable `profile_key`, display name, short description, and semantic version.
- Status (`draft`, `published`, `retired`).
- Competencies with stable keys, category, description, target-level expectations, and sort order.
- Skill mappings (many-to-many where appropriate).
- Default competency coverage and allowed question types.
- Rubric dimensions, weights, scoring anchors, and evidence requirements.
- Optional coding capabilities (`language`, editor mode, static review support, execution support).
- Version notes and publication timestamp.

Rubric weights must sum to 1.0 (or 100%) within each published profile version. The API validates this at publication/seed time. Weights are not copied from another profile by default. JD analysis may reweight or select competencies only within configured bounds and the selected profile.

## 6. Interview planning and evaluation

1. User selects a published profile and target level.
2. API resolves and snapshots the exact profile version.
3. JD/resume analysis proposes relevant profile competencies and evidence; user sees a concise coverage summary.
4. Plan generator creates objectives, question types, time allocation, coverage, difficulty boundaries, and the profile rubric snapshot.
5. Gemini generates/adapts question content within the plan.
6. Evaluator scores using only the session's rubric snapshot and validates competency identifiers against the snapshot.
7. Report and learning recommendations retain profile and competency provenance.

No model-generated profile/competency ID is trusted without server validation.

## 7. Progress integrity

- Every skill assessment includes `career_profile_id` and `competency_id` where applicable.
- Progress pages and API queries require a profile context.
- Shared skills may appear in multiple profiles through explicit mapping, but evidence is not automatically copied.
- Compare historical scores only when profile version, rubric version, and target level are compatible; otherwise label the comparison clearly or suppress it.
- Learning recommendations identify the profile and competency gap that produced them.

## 8. Coding capability boundary

Interview coding supports C# (`.NET Backend Engineer` v3) and Python (`AI Engineer` v2 and the five technical parity v6 profiles) static review in Monaco without compilation or execution, selected from the exact profile version's `csharp`/`python` static-review capability; profiles without a supported capability (Engineering Manager) discuss snippets as text. AI Engineer interviews cover architecture, RAG, LLM, MCP/agent protocols, agent evaluation, multimodal, safety, deployment, cloud AI platforms and MLOps. Coding Lab separately runs verified C#/Python challenges with hidden tests. No interview code language is executed.

## 9. Acceptance tests

- All published profiles (including the two original MVP profiles) can be selected and generate distinct plans from the same JD/resume.
- Each profile plan covers profile-relevant competencies (for example AI Engineer covers AI topics) rather than defaulting every interview to .NET.
- Profile-specific rubric weights are validated and applied to the final report.
- Session retains the profile/rubric snapshot after a profile definition is updated.
- Skill assessments and recommendations remain isolated by profile.
- Shared skills contribute only through explicit mappings.
- Profiles without an active current published version cannot start an interview.
- Interview code exercises remain statically reviewed; Coding Lab separately exposes verified C#/Python coding practice and AI coaching feedback in the runner-capable image (D-072/D-073).
