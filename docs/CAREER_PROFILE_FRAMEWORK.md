# Career Profile and Competency Framework

**Version:** 2.1.0 | **Status:** Approved MVP design

## 1. Purpose

Provide multiple engineering interview paths without creating separate interview engines. A career profile is a versioned configuration that supplies competency coverage, skill mappings, target-level expectations, question-type mix, rubric dimensions/weights, and optional coding-language capabilities.

## 2. Published MVP profiles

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

## 4. Future profiles

- `solutions-cloud-architect`: architecture strategy, cloud foundations, networking, identity, resilience, security, governance, migration, cost, operations, and stakeholder trade-offs.
- `machine-learning-engineer`: data pipelines, feature engineering, training, experimentation, model evaluation, deployment, monitoring, drift, reproducibility, and ML platform engineering.

These are planned profiles only. They must not be exposed as selectable until a complete competency map, rubric, question blueprint, and regression suite are delivered.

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

MVP editor supports C# static review without compilation or execution. AI Engineer interviews still support architecture, RAG, LLM, agents, evaluation, safety, deployment, and MLOps discussions. Python code can be pasted and discussed as text, but a dedicated Python editor workflow is deferred. No code language is executed in MVP.

## 9. Acceptance tests

- Both MVP profiles can be selected and generate distinct plans from the same JD/resume.
- AI Engineer plan covers profile-relevant AI competencies rather than defaulting to .NET topics.
- Profile-specific rubric weights are validated and applied to the final report.
- Session retains the profile/rubric snapshot after a profile definition is updated.
- Skill assessments and recommendations remain isolated by profile.
- Shared skills contribute only through explicit mappings.
- Planned future profiles cannot start an interview.
- Interview code exercises remain statically reviewed; Coding Lab separately exposes verified C#/Python coding practice and AI coaching feedback in the runner-capable image (D-072/D-073).
