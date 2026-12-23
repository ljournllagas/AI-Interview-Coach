# Three Career Profiles and content depth

**Tier:** Full · **Status:** approved · **Branch:** feat/three-career-profiles (from main)

## Goal

The app serves eight Career Profiles. It has no profile for full-stack product engineers, data scientists or forward-deployed AI engineers.
A person in one of these roles must find the same depth of material as a person in an existing role.
Success: three new profiles ship at full parity, then the weakest existing content areas gain verified items.

## Requirements

### Profiles

- **R1:** `content/career-profiles/<key>/v1.json` must exist for `full-stack-product-engineer`, `data-scientist` and `forward-deployed-ai-engineer`.
- **R2:** Each new profile must hold the 22 competencies that the Competency outlines section lists.
- **R3:** Each competency must have junior, mid, senior and architect expectations, 3 or 4 skills, 2 or 3 scenario seeds and a coverage weight.
- **R4:** Each new profile must have a rubric with version `2`, the five technical dimensions, the weights in the Rubric weights table and anchors written for the role. Each profile must use the shares in the Question mix table.
- **R5:** `CareerProfileValidator` must report no violation, with no change to its rules.
- **R6:** A skill that the catalog lacks must be added to `content/career-profiles/skills.json`. No existing skill or published version file changes.

### Content for each new profile

- **R7:** The Prep Bank must hold exactly one question per competency at each of junior, mid and senior (66 items).
- **R8:** Study resources must hold three or more entries per competency.
- **R9:** Interview Drills must hold six entries for each new profile: one per category. Each drill has two or more sources.
- **R10:** The Coding Lab must hold eight challenges: two easy, four medium and two hard. Each challenge has a harness with four tests, a reference solution, four examples and three hints.
- **R11:** The glossary must link one or more entries to each competency and must define 6 or more role terms that the catalog lacks.

### Sources and review

- **R12:** Each source must be official documentation, a standards body, a peer-reviewed paper, a university or a recognised primary author.
- **R13:** The author must open each cited page and must confirm that the page supports the claim. If no such page exists, the author must drop the claim.
- **R14:** A worker that did not write the item must check each item against its source for accuracy and level fit. Failed items must be fixed or replaced.
- **R15:** `docs/CAREER_PROFILE_RESEARCH_2027.md` must record market evidence and links for each new role.

### Wiring

- **R16:** Onboarding must suggest `full-stack-product-engineer` for full-stack, front-end, React, TypeScript and web developer roles. "Full-stack .NET developer" must suggest it first and `dotnet-backend-engineer` second.
- **R17:** Onboarding must suggest `data-scientist` before `data-engineer` for data scientist, statistician and data analyst roles. A "Data engineer" role must still suggest only `data-engineer`. "Data scientist" and "Data analyst" suggest both. "Statistician" suggests only `data-scientist`.
- **R18:** Onboarding must suggest `forward-deployed-ai-engineer` for forward-deployed, solutions engineer, customer engineer, AI consultant and FDE roles. For these roles it must come first, before the AI rule adds `ai-engineer` and `ml-platform-engineer`.
- **R19:** The presentation map, learning plan map and prep brief coding plan must hold an entry for each new profile and each new challenge.
- **R20:** Count checks and lists in code and tests must change only for real additions. One exception applies: `Real_rubrics_match_R3` must treat a new profile's v1 as rubric version `2`, because no version 1 rubric exists for it.
- **R21:** Each new profile must work in the running app in onboarding, explorer, drills, Prep Bank, Coding Lab and glossary.
- **R22:** Docs that list profiles or counts must show the new totals.

### Depth (Phase 2)

