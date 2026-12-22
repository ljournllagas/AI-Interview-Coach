# Product Specification — .NET AI Interview Coach

**Version:** 2.1.0 | **Status:** Approved MVP baseline

## 1. Product vision

A public, multi-user, multi-specialization AI interview coach. Any verified Google user gets an isolated account and can improve technical interview performance, technical reasoning, and clear communication across selected engineering career paths, beginning with .NET Backend Engineer and AI Engineer, using their own Gemini API key (the legacy owner may use the app-managed key).

The product simulates realistic interviews tailored to a selected job description and resume. It asks adaptive questions, probes gaps, reviews C# and Python code, and produces evidence-based feedback after the session.

## 2. User and product boundaries

- Public verified Google sign-up and sign-in; each account is isolated and the legacy owner keeps pre-multi-user data.
- No email/password login, non-Google identity providers, roles, admin dashboards, sharing between users, or payments/subscriptions through the app.
- Mandatory resumable onboarding before main routes: profile basics, one or more selected Career Profiles with one primary, Gemini API key or explicit limited mode, and privacy/AI consent; choices stay editable in Settings.
- Each user supplies and manages their own Gemini API key (verified, encrypted at rest, masked, replace/revoke); all text and Live calls use that key. The app key is only for the legacy owner when enabled.
- English only for MVP.
- Time zone for display and monthly budget reset: `Asia/Manila`.
- Store timestamps in UTC; convert only for display and local budget periods.
- One active interview at a time.

## 3. Primary goals

1. Conduct realistic technical interviews across supported career profiles in text and voice.
2. Support separate career paths with independent competency frameworks, rubrics, progress histories, and learning recommendations.
3. Deliver complete interview profiles for all published Career Profiles (originally .NET Backend Engineer and AI Engineer, expanded in §7).
2. Adapt questions and follow-ups to demonstrated knowledge while maintaining planned competency coverage.
3. Use resume and job-description context to make practice relevant.
4. Evaluate answers consistently using versioned rubrics and evidence.
5. Preserve complete history so progress can be compared across sessions.
6. Identify recurring skill gaps and recommend focused learning activities.
7. Keep operational and AI costs predictable.

## 4. MVP scope

### Included

- Public verified Google registration/sign-in with isolated per-user data and account export/deletion.
- Mandatory resumable onboarding gate and editable Settings for profile, Career Profile selections, Gemini key and consent.
- User-supplied Gemini API key: verify, AES-256-GCM encrypted at rest with rotation, masked display, replace/revoke; no-key and limited-mode UX; free/paid/unknown tier disclosure and actionable quota/rate/billing errors.
- Developer profile and interview preferences.
- Resume upload and versioning (PDF and DOCX).
- Job description create/edit/archive/reuse.
- Local .NET text extraction followed by Gemini semantic analysis.
- Interview setup: optional JD (pasted text), optional resume, optional target role/title, target level, channel (text/voice), duration, mode (interview/learning).
- Text interviews.
- Real-time voice interviews using Gemini Live and browser-to-Gemini ephemeral-token connection.
- Native Live API input/output transcription where supported.
- Adaptive question generation and follow-ups with backend-defined objectives and boundaries.
- Hidden per-answer evaluation; comprehensive feedback only after interview completion.
- Career profile selection with all eight published Career Profiles (see §7).
- Profile-specific competencies, assessment criteria, rubric weights, question blueprints, and progress tracking.
- C# (`.NET Backend Engineer`) and Python (`AI Engineer` and the five technical parity v6 profiles) coding exercises in Monaco Editor (interview static review, no execution) plus Coding Lab verified C# and Python challenge execution with hidden tests across 36 role-grounded easy/medium/hard challenges (16 priority-profile + 20 role-linked technical-profile challenges), reloadable attempt history, consent-gated job-grounded AI coaching from Prep Brief context, gap-driven Prep Brief coding plans with latest-attempt status and per-challenge launch.
- Topic-agnostic, source-grounded Guided Study workspaces optionally linked to a Career Profile and competency, with Markdown mission/notes/resources/learning records, explicit AI-generated numbered lessons and reference documents restricted to supplied sources, a compact lesson outline with completion, latest quiz and jump links, optional guided lesson style and bounded sub-topic focus, workspace rename and delete controls, retrieval quizzes with immediate per-question feedback and persisted attempts, lesson completion, and safe reusable Markdown viewing/editing.
- Global search / command palette (`Ctrl/Cmd+K` or the header Search trigger) searching Prep Bank questions, Interview Drills, Coding Lab challenges, current published competencies, the user's own Guided Study workspaces/lessons/resources/learning records/reference documents and latest completed interview reports; filters for content type, Career Profile and Prep Bank level; grouped bounded deterministic results with metadata badges and deep links to exact items (including Study section/item focus and report score focus); key-free and read-only with idle, loading, error/Retry, empty and refine-summary states, and no mastery, Proficiency or evidence changes.
- Curated, key-free glossary (`/glossary` and authenticated read-only `GET /api/v1/glossary`) with source-grounded plain-language definitions, optional examples, aliases, letter-grouped entries, client-side search over terms/aliases/definitions, Career Profile and Competency filters with a single Clear filters control, anchors, related term/competency-hub/Prep Bank question links, loading/error/Retry/empty states, and accessible inline term explainers across every `MarkdownView` (study lessons/references/records/notes, Prep Bank answers, drill answers and Markdown editor preview) that show a short definition on hover, focus or tap with keyboard, screen-reader and touch support while leaving code, links, raw HTML, headings, tables, unknown terms and missing/failed glossary data unchanged; entries cite validated Prep Bank questions and cover all latest published profiles/competencies. `/glossary` also supports persistent per-user glossary term progress (`glossary_term_progress` via authenticated `GET/PUT /api/v1/glossary-progress`, full replacement, user-isolated, no AI/consent/logging): inline `Progress:` labels, `Save term`/`Saved` bookmarks, `Saved only` filtering, and a reveal-then-self-rate `Practice terms` session (cap 8, needs-practice priority, `?practice={termId}` deep link, bookmark/rating toggles, errors/Retry) plus Today's Review `glossary` items for `Needs practice` ratings (2-day fixed interval; `Mark reviewed` timing only, never changes rating/saved; `Practice term` deep link). Progress rows are exported as `glossaryTermProgress` raw rows and removed by `DELETE /data`, account cascade, test reset and backup replay. Lessons are per-user generated Markdown, so entries link to competency hubs and Prep Bank questions instead of static related-lesson URLs; the glossary adds no AI calls, mastery, Proficiency, evidence or consent changes.
- AI Engineer interviews covering LLMs, RAG, embeddings/vector search, MCP and tool protocols, agents/tool calling, agent evaluation, multimodal systems, evaluation, safety, deployment, MLOps, and cloud AI platforms through conceptual, scenario, architecture, code-programming, and code-discussion questions.
- Historical interview sessions, transcripts, reports, and progress summaries.
- Skill catalog combining predefined skills and AI-discovered skills.
- AI-generated learning recommendations based on recurring gaps.
- Manual deletion of individual interviews, resumes, job descriptions, and all application data.
- Monthly AI budget control and usage ledger.

