# Fail-Safe Prep Brief Matching, Final Depth and Judged-Level Visibility

**Aligned-to:** _pending_

**Tier:** Full · **Status:** approved · **Branch:** phase-6-career-profile-learning (from main)

**Goal:** Make Prep Brief drill mapping fail safe on zero overlap and bring six parity profiles to 22 competencies (48 scenarios); report judged-level visibility already exists and is verified rather than changed.

## 1. Requirements

**R1 - Fail-safe Prep Brief matcher.** `PrepBriefCompetencyMatcher.Match` returns `null` when the highest token-overlap score is 0 (empty options still null); only a strict positive best score selects a competency (ties by lowest SortOrder). Update unit tests (zero-match returns null, stopword/noise returns null, positive match/tie still work) and `PrepBriefPracticeTests`: the behavioral "Tell me about a conflict." drill asserts no `Competency description:` and no `Expected at `; the matched async question test still asserts matched description/expectation. Update docs (API_SPEC/AI_INTEGRATION/AI_INTERVIEWER_GUIDELINES) to say zero-match leaves guidance empty.

**R2 - Six-profile v5 depth.** Add immutable `v5.json` for the six parity profiles: `version:5`, fresh non-blank changeNotes, preserve v4 all fields/competencies (21)/mixes/rubric exactly, subtract 0.01 from first five competency weights, append one more 0.05 competency with existing v4 category, authored 4 non-blank expectations and 3 scenarios:
- cloud `cloud.confidential-computing-sovereignty`, category `Networking, identity, and security architecture`, display `Confidential computing and data sovereignty`, description `Protecting sensitive workloads and data in use: confidential computing, data residency, key ownership and sovereign cloud controls.`, skills `confidential-computing` 1.0, `cloud-identity-iam` 1.0, `data-classification` 0.6, `privacy-data-protection` 0.6.
- data `data.warehouse-finops-governance`, category `Platform reliability and cost`, display `Warehouse FinOps and workload governance`, description `Controlling warehouse cost and contention through workload classification, quotas, chargeback, tuning and lifecycle policies.`, skills `data-warehouse-tuning` 1.0, `cost-management` 1.0, `cloud-cost-modeling` 0.6, `data-pipeline-observability` 0.6.
- EM `engineering.crisis-communication-board`, category `Product, stakeholders, and budget`, display `Crisis communication and board reporting`, description `Communicating incidents, trade-offs and recovery plans to executives and boards with clarity, evidence and accountability.`, skills `executive-communication` 1.0, `stakeholder-communication` 1.0, `incident-command` 0.6, `budget-ownership` 0.6.
- ML `ml.ai-regulatory-compliance-audit`, category `Evaluation, safety, and governance`, display `AI regulatory compliance and audit readiness`, description `Preparing AI systems for regulation and audit: risk classification, documentation, lineage, evidence retention and control testing.`, skills `regulatory-ai-compliance` 1.0, `ai-governance` 1.0, `audit-readiness` 0.6, `data-lineage` 0.6.
- SRE `platform.chaos-resilience-program`, category `Automation, capacity, and reliability patterns`, display `Chaos engineering and resilience validation`, description `Building a chaos engineering program: hypotheses, blast-radius controls, game days, observability and learning from controlled failure.`, skills `chaos-engineering` 1.0, `resilience-patterns` 1.0, `disaster-recovery` 0.6, `incident-response` 0.6.
- security `security.board-risk-investment`, category `Security program and advisory`, display `Board risk reporting and security investment`, description `Translating security risk into board-level metrics, investment cases, tolerances and measurable program outcomes.`, skills `security-metrics` 1.0, `executive-communication` 1.0, `risk-based-prioritization` 0.6, `vendor-evaluation` 0.6.
Keep rubricVersion `"2"` and identical dimensions/weights and v4 mixes. Update tests: 35 files sorted keys, explicit v1..v5 shapes (v5 22 comps/categories 2-4/sum1/preservation/new key/mix same), loader 35, publisher 35 versions/ProfileCompetencies 695 = 563 + 6×22/current six 5, PublishCommand v5 stdout, CareerProfile loaded 35, PrepBriefPrompts framework fit under 20000. Keep authored new descriptions/expectations concise (similar length to existing competency text); if the framework-fit test fails, shorten the authored expectation/description text rather than raising the 20000 cap.

**R3 - Report judged-level visibility (verification only, no code change).** The report view already renders `Judged at {levelLabel(evaluation.judgedLevel)}` in each per-question header (`report-view.tsx` lines ~724-727) and has existing test `formats_the_judged_level_and_dimension_scores_in_the_question_header`; do not add a second label or duplicate work. Verification: keep that existing test passing in the full gates.

**R4 - Docs and gates.** Update `API_SPEC.md` (zero-overlap Prep Brief drill guidance empty; v5 counts; EM behavioral mix v2/v3/v4/v5 wording), `PRODUCT_SPEC.md` (zero-overlap empty guidance wording line ~180; v5 sixth new topics/22 comps; EM behavioral mix v3/v4/v5 wording), `AI_INTEGRATION.md`/`AI_INTERVIEWER_GUIDELINES.md` (zero-overlap empty guidance; EM mix v2/v3/v4/v5 wording in guidelines line ~21), `CAREER_PROFILE_FRAMEWORK.md`/`CAREER_PROFILE_RESEARCH_2027.md` v5 21→22 wording, `DECISION_LOG.md` D-089 after D-088 (no DB schema/migration/consent change). Full gates including existing report-view judged-level test.

## 2. Decisions

- Zero-overlap Prep Brief matching returns no guidance rather than arbitrary first competency. (default)
- Publish v5 adding one competency per parity profile; rubric/mix unchanged. (default)
- Report judged-level display is already implemented; no duplicate UI or API/schema change. (default)

## 3. Out of scope

- New Coding Lab challenges, voice ai_assessed progression, saved learning plan, schema/migrations/consent changes.
- Priority-profile content.

## 4. Verification approach

Matcher/practice-drill/content/publisher/report-view tests; full gates; stale-doc grep.