- **R23:** If Phase 1 is complete before 11:00 Philippine time on 24 December 2026, work must continue in this order: Coding Lab (R24), drills (R25), architect level (R26).
- **R24:** Coding Lab tracks for cloud, data, ML platform, SRE and security must grow from 4 to 8 challenges: 2 easy, 4 medium and 2 hard.
- **R25:** Drills must be added in rounds. A round adds one drill to each of the 11 profiles, on a competency that has none. Rounds continue until R27 stops them. No level field is added: the prompt sets the level, and consecutive rounds target junior, senior, then mid.
- **R26:** The architect item starts with its own spec. Code starts only after that spec has a clean review.
- **R27:** From 11:00 no new work starts. At 12:00 all work stops, on 24 December 2026, Philippine time.
- **R28:** A profile enters `content/` and the shared catalogs only when its full set (R1 to R11) has passed R14. An incomplete profile or batch must stay in the staging folder and must appear in the final report as incomplete.

## Rubric weights

| Dimension | Full-stack | Data scientist | Forward-deployed |
|---|---:|---:|---:|
| technical_accuracy | 0.25 | 0.30 | 0.25 |
| depth_of_knowledge | 0.25 | 0.30 | 0.20 |
| communication_clarity | 0.15 | 0.15 | 0.20 |
| confidence_delivery | 0.05 | 0.05 | 0.05 |
| practical_application | 0.30 | 0.20 | 0.30 |

## Question mix

Shares are in this order: concept / scenarioDesign / diagnoseDebug / codeReading / codeWriting / behavioral. "–" means that the file must omit the key.

| Level | Full-stack | Data scientist | Forward-deployed |
|---|---|---|---|
| junior | 0.25/0.20/0.20/0.10/0.25/– | 0.30/0.20/0.20/0.10/0.20/– | 0.25/0.25/0.20/0.10/0.10/0.10 |
| mid | 0.20/0.25/0.20/0.15/0.20/– | 0.20/0.30/0.25/0.10/0.15/– | 0.15/0.30/0.20/0.10/0.10/0.15 |
| senior | 0.10/0.35/0.20/0.20/0.15/– | 0.15/0.40/0.25/0.10/0.10/– | 0.10/0.40/0.20/0.05/0.10/0.15 |
| architect | 0.10/0.50/0.15/0.15/0.10/– | 0.10/0.50/0.20/0.10/0.10/– | 0.05/0.50/0.15/0.05/0.05/0.20 |

## Competency outlines

Each line is `key | display name | what it covers`. A line marked **(anchor)** has weight 0.06 and each other line has 0.04, so the weights sum to 1. The planner picks the heaviest competencies first, so one anchor per category gives a first interview breadth.

### full-stack-product-engineer (Full-Stack Product Engineer)

This profile stays on the browser, the React application and the product. `dotnet-backend-engineer` keeps deep service and database work.

1. **Web and TypeScript foundations**
   - **(anchor)** `full.typescript-types` | TypeScript type modeling | narrowing, unions, generics, unknown at boundaries, strict mode
   - `full.javascript-runtime` | JavaScript runtime and event loop | tasks, microtasks, promises, closures, memory leaks
   - `full.browser-rendering` | Browser rendering path | parsing, style, layout, paint, compositing, script loading
   - `full.semantic-html-css` | Semantic HTML and responsive CSS | document structure, layout, cascade, container queries
2. **React and interface architecture**
   - **(anchor)** `full.react-components-state` | React components and state | render model, state placement, effects, keys, memoization
   - `full.react-server-rendering` | Server rendering, streaming and hydration | server components, hydration errors, rendering choices
   - `full.client-data-state` | Client data fetching and cache | server state, races, optimistic updates, invalidation
   - `full.design-systems` | Design systems and component APIs | tokens, composition, variants, adoption
3. **Interface quality and access**
   - **(anchor)** `full.web-accessibility` | Web accessibility | WCAG 2.2, keyboard, focus, ARIA, screen readers
   - `full.web-performance` | Web performance and Core Web Vitals | LCP, INP, CLS, budgets, field data
   - `full.forms-validation` | Forms, validation and error recovery | client and server checks, error text, double submit
4. **APIs, data and web security**
   - **(anchor)** `full.api-contracts` | API contracts across the stack | HTTP semantics, schemas, errors, pagination, compatible change
   - `full.product-data-modeling` | Data modeling for product features | tables, constraints, indexes, safe schema change
   - `full.browser-security-sessions` | Browser security and sessions | cookies, XSS, CSRF, CSP, CORS, sign-in flows
   - `full.realtime-collaboration` | Real-time updates and offline behavior | SSE, WebSocket, reconnect, conflict handling