### Not included in MVP

- Collaboration, friend sharing, roles, admin dashboards, email/password or non-Google identity providers, and payments/subscriptions through the app.
- Hardened multi-tenant sandbox infrastructure or candidate package installation (Coding Lab executes C#/Python against hidden tests in a runner-capable image using a same-user process boundary).
- Audio recording storage or downloadable audio.
- Separate speech-to-text service.
- Redis, queue service, vector database, dedicated background worker, SignalR, or microservices.
- Full learning-content library or automatic generation of large courses.
- Hardened multi-tenant sandboxing or candidate dependency installation.
- Predictive hiring claims, leaderboards, social features, or complex analytics.
- Malware scanning service.
- (Account data export is included: `GET /api/v1/account/export` JSON download.)

## 5. User journeys

### First use
1. Open the application URL.
2. Sign in or create an account with any verified Google account (the configured owner email claims existing legacy data).
3. Complete mandatory onboarding: profile basics, select one or more Career Profiles and a primary, add and verify a Gemini API key or explicitly continue in limited mode, and accept the current privacy/AI notice. Incomplete deep links redirect to the current unfinished step.
4. Non-AI features stay usable without a key (documents, Coding Lab run/history, history/review, study notes/records/quiz); AI actions show per-state guidance and an Add API key call to action.
5. Optionally upload a resume or add a job description and start a baseline interview.

1. Optionally select or create a job description (pasted text).
2. Select an optional resume version.
3. Choose text or voice.
4. Choose a career profile (e.g., .NET Backend Engineer or AI Engineer).
5. Choose target level: Junior, Mid-level, Senior, Architect, or AI-assessed.
6. Choose duration: 15, 30, 45, 60, 90, or 120 minutes.
7. Choose Interview Mode or Learning Mode.
8. Review the interview plan summary (topic coverage only; do not expose hidden scoring instructions).
9. Start after the app confirms enough AI budget is reserved for the session.

### During an interview
- Ask one primary question at a time.
- Adapt follow-ups and difficulty based on answers.
- Preserve the interview's planned competency coverage.
- Interview Mode: no numeric scores, evaluation notes, or coaching shown during the session.
- Learning Mode: explicit, tiered hints may be requested for the current unanswered Turn in text Learning Mode only, up to three per question in fixed order `Nudge` → `Concept reminder` → `Worked example`; numeric scores, rubric instructions and full evaluation remain hidden until the post-session report. Hints are stored with an idempotent client request id, lock once the Turn is answered, and are included in the answer's evaluation context without crediting hint content as the candidate's own knowledge. There is no free-text hint prompt, client-selected tier or general chat tutor; Interview Mode and voice never receive hint controls or hint text.
- Warn at 90 minutes. Maximum session duration is 120 minutes.
- User can pause or end the interview at any time.

### Complete and review
1. Persist the final answer and transcript.
2. Generate the session report.
3. Show overall score, dimension scores, evidence, strengths, weaknesses, improved answer examples, and recommended practice.
4. Save all results and allow the user to reopen the complete session indefinitely.

### Recover an interrupted interview
- Save each completed answer immediately.
- Persist active question, partial transcript, state, and summary periodically (target interval: 15–30 seconds, plus on each turn boundary).
- Allow resume for 7 days after interruption.
- Resume from the last successfully saved point, not from unsaved audio.
- Reinitialize Gemini Live. If Google's resumption handle is still valid, use it; otherwise rebuild from saved transcript and summary.
- After 7 days, the session remains readable but cannot be resumed.

## 6. Interview behavior and evaluation

### Orchestration
- ASP.NET Core prepares and persists the hidden interview plan: competencies, objectives, difficulty boundaries, time allocation, coverage targets, rubric version, and adaptation rules.
- Gemini dynamically generates questions and follow-ups within that plan.
- Backend validates structured AI output and owns persistence, scoring records, budget checks, and session state.

### Evaluation rubric
Score each dimension from 1-10, supported by evidence. The default five-dimension rubric weights are shown below; current v2 role-tuned rubrics adjust weights while keeping the same dimensions (`.NET Backend Engineer` 35/25/15/5/20, `AI Engineer` 30/25/15/5/25, `Cloud & Solutions Architect` 30/30/15/5/20, `Data Engineer` 30/25/15/5/25, `ML & AI Platform Engineer` 30/30/15/5/20, `Platform & Site Reliability Engineer` 35/25/15/5/20, `Security Engineer` 35/25/15/5/20, rubricVersion `"2"`). `Engineering Manager` v2 uses role-native displayNames and weights: Technical & Product Judgment 15%, Depth of Reasoning 15%, Communication & Stakeholder Influence 25%, Decisiveness & Accountability 10%, People & Delivery Outcomes 35%:

| Dimension | Default weight |
|---|---:|
| Technical Accuracy | 35% |
| Depth of Knowledge | 25% |
| Communication & Clarity | 20% |
| Confidence & Delivery | 10% |
| Practical Application | 10% |

Overall score = weighted average, rounded to one decimal. If a dimension lacks evidence, mark it Not Assessed and renormalize the remaining weights; never invent a score. Confidence & Delivery is observational only. Do not infer a person's internal confidence from accent, gender, or speaking style alone.

Expectations scale with target level. Store rubric version, prompt version, model ID, and target level with each evaluation.

### Post-interview report
- Overall weighted score and dimension scores.
- Per-question assessment with transcript, technical accuracy, evidence, missing points, and suggested improved answer.
- Hinted Answers are flagged with a textual `Hinted` marker on the evaluation and a `Hinted answers: {n}` count near the report summary when any exist; the expanded evaluation shows the Turn's stored hint exchange (`Hints used`) with tier labels. Hints never add scores or rubric data to the session, and Learning Mode proficiency/trend exclusion, D-041 evidence rules and report scoring stay unchanged.
- Strengths and highest-priority gaps.
- Communication/grammar suggestions separated from technical correctness.
- Voice observations only when supported by available audio/transcript evidence.
- Recommended next activities: explanations, official documentation, quizzes, coding exercises, real-world scenarios, and focused mock interviews.
- Comparison with prior comparable sessions, with sample-size and rubric caveats.

### Skill progress
- Skill progress is scoped to a career profile; the same underlying skill may be mapped to more than one profile.
- Hybrid skill catalogue: profile-defined competencies/skills plus AI-discovered skills, subject to review/normalization. Discovered-skill auto-add, merge and hide remain deferred beyond Phase 3; Phase 3 ships the profile-defined skill catalogue with AI and manual assessments.
- Five proficiency labels: Beginner, Basic, Intermediate, Advanced, Expert.
- Store confidence as a `low`/`medium`/`high` label and evidence separately from the proficiency label.
- Change proficiency only when evidence across sessions is sufficient (median of the latest 3 qualifying assessments from at least 2 Interviews); low-confidence and Learning Mode assessments are stored as evidence but do not automatically change proficiency.
- Allow manual proficiency adjustment with a required explanation and preserve the AI assessment history; manual rows are append-only and never count as AI evidence.

## 7. Career profiles and competency framework

The interview engine is shared. Career specialization is data-driven and supplied through a versioned profile configuration; do not implement a separate interviewer or orchestration pipeline per role.

### Published profiles
- **.NET Backend Engineer** - C#, ASP.NET Core, Web API, dependency injection, async/concurrency, EF Core, SQL/data modeling, testing, security, performance, distributed systems, cloud/Azure, observability, and backend/system design.
- **AI Engineer** - Python/software engineering concepts (including Python static-review code writing), ML and neural-network fundamentals, LLM architecture, tokens/context, embeddings, vector search, RAG pipelines, chunking/reranking, prompt design, MCP and agent tool protocols, tool calling/agents/orchestration, agent and trajectory evaluation, multimodal systems, model selection and cost, evaluation, hallucination mitigation, safety/guardrails, observability, latency/caching, deployment/MLOps, and cloud AI platforms and gateways (including Azure AI services and Gemini where relevant).
- **Cloud & Solutions Architect** (`cloud-solutions-architect`) - cloud architecture trade-offs, Azure platform services, resilience/disaster recovery, networking, identity and governance, zero trust, data/integration/AI solution architecture, AI agent landing zones and guardrails, FinOps, operability, scalability, modernization, architecture governance, delivery and stakeholder leadership.
- **Platform & Site Reliability Engineer** (`platform-sre-engineer`) - infrastructure as code, cloud networking, platform services, Kubernetes, internal developer platform, release engineering, SLIs/SLOs/error budgets, observability, incident response/RCA, automation, capacity, reliability patterns, platform security, cost efficiency, AI infrastructure, operating AI agents and model workloads, developer enablement and compliance automation.
- **Security Engineer** (`security-engineer`) - threat modeling, risk/compliance, zero trust, cloud posture, identity and access, IaC/container security, AppSec testing, DevSecOps, secure coding, detection, incident response, AI and agent security, AI agent and model supply-chain security, security automation, vulnerability/exposure management, cryptography, governance, third-party risk and culture enablement.
- **Data Engineer** (`data-engineer`) - dimensional modeling, lakehouse storage, batch/streaming ingestion, pipeline orchestration, distributed processing, transformation semantics, data quality, governance, data contracts and federated ownership, data security, analytics serving, ML/AI data readiness, real-time analytics, pipeline reliability, warehouse cost, DataOps, data architecture, AI-assisted data engineering and stakeholder delivery.
- **ML & AI Platform Engineer** (`ml-platform-engineer`) - ML and deep-learning foundations, training/evaluation, MLOps lifecycle, training pipelines, model serving and inference optimization, AI platform architecture, Kubernetes/GPU ops, AI observability, eval-driven development, AI safety/security, AI governance, Python engineering, ML data pipelines, LLM platform services, agent runtime and tool-serving platforms, inference cost/latency, platform reliability and enablement.
- **Engineering Manager** (`engineering-manager`) - people management, hiring/team building, team health, technical direction, engineering standards, AI-native engineering, AI-augmented org design, AI portfolio investment and technical due diligence, delivery planning, agile operations, delivery risk, product partnership, stakeholder communication, budget/cost leadership, operational ownership, metrics/OKRs, security/compliance accountability, cross-org influence, org change and manager growth; behavioral-heavy question mix (concept/scenarioDesign/behavioral only in v3/v4/v5/v6) and role-native leadership rubric dimensions (Technical & Product Judgment, Depth of Reasoning, Communication & Stakeholder Influence, Decisiveness & Accountability, People & Delivery Outcomes).
- Current v3 parity files add one more competency each: Cloud `Multi-region AI resilience and failover`, Data `Late data and streaming reconciliation`, Engineering Manager `AI portfolio investment and technical due diligence`, ML & AI Platform Engineer `Eval-driven release gates for models and agents`, Platform & Site Reliability Engineer `Model gateway reliability and capacity`, Security Engineer `AI model integrity and artifact verification` (20 competencies each; role-tuned rubricVersion `"2"` weights remain). Current v4 parity files add a third competency each (21 total, rubricVersion `"2"` weights unchanged): Cloud `Sustainable and carbon-aware cloud design`, Data `Data product strategy and adoption`, Engineering Manager `Human-AI collaboration and team learning`, ML & AI Platform Engineer `Inference FinOps and capacity economics`, Platform & Site Reliability Engineer `Multi-cloud networking and edge resilience`, Security Engineer `Post-quantum cryptography migration`. Current v5 parity files add a fourth competency each (22 total, weights unchanged): Cloud `Confidential computing and data sovereignty`, Data `Warehouse FinOps and workload governance`, Engineering Manager `Crisis communication and board reporting`, ML & AI Platform Engineer `AI regulatory compliance and audit readiness`, Platform & Site Reliability Engineer `Chaos engineering and resilience validation`, Security Engineer `Board risk reporting and security investment`. Current v6 parity files add Python static-review code writing with `codeWriting: 0.10` at every level for the five technical profiles (Cloud, Data, ML platform, SRE and Security; v5 22 competencies and rubric weights preserved) and one delivery-forecasting depth competency for Engineering Manager (`engineering.delivery-forecasting-risk`, `Delivery forecasting and risk management`, 23 total; behavioral mix and rubric unchanged).

All eight profiles reuse the same profile, competency, rubric, interview-plan, and progress abstractions. The 2027+ expansion research, evidence, .NET-backend roadmap alignment and linked-skill assessments are documented in `docs/CAREER_PROFILE_RESEARCH_2027.md`. There are no planned-only profiles remaining.

### Career Profile explorer and Learning Map
Signed-in users can browse published Career Profiles at `/career-profiles` and study a Learning Map for the selected profile: the profile description, a target-level selector, a suggested learning order derived from coverage weight and current Proficiency, competencies grouped by category with coverage weights and the target-level expectation, linked skills with current Proficiency plus evidence count, confidence and last-assessed date, rubric dimensions with weights, coding capability, profile-filtered Coding Lab practice links, the current default marker, and actions to start an interview, view progress or change the default profile. Each Suggested learning order priority and competency card includes a `Practice` link to a learning interview for the selected profile/level with a `competency` query parameter that guarantees that competency is included in the interview plan (unknown keys are ignored). When priorities exist, the Suggested learning order card also offers `Save suggested priorities`, persisting the top 3 uncompleted server-ranked priorities as active learning-plan items and linking to Progress; completed priorities are skipped and remain completed. The map uses existing Career Profile, progress and Coding Lab challenge APIs plus the dedicated study rubric endpoint; it shows no hidden blueprint fields (no scenario seeds, question-type mix or plan fields), while rubric evidence requirements and scoring anchors are returned only by `GET /career-profiles/{key}/rubric` and shown as scoring-guide disclosures; treats the skills, rubric study and Coding Lab overlays as best-effort, and falls back from `ai_assessed` or invalid learning levels to the developer default level, then `mid`. Ended interviews request their exact profile version via `?version=` for study guidance so historical study prompts stay aligned with the interview snapshot. Interview setup renders each profile's API description and links to the explorer instead of hardcoded hints or coverage chips, and uses profile-neutral Coding Lab note copy.

### Profile contract
Each profile has a stable key, display metadata, version, lifecycle status, target-level expectations, competencies, skill mappings, default rubric dimensions/weights, question-type blueprint, and optional coding-language capabilities. Weights and coverage are configurable per profile and may be adjusted by a selected job description; no illustrative weighting is hardcoded globally. Each interview snapshots the selected profile version and resolved competency/rubric configuration so later edits cannot change historical reports.

A job description can influence competency selection and emphasis, but cannot silently change the selected career profile. The user can explicitly change the profile before the interview starts. The setup-time Job Description/Career Profile mismatch warning is deferred (D-079); no mismatch warning or mismatch error code is implemented.

### Progress and learning
Maintain separate proficiency views per profile (no readiness score in MVP). Shared skills can contribute evidence to more than one profile only through explicit competency mappings; do not automatically copy a score between unrelated competencies. Learning recommendations are tagged to the profile and competency that motivated them.

Progress includes a persisted per-profile Learning Plan: saved active plan items (`learning_plan_items`, with completed history counted) can be created from the top suggested priorities and completed explicitly. For each active item Progress shows competency metadata, computed mastery (`Not started`/`Developing`/`Proficient`) and score/100 from interview evaluation, evaluated Practice Drill (including matched Prep Brief drill) and Coding Lab evidence counts, last practised date, spaced-review date/due state (1/2/7-day intervals), a targeted Practice link with the competency query, and a ranked Next best action (review-due first, then lowest/null mastery, coverage weight and profile order). Suggested priorities exclude completed keys; saving is idempotent for active rows and after completion can save the next uncompleted priorities. When no plan is available the existing Progress sections still render.

Today's review surfaces due spaced-review work across Career Profiles: the Dashboard shows a `Due for review` card and `/review` (`Today's review`) renders at most 5 mixed round-robin items in fixed order learning plan -> quiz miss -> drill -> Prep Bank -> glossary with full due counts, a Manila-formatted `today` date and an empty state with the next learning-plan review date when one exists. Candidates are due active Learning Plan competencies (computed mastery including review completion timing), questions missed in each lesson's latest quiz attempt, Interview Drills rated `Needs more practice`, Interview Prep Bank questions rated `Needs practice`, and Glossary terms rated `Needs practice` with a rating timestamp; quiz misses expose question ids, lesson/workspace links and the stored question prompt/options for in-place recall, never answers, explanations, answer keys or results, and in-place recall checks use the non-persisting quiz-check endpoint so no quiz attempt is created. Prep Bank recall reveals the model answer, rubric signal and source and rates/bookmarks through the existing progress endpoints preserving stored drafts, and Interview Drill recall reveals catalog prompt, key points and model outline progressively and rates through the existing drill progress endpoint, all key-free and without scheduling changes. `Mark reviewed` posts a review completion (`review_completions`: source, opaque canonical item key, timestamps only) which hides the item and schedules the next review using the existing 1/2/7-day Learning Plan rules or 2-day weak-item rules; glossary completions suppress from the rating timestamp and never change the term's rating/saved/ratedAt, and completions are timing only, never mastery, Proficiency or evidence, and updates are in-app only (no email, push or background reminders). The Dashboard card summarizes non-zero sources in fixed order (including `glossary` last) with singular/plural copy, previews up to 3 items and links to `/review`; `/review` links each item to Practice/Study (learning plan), the lesson anchor (quiz), `/drills?profile=&drill=` (drill), `/drills?profile=&competency=&question=#prep-bank` (Prep Bank `Open question`) or `/glossary?practice={termId}` (glossary `Practice term`), replacing Practice with the existing settings link when AI is blocked while Study/Open lesson/Open drill/Open question/Practice term/Mark reviewed remain available without a key. Prep Bank bookmark/rating/draft state and Glossary saved/rating state never feed mastery; only a `Needs practice` Prep Bank or Glossary rating becomes a 2-day fixed-interval review item and clearing it or rating `Got it` removes it; a bookmark or draft alone is never due and completion orphans stay ignored until full deletion paths.

Assessment and study outputs are grounded in the authored Career Profile framework: evaluation prompts receive the competency description and judged-level expectation from the interview's profile version; text `ai_assessed` interviews step each evaluated turn's judged level from the prior assessed-dimension average (>=8 up, <=4 down, clamped, voice keeps mid); report prompts receive plan objectives and profile-version competency descriptions; Prep Brief prompts receive a bounded Career Profile framework block; interview Practice Drills use their competency guidance while Prep Brief drills map their question to the best-matching profile-version competency and receive its description and judged-level expectation when there is positive token overlap (zero overlap or no competencies leaves guidance empty); and the client-side study prompt includes the Career Profile name, target-level expectations and rubric weights fetched for the ended interview's exact profile version when available.

### Guided Study

Guided Study is a per-user, topic-agnostic study workspace with Markdown mission and notes, resources (`knowledge`/`community`, optional http/https URL and notes), numbered Markdown lessons, reference documents, learner-authored learning records and persisted quiz attempts. Workspaces may optionally link a current published Career Profile and one of its competencies; creating one from a selected competency requires no typed input because the topic defaults to the competency display name and curated resources for that profile-version competency are seeded automatically (users can still add, edit or remove resources). A curated resource catalog covers every competency of every latest published Career Profile with at least two validated reachable sources; workspaces never change Interview, Learning Plan mastery/spaced-review or Prep Brief rules and add no mastery evidence. Lesson and reference generation is explicit and consent-gated, requires at least one saved resource (no model-memory fallback and no AI call without resources), fences topic/mission/notes/resources/records/outcomes/profile evidence as untrusted data, cites only provided resources or app evidence, chooses one workspace resource as the lesson primary source, bounds sizes, returns a mission-tied lesson with one win, 2-4 retrieval questions with balanced correct answers and 1–2 key-free Explain it back short-answer prompts (learner prompt, key points, resource-grounded reference answer and optional citations), and rejects unusable output without persisting anything. Lesson and reference prompts (`study-lesson-4`/`study-reference-2`) require a `**Summary.**` opening of 1 to 3 plain sentences for non-technical readers, ASD-STE100 Simplified Technical English (sentences of 20 words or fewer, one idea per sentence, active voice, present tense, common words, no idioms or slang, one term for one thing, technical terms defined once), paired minimal standard-library C# and Python example fences only where code clarifies, and plain-label Mermaid diagrams only where a picture helps; they forbid browsing and outside sources, use only supplied resources, mission, notes, app evidence and allowed source ids, and include example output shapes citing only supplied allowed source ids. Lesson generation accepts one optional style (`simpler`, `deeper`, `more-examples`, `shorter`) and an optional bounded `focus` (trimmed, at most 200 characters); options are validated before workspace/AI lookup, sent only as normalized style and fenced untrusted focus inside the supplied-resource rules, never persisted or returned in lesson views, and recorded through `promptVersion` and `inputHash`. The pasted interview study prompt carries the same writing, summary, C#/Python example, Mermaid and no-browsing rules. Interview host prompts/versions stay unchanged by hints (`interview-turn-6`, `report-4`, `voice-live-2`; `answer-eval-6` adds stored same-Turn hint context). Quizzes offer a per-question `Check answer` that grades one selection without persisting an attempt, keep the full `Check answers` submission that persists one complete attempt, offer `Retry missed only` that preserves previously correct answers in a new full attempt, and show per-lesson attempt history with selected vs correct answers and explanations; missed question ids are derived from stored results and feed Today's review from each lesson's latest attempt (only canonical ids present in the stored quiz are shown), and study still adds no mastery or spaced-review evidence. Completing a lesson and writing learning records drive later lessons' ZPD context. Each lesson with Explain it back prompts renders a key-free `Explain it back` self-check in the lesson quiz container before the retrieval quiz: a short explanation textarea (2,000-character client cap), reveal/hide key points, self-checked key-point checkboxes with a plain count, Markdown reference answer, optional citation labels and `Save as learning record` through the existing learning-record POST (title clipped to 200 UTF-16 code units, loading/success/error states, editing clears saved state); attempts, reveals and checks stay in component memory only (no storage, quiz attempt, mastery, Proficiency, review scheduling or AI call), and legacy lessons without prompts render unchanged. A compact `Lesson outline` before the lesson list (absent when there are no lessons) shows plain-anchor jump links in lesson order with `Completed`/`Not completed` and `Latest quiz: c/t`, `Quiz attempts: N` or `Quiz not attempted`; jumping focuses the lesson target synchronously while keeping native hash navigation. The workspace header provides inline rename (`PUT` with the existing `{ topic, missionMarkdown, notesMarkdown }` contract, trimmed required topic, `router.refresh`) and delete through the shared confirm dialog (`DELETE` cascade, `Delete this workspace`/`Delete workspace`, navigating to `/study`), with no archive and no schema change. Style/focus controls share the existing disabled reasons and send a JSON body only when an option is chosen; quiz attempt history is reused unchanged. The reusable Markdown viewer renders GFM with house tokens, fenced code blocks and Mermaid diagrams rendered in strict mode with sanitized SVG or a safe code fallback, with no raw HTML or unsafe URLs; the Markdown editor uses raw Markdown with live preview, save/cancel, busy/error states and an unsaved-change guard. Study entries appear in navigation (`/study`, `/study/{id}`), Progress Learning Plan active items and Career Profile Explorer links pre-linked to a workspace. AI Consent version `2026-12-21-study-focus` names Guided Study inputs (including any requested lesson focus or style) alongside multi-user, user-key and free-tier disclosures while voice consent remains `2026-12-19-user-keys`; study never changes mastery/Proficiency.

### Competency Learning Hub

`/career-profiles/{profileKey}/competencies/{competencyKey}` is a read-only Competency Learning Hub for the current published Career Profile version, backed by `GET /api/v1/career-profiles/{profileKey}/competencies/{competencyKey}/hub`. It shows the public competency description, category, coverage weight, target-level expectation (from the developer profile's saved default target level with the existing Mid-level fallback) and an expandable all-level expectations disclosure, the user's computed mastery state/score/evidence counts/last-practiced and review timing (same rules and evidence loader as Progress and Today's review; never written by the hub), curated study resources even before a workspace exists, the user's existing study workspaces, Prep Bank question previews, Interview Drills and linked Coding Lab challenges. It never returns rubric anchors, evidence requirements, scenario seeds, hidden harnesses, model answers, rubric signals, prompts or raw evidence. Reading the hub, curated resources, Prep Bank previews/answers, Interview Drills, Coding Lab tests and Study workspace actions never changes mastery or Proficiency, adds no persisted data, and makes no AI call or consent check. Curated resources, Prep Bank questions, Interview Drills and Coding Lab tests work without a Gemini API key; Practice (a learning interview) is replaced by the existing `Add Gemini API key` (`/settings#gemini-key`) or `Review AI consent` (`/settings#privacy`) settings link with explanatory copy when AI is blocked, while Study (`/study?profile=&competency=`, prefilled form only, never auto-creating a workspace or lesson), Prep Bank review questions (`/drills?profile=&competency=&question=#prep-bank`) and Coding Lab remain available. "Study this gap" links appear only for competencies in the current published profile: report per-question completed action rows and missed-coverage chips, Progress learning recommendations and learning plan items, and a `Learning hub` link on each Career Profile explorer competency card; historical/frozen reports and free-text gaps/dimensions keep their existing evidence/report links and no guessed links. `/drills` accepts optional `competency` and `question` query values and applies a one-shot Prep Bank prefill when the starting profile's bank first becomes available, with answers remaining reveal-only. No schema, migration, new persisted state, AI consent change or mastery/Proficiency write is introduced. A key-free `Start here` guided path card sits directly under the page header with a 10/20/30-minute session selector over five ordered steps (know the target, learn, check terms, recall and practice, prove it) linking to the existing hub anchors and Prep Bank, glossary, Interview Drill, Coding Lab, Study and learning-interview destinations. Its checklist and session state is session-local in component memory only: nothing is saved, no API or AI call is made, and checking steps is not mastery, Proficiency, Prep Bank progress or review evidence. The glossary page accepts optional `?profile=&competency=` raw keys from the path and prefills its existing filters (valid profile required; a valid pair maps to the composite competency select; otherwise `all`) without changing the glossary API or history behavior.

### Interview prep bank

The repository ships a source-validated Interview Prep Bank in `content/interview-prep/<profileKey>.json` covering every competency of every latest published Career Profile at `junior`, `mid` and `senior` levels (522 questions: 174 competency x level cells, one validated item per cell). Each item includes the interview question, an accurate model answer, a rubric signal naming the profile's rubric dimension(s) and observable evidence, the level tag and one live authoritative citation. Separate author subagents drafted each profile bank and separate validator subagents checked every question/answer against its cited page, fixing 61 items and dropping none; all 455 unique source URLs returned HTTP 200 on the original sweep. After the ML `ai-governance` senior citation update (EUR-Lex HTTP 202 moved to the European Commission AI Act page), the prep bank has 454 unique source URLs; the combined prep-bank and drill catalog has 457 unique URLs across 573 citations, all HTTP 200. Every model answer now starts with a 1 to 3 sentence plain summary for non-technical readers, uses ASD-STE100 Simplified Technical English, adds paired minimal standard-library C# and Python examples and/or a plain-label Mermaid diagram where they help, and keeps its existing citation except 11 source objects: five OWASP GenAI Top 10 entries across 10 items moved to their official GitHub source markdown files (after `genai.owasp.org` returned HTTP 403) and the ML `ai-governance` senior item moved to the European Commission AI Act page; every rubric signal is rewritten in short plain sentences while keeping the profile's rubric dimension names. Curated Interview Drills likewise use Markdown answers with a summary, code and diagrams where applicable, and each drill lists validated live authoritative sources. Markdown code blocks and Mermaid diagrams render safely in both the prep bank panel and drill deck (strict Mermaid, sanitized SVG, safe code fallback, no raw HTML or unsafe URLs). Automated tests enforce profile/version alignment, full coverage, rubric-dimension naming, citation URL validity, global unique ids/questions and the summary, sentence-length, fence-pairing and diagram rules; a content validator and snippet runner check every Mermaid diagram, compile/run every C# and Python sample, and compare each C#/Python pair's stdout for agreement. Every profile's full prep bank is integrated on `/drills` through the read-only `GET /api/v1/interview-prep/{profileKey}` endpoint and optional key-free active practice persisted through `/api/v1/prep-bank-progress`: switching Career Profiles loads that profile's 57-69 questions, level filters (`All`/`Junior`/`Mid`/`Senior`), a competency selector, status and `Saved only` filters, draft answers, post-reveal self-ratings and saved questions narrow and track practice, and each selected question reveals its model answer, rubric signal and external source citation without needing a Gemini key. See `docs/CONTENT_VALIDATION.md` for coverage counts, validation method and reject summary.

### Interview Drills

The `/drills` Interview Drills page offers curated, key-free practice prompts with hidden key points, a model answer outline, an optional follow-up probe and a self-rating (`Needs more practice`, `Solid` or `Strong`) for every published Career Profile. Interview Drills are distinct from Practice Drills (the AI-evaluated re-answer of a graded question) and never write `skill_assessments`, `learning_plan_items`, mastery, Proficiency or Prep Brief evidence. Self-ratings are persisted per user on the server (`interview_drill_progress`) through authenticated APIs so they survive sign-out, reloads and devices; resetting a profile's progress deletes that user's saved ratings for that profile, and no Gemini key or AI call is used. `Needs more practice` ratings feed Today's review as drill items until re-rated, reset per profile or marked reviewed (2-day interval), and `/drills` accepts optional `profile` and `drill` query focus so review links open a specific starting-profile drill; drill ratings and review completions never change mastery or Proficiency. Each drill card also offers an optional `Write your answer (optional)` textarea that stays in component memory until the learner explicitly requests AI feedback through the shared `AI answer coach` panel (`Get AI feedback`/`Get new feedback`, key/consent/budget gated with a limited-mode notice and settings links). Requesting feedback saves the answer snapshot plus normalized AI feedback separately in `answer_coach_evaluations` so it survives reload and restores the textarea when there is no newer local typing, announces `AI feedback ready.`, and never changes the saved drill rating, key-free reveal/replay behavior, mastery, Proficiency, evidence, reports, Practice Drills or review scheduling; failures preserve the draft, rating and prior feedback, and stored feedback for removed drill ids is ignored. No AI runs on typing, revealing or rating.

### Prep Bank active practice

The Interview Prep Bank supports an optional key-free active-practice mode persisted per user on the server (`prep_bank_progress`) through authenticated `GET/PUT /api/v1/prep-bank-progress` routes: a bounded draft answer (max 2000 trimmed characters) can be written before reveal and compared with the model answer, self-ratings `Needs practice` / `Got it` are allowed only after reveal and derive the statuses `Not practiced` / `Needs review` / `Strong`, questions can be bookmarked (`Save question` / `Saved`), and status (`All statuses`/`Not practiced`/`Needs review`/`Strong`) and `Saved only` filters combine with the existing level and competency filters. Drafts and bookmarks never become review items; only a `Needs practice` rating feeds Today's review as a Prep Bank item (description `Rated Needs practice.`, 2-day fixed interval, deep link `/drills?profile=&competency=&question=#prep-bank`), and `Got it` or `Clear rating` removes it. Prep Bank active practice works without a Gemini key or AI consent, makes no AI call on its own, logs no draft text, and never changes mastery, Proficiency, Learning Plan evidence, `skill_assessments` or Prep Briefs (Q1/Q4/Q5: Prep Bank self-ratings/drafts/bookmarks are a separate review tool, review completions are timing only, active practice is key-free). A saved draft is sent to Gemini only when the learner explicitly requests AI feedback in the shared `AI answer coach` panel (`Get AI feedback`/`Get new feedback`, key/consent/budget gated with a limited-mode notice and settings links, never automatic on typing/saving/revealing/rating). That request reuses `answer-eval-6` unchanged, stores the trimmed snapshot and normalized feedback (dimensions, strengths, weaknesses, improved answer) separately in `answer_coach_evaluations` so it survives reload, and never saves or changes the draft, rating, saved flag, review state, mastery, Proficiency, Prep Briefs, Practice Drills, reports or evidence; failures keep the draft, rating and prior feedback, source-gone errors show `This Prep Bank question is no longer available for AI feedback. Your draft and rating are unchanged.`, and feedback uses only the saved unchanged draft.

### Coding Lab learning layer

Every Coding Lab challenge includes key-free learning content: visible example test cases separate from the hidden harness, three server-owned progressive hints revealed one click at a time (approach nudge, high-level outline, edge cases and pitfalls), static status-based failure guidance on non-passing results, and a reference solution with explanation and time/space complexity shown automatically after any passing attempt or after an explicit reveal once the user has at least one persisted attempt for that challenge. Examples and hints are public challenge metadata; the reference solution is never in the default challenge list and is served only by the attempt-gated `GET /api/v1/coding-challenges/{challengeKey}/solution` route (403 `CODING_SOLUTION_LOCKED` before any attempt, any persisted attempt status unlocks). Hint reveal state lives in component memory only and nothing is persisted or sent to AI. No schema, migration, new persisted data, AI call, prompt, budget or AI consent change is introduced; hidden harnesses and hidden tests stay hidden.

## 8. Coding interview requirements

- Monaco Editor in the text interview workspace; coding exercises are text-channel only and voice plans exclude them.
- Static-review code writing supports C# (`.NET Backend Engineer` v3) and Python (`AI Engineer` v2 and `cloud-solutions-architect`, `data-engineer`, `ml-platform-engineer`, `platform-sre-engineer`, `security-engineer` v6) in Monaco Editor; Engineering Manager has no supported static-review capability and discusses snippets as text. Interview code is never compiled or executed.
- Support conceptual, behavioral (Engineering Manager), code-reading, debugging, and hands-on code-writing prompts.
- Gemini evaluates likely correctness, readability, complexity, maintainability, and language conventions.
- Ask the user to explain edge cases and tests.
- Clearly disclose that without compilation/execution the application cannot prove the code builds or passes tests.
- Coding Lab provides verified C# and Python test execution across thirty-six role-grounded easy/medium/hard challenges (eight each for .NET Backend Engineer and AI Engineer plus four role-linked challenges each for Cloud & Solutions Architect, Data Engineer, ML & AI Platform Engineer, Platform & Site Reliability Engineer and Security Engineer) with reloadable attempt history and restore, visible example cases and three progressive on-demand hints per challenge, static status-based failure guidance, an attempt-gated reference solution with explanation and time/space complexity after a passing attempt or explicit reveal after at least one attempt, consent-gated AI coaching feedback grounded in the active Prep Brief's job/resume/focus context when launched from it, and Prep Brief launch into gap-driven targeted coding practice with latest-attempt status in a runner-capable image; the learning additions are key-free and add no schema, migration, AI call or consent change, and hardened multi-tenant sandboxing remains a later phase.

## 9. Document processing

- Accept PDF and DOCX only.
- Upload directly from browser to private R2 using short-lived presigned URLs issued by the API.
- Verify extension, MIME type, and file signature; generate random object keys.
- Extract text/structure locally in .NET using maintained PDF and Open XML libraries.
- Apply configurable file-size/page-count/parser-time limits; reject encrypted, malformed, or unsupported files with a useful fallback.
- Use Gemini for semantic extraction (skills, experience, responsibilities, requirements, seniority signals) and return schema-validated JSON.
- Cache structured extraction by source hash + parser/prompt/model version; there is no separate approve step, and user edits to the analysis become the cached result (D-044).
- Preserve original file and editable extracted text.
- No malware scanning service in MVP; this is a documented residual risk.

## 10. Data retention and privacy

- Interview history, transcripts, feedback, resumes, job descriptions, and extracted content are retained indefinitely until manually deleted. Guided Study workspaces, resources, lessons, references, learning records and quiz attempts are retained until the workspace or all data is deleted; study inputs (including seeded curated resource notes the user keeps in a workspace) are sent to Gemini only on explicit generation request under the current AI Consent and are never logged.
- No app-side raw audio recordings are retained.
- Transcripts may contain sensitive personal or employer information; keep them private and exclude from logs.
- Explain that content is sent to Google Gemini for AI features and obtain explicit consent before first AI operation.
- Disclose tier data use for every user key: Google states paid-tier content is not used to improve products, while free-tier content may be used to improve products; unknown tier is disclosed as unconfirmed and never presented as paid. The legacy owner's app-managed key should use the paid tier.
- Delete active DB records and R2 objects immediately on user request. Backup copies expire under the 30-day backup lifecycle. Maintain a minimal deletion tombstone in a separate R2 prefix so restored backups cannot resurrect deleted data.

## 11. AI budget

- Configurable monthly ceiling: ₱500–₱1,000.
- Warning at 80% of the ceiling.
- Reset at 00:00 on the first day of the month in `Asia/Manila`.
- Track text, audio input, audio output, model, operation, and estimated/actual PHP cost.
- Reserve estimated spend before beginning an interview. Do not start if the reservation cannot be made.
- A reservation for an active interview is protected so the app does not abruptly stop a session solely because the monthly threshold is crossed by unrelated operations.
- At the cap, block new AI work. If the active session exceeds its reserved amount, finish the current turn, save state, and pause gracefully.
- This is an application-side cost guard, not a guarantee against provider billing lag or pricing changes. Provider billing alerts and quotas are additional safeguards.

## 12. Non-functional requirements

- Responsive desktop/tablet/mobile experience.
- WCAG 2.2 AA baseline.
- Secure HTTP-only cookies, CSRF protection, HTTPS, an origin-locked API, and secret management.
- REST API versioned under `/api/v1`.
- UTC persistence and Manila display.
- Idempotent answer persistence, report generation, and AI usage reservations.
- Retry transient AI failures with bounded backoff; never lose a saved answer because evaluation failed.
- Structured operational logs only; no transcripts, resumes, code, audio, or API keys in logs.
- Keep model IDs and prompt versions in configuration, not scattered through application code.

## 13. MVP acceptance criteria

- Any verified Google account can register and sign in; private data is isolated per user (a second user cannot read or change the first user's data), and the legacy owner retains existing data.
- New users cannot reach main routes or non-onboarding APIs until onboarding completes; onboarding is resumable and editable in Settings.
- Users can select multiple Career Profiles with one primary; quick-start defaults use the primary.
- Each user's Gemini key is verified, encrypted at rest, masked, replaceable/revocable and never observed in plaintext (logs, responses, database, export); all text and Live calls use the user's resolved key with no fallback.
- Missing/invalid/revoked keys show distinct actionable messages; non-AI features stay usable; free-tier/unknown-tier disclosure is non-blocking and quota/rate/billing errors are actionable.
- Account export and deletion cover account, data and stored key; delete-all is user-scoped.
- AI answer coach feedback for saved Prep Bank drafts and optional Interview Drill answers runs only on explicit request, requires current AI consent and an available key/budget, stores normalized feedback separately so it survives reload and restores the drill answer without overwriting typing, never changes drafts/ratings, announces/scopes pending and errors accessibly, shows the limited-mode notice with disabled controls, and stays isolated from mastery, Proficiency, evidence, reports, Practice Drills, Prep Briefs and Today's Review; export/deletion/test reset/backup replay include `answer_coach_evaluations`.
- Resume and JD uploads work with validation, extraction, editing, and version preservation.
- Text and voice interviews can be started, paused, completed, and recovered.
- A 120-minute voice interview survives periodic Live API connection resets using compression and session resumption.
- User transcript and AI transcript are persisted; no app-side audio files are created.
- Interview plan controls competency coverage; Gemini adapts within its constraints.
- No in-session score is exposed in Interview Mode.
- Post-session report includes rubric scores and evidence.
- C# and Python coding exercises are reviewed without executing code.
- All published career profiles (including the two original MVP profiles) produce profile-appropriate interview plans, questions, rubric-based reports, skill evidence, and separate progress views.
- A session stores the exact profile version and competency/rubric snapshot used.
- A user can switch between published Career Profiles without losing or mixing progress between profiles.
- AI Engineer interviews assess LLM, RAG, agents, evaluation/safety, deployment, and MLOps competencies; AI Engineer candidates also get Python coding practice in Coding Lab with verified hidden tests.
- History is retained until manually deleted.
- AI budget reservation, 80% warning, hard application cap, and Manila reset work.
- Weekly backups are uploaded to R2 and a restore drill is documented.
- Core screens meet accessibility and responsive acceptance checks.
- The glossary page searches terms, aliases and definitions, combines Career Profile and Competency filters with one Clear filters control, persists per-user progress (saved flag and paired `Needs practice`/`Got it` rating) with inline progress labels, saved bookmarks, `Saved only` filtering and a reveal-then-self-rate `Practice terms` mode (cap 8, deterministic priority, `?practice={termId}` deep link, error/Retry states, no AI key or mastery/Proficiency/evidence change), resolves related term links (including resetting filters for a hidden target) and links to current competency hubs and Prep Bank questions; `Needs practice` terms feed Today's Review as `glossary` items with a 2-day fixed interval and a `Practice term` deep link; inline term explainers work with keyboard, screen reader, touch and print, skip code/links/raw HTML/headings/tables, normalize malformed glossary payloads safely and render unknown terms and missing glossary data unchanged.