5. **Quality, delivery and operation**
   - **(anchor)** `full.testing-strategy` | Testing across the stack | user-centred tests, end-to-end tests, flakiness
   - `full.release-feature-flags` | Previews, feature flags and safe release | preview environments, gradual release, flag removal
   - `full.frontend-observability` | Client monitoring and debugging | real user monitoring, error tracking, source maps
   - `full.ai-product-features` | AI features in the product | streaming output, uncertainty, fallback, untrusted output
6. **Product ownership and decisions**
   - **(anchor)** `full.product-discovery` | Product discovery and scoping | problem first, thin slices, user evidence
   - `full.product-analytics-experiments` | Product analytics and experiments | event design, metrics, A/B tests, privacy
   - `full.architecture-decisions` | Architecture choices for product teams | monolith, frontend split, build or buy, debt

### data-scientist (Data Scientist)

The validator requires the `data.` prefix. All keys must differ from the `data-engineer` keys. This profile stays on inference, modeling and decisions. `data-engineer` keeps pipelines and `ml-platform-engineer` keeps model platforms.

1. **Statistics and inference**
   - `data.probability-foundations` | Probability and distributions | conditional probability, expectation, variance, common distributions
   - **(anchor)** `data.statistical-inference` | Estimation and hypothesis testing | intervals, p-values, power, bootstrap
   - `data.regression-analysis` | Regression and interpretation | linear and logistic models, assumptions, interactions
   - `data.bayesian-analysis` | Bayesian reasoning and models | priors, posteriors, hierarchical models
2. **Experiments and causal inference**
   - **(anchor)** `data.experiment-planning` | Experiment design and power | randomization unit, sample size, guardrail metrics
   - `data.experiment-analysis` | Experiment analysis and pitfalls | peeking, multiple tests, sample ratio mismatch, variance reduction
   - `data.causal-inference` | Causal inference from observational data | confounding, graphs, matching, difference in differences
3. **Machine learning models**
   - **(anchor)** `data.supervised-modeling` | Supervised models and model choice | baselines, regularization, trees, boosting
   - `data.feature-leakage` | Feature design and leakage | encodings, time leakage, pipelines
   - `data.model-validation` | Model validation and metrics | cross-validation, imbalance, thresholds, calibration
   - `data.unsupervised-segmentation` | Clustering and dimension reduction | k-means, PCA, stability, useful segments
4. **Applied modeling**
   - **(anchor)** `data.time-series-forecasting` | Time series and forecasting | seasonality, baselines, rolling evaluation, intervals
   - `data.recommendation-ranking` | Recommendation and ranking | collaborative filtering, ranking metrics, feedback loops
   - `data.text-llm-analysis` | Text analysis with language models | labeling, agreement, validation, bias
   - `data.explainability-fairness` | Explainability and fairness | importance, SHAP limits, fairness metrics
5. **Analysis craft and computing**
   - **(anchor)** `data.sql-analytics` | SQL for analysis | joins, windows, cohorts, funnels, grain errors
   - `data.python-dataframes` | Python analysis with dataframes | vectorization, joins, memory, testing
   - `data.exploratory-analysis` | Exploration, missing data and outliers | distributions, missing data types, bias
   - `data.reproducible-analysis` | Reproducible analysis and model handover | environments, versioning, review, drift checks
6. **Decisions and influence**
   - **(anchor)** `data.problem-framing` | Problem framing and analysis planning | decision first, method fit, scope
   - `data.metric-design` | Metric design and measurement | north star, guardrails, proxies, Goodhart effects
   - `data.decision-communication` | Communicating results and uncertainty | charts, effect size, recommendations

### forward-deployed-ai-engineer (Forward-Deployed AI Engineer)

This profile stays on the customer's problem, systems and people. `ai-engineer` keeps model, retrieval and agent internals.

1. **Discovery and scoping**
   - **(anchor)** `forward.customer-discovery` | Customer discovery and workflow mapping | interviews, observation, workflow evidence
   - `forward.use-case-selection` | Use case selection and value | feasibility, value, risk, when not to use AI
   - `forward.scope-success-criteria` | Scope and success criteria | acceptance, assumptions, change control
   - `forward.prototype-pilot` | Prototypes and pilots | thin slice, pilot design, exit criteria
2. **AI solution design**
   - **(anchor)** `forward.solution-architecture` | AI solution architecture for customers | constraints, components, reuse, trade-offs
   - `forward.knowledge-grounding` | Grounding on customer knowledge | permissions, freshness, citations, content gaps
   - `forward.workflow-automation` | Agent and workflow automation | deterministic or agentic steps, approvals, exceptions
   - `forward.cost-latency-capacity` | Cost, latency and capacity planning | usage forecast, quotas, caching, model tiers
3. **Integration and deployment**
   - **(anchor)** `forward.enterprise-integration` | Enterprise system integration | APIs, webhooks, idempotency, rate limits, legacy systems
   - `forward.identity-access` | Customer identity and access | SSO, SCIM, delegated access, tenant boundaries
   - `forward.customer-data-onboarding` | Customer data onboarding | profiling, mapping, validation, sensitive data
   - `forward.deployment-environments` | Deployment in customer environments | private networks, residency, upgrades, disconnected sites
4. **Evaluation and reliability**
   - **(anchor)** `forward.customer-evaluation` | Evaluation with customer experts | labelled cases, rubrics, agreement, release gates
   - `forward.production-handover` | Production readiness and handover | runbooks, support model, ownership transfer
   - `forward.field-debugging` | Field debugging and incidents | reproduction, traces, limited access, customer updates
5. **Trust and responsible use**
   - `forward.security-privacy-review` | Security and privacy reviews | data flow, retention, questionnaires, subprocessors
   - **(anchor)** `forward.agent-safety-controls` | Agent permissions and safety controls | prompt injection, least privilege, human approval
   - `forward.responsible-ai-obligations` | Responsible AI and obligations | risk classification, impact, transparency, records
6. **Adoption and customer leadership**
   - **(anchor)** `forward.adoption-change` | Adoption and change management | training, champions, workflow change, usage measures
   - `forward.executive-communication` | Executive and stakeholder communication | demonstrations, bad news, decisions
   - `forward.delivery-leadership` | Customer delivery leadership | plans, risks, conflicting stakeholders, expectations
   - `forward.field-product-feedback` | Field learning into product | patterns, custom or product, feedback evidence

## Decisions

- Three named profiles, in the stated order, one at a time (user).
- Only C# and Python carry code. TypeScript and React appear in prose and diagrams (user).
- Authors and checkers are OpenCode Orca workers. The coordinator reviews and integrates (user).
- The user approved the spec and plan gates in advance (user).
- No push, merge or deploy (user).
- 22 competencies in 6 categories, to match the sibling profiles (default).
- `full-stack-product-engineer` uses C# only, for interviews and Coding Lab (default). The interview engine reads only the first capability, each existing track has one language, and C# syntax is the closer match to TypeScript.
- `data-scientist` and `forward-deployed-ai-engineer` use Python only, as the AI and data profiles do (default).
- Workers write fragments under `artifacts/career-profile-stage/`, which git ignores. Only the coordinator edits shared catalogs (default). This prevents conflicting edits.
- The Coding Lab count check becomes a table of expected counts per track (default). A table keeps the strict check and makes each addition one line.

## Out of scope

- A TypeScript runner, validator or database language value.
- Changes to published profile versions.
- Architect-level Prep Bank code, until its own spec exists.
- New Engineering Manager coding challenges.
- Push, merge and deployment.

## States and quality needs

- **Existing users:** saved profile versions do not change. The publisher adds new rows only, and needs no migration.
- **Rollback:** the publisher does not remove rows. If a release is reverted, the new profiles stay in the database and the reverted app lists them without curated content.
- **Security:** content holds no secret, personal data or raw HTML. The existing validators enforce this.
- **Performance:** the web bundle grows with drill text only. No other effect.
- **Observability:** not applicable, because no runtime path changes.
