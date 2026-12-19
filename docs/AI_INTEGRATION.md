# Gemini Integration Specification

**Provider:** Google Gemini Developer API | **MVP provider count:** one

## 1. Model routing

Use configuration aliases; do not hardcode model IDs throughout the codebase.

| Alias | Workload | Routing intent |
|---|---|---|
| `gemini.text.economy` | Resume/JD semantics, extraction normalization, routine summaries | Lowest-cost model that passes structured-output quality tests |
| `gemini.text.reasoning` | Interview plan, adaptive questions, answer evaluation, C# and Python code review, final report | Stronger model for technical reasoning and evidence quality |
| `gemini.live.voice` | Real-time voice conversation | Current stable Live model available to the selected Gemini Developer API project |

The model catalogue changes. The current documentation contains different example model IDs across Live API pages and pricing pages. Resolve exact IDs in the actual AI Studio project during the implementation spike; persist the selected ID and version in `model_config_version` for each interview.

## 2. Provider abstraction

Implement one `IGenerativeAIProvider` adapter for Gemini. Keep domain/application contracts provider-neutral so changing model IDs or adding a future provider does not require domain changes. Do not implement multi-provider failover in MVP.

Example application abstractions:
- `IInterviewPlanGenerator`
- `IInterviewTurnGenerator`
- `IAnswerEvaluator`
- `ICodeReviewEvaluator`
- `IDocumentSemanticAnalyzer`
- `ISessionReportGenerator`
- `ILiveTokenIssuer`

## 3. Structured output

- Use JSON schema / typed structured output where supported.
- Validate all AI outputs server-side with strict DTO validation.
- Reject unknown profile/competency/skill IDs, competencies outside the session snapshot, invalid difficulty jumps, invalid profile-specific scores/weights, missing evidence, or malformed output.
- Retry malformed structured output once with a repair instruction; if still invalid, keep the answer and write no evaluation for that Turn, so the failure surfaces as an unassessed report dimension.
- Never trust model-generated IDs, object keys, SQL, URLs, or authorization decisions.

## 4. Profile-aware interview orchestration

Backend resolves the selected published career-profile version and stores the Interview snapshot as immutable version foreign keys (career profile version and the selected Job Description/Resume versions) plus the derived plan JSON. The plan is a derived snapshot — selected competency weights, objectives and seeds, question mix, difficulty, time allocation and follow-up rules — not a copy of the rubric or blueprint; the referenced versions never change. The plan JSON carries competency coverage, question mix, difficulty bounds, time allocation, follow-up rules, and the turn template's `promptVersion` (`interview-turn-6`) and `modelId`. A profile version may add optional `codeWriting` to its question mix only when it declares a `csharp` or `python` static-review capability (`.NET Backend Engineer` v3 declares `csharp`; `AI Engineer` v2 and `cloud-solutions-architect`, `data-engineer`, `ml-platform-engineer`, `platform-sre-engineer` and `security-engineer` v6 declare `python`). Voice plans remove `codeWriting` and renormalize the remaining shares (keeping optional `behavioral`), so voice plans never contain coding exercises; text plans keep the full mix. When the mix contains `behavioral` (Engineering Manager), turn prompts ask for a specific, believable past example with Situation/Task/Action/Result and measurable outcome. JD/resume signals can tune emphasis within the selected profile. Gemini dynamically generates questions and follow-ups only within that snapshot. Turn prompts include `CodingExerciseTemplates` guidance: `codeWriting` guidance when the plan's mix includes it, matching the exact profile version's static-review language (short realistic C# or Python exercise, expected behaviour and constraints, starter signature, explain edge cases and tests, statically reviewed and not compiled or run; a missing language falls back to C# guidance), and Python-snippet text-only guidance only when the exact profile version has no supported static-review capability and the mix includes `codeReading`/`diagnoseDebug` (interview code exercises stay statically reviewed and non-executing; Coding Lab separately provides verified C#/Python execution in the runner-capable image). Each answer transcript is persisted, then the next question and the evaluation of the answered Turn run as two provider calls in parallel — the evaluation in its own child DI scope with its own `AppDbContext`, so neither blocks the answer response. The backend upserts the Evaluation, which holds the scores plus a non-scoring Directive. The Directive is stored on the Evaluation, and a new question sees only directives one completed turn behind, so a Directive steers a later turn or topic change rather than the immediate next question (D-042, D-043).

For direct Live sessions, issue ephemeral tokens with locked model and supported connection constraints. Keep the system instruction/constraints server-controlled to the extent supported by the token API. Do not allow client-provided setup to override the application's safety or interview rules.

## 5. Voice integration

- Browser captures microphone input and connects directly to Gemini Live via WSS.
- ASP.NET Core authenticates the user and issues a short-lived ephemeral token.
- Use one-use token configuration and a short `newSessionExpireTime` window; refresh through the backend when necessary.
- Enable input and output transcription when supported by the selected model.
- Persist text transcript segments from the browser to the API with sequence numbers and idempotency keys.
- Do not save raw audio files in R2 or PostgreSQL.
- Handle `setupComplete`, `serverContent`, `inputTranscription`, `outputTranscription`, `turnComplete`, `sessionResumptionUpdate`, `goAway`, and WebSocket close/error events.
- Reconnect on `goAway` before connection termination; enable context compression for sessions longer than 15 minutes.
- On app-level resume after provider token/handle expiry, start a fresh Live session using the persisted transcript and summary.

## 6. Privacy distinction

The application does not retain raw audio recordings. However, enabling Gemini Live session resumption can involve temporary provider-side session context, including audio prompts and model outputs. The consent notice must describe this provider-side behavior accurately. If strict zero provider-side audio retention becomes a requirement, session resumption behavior must be re-evaluated and may reduce continuity.

## 7. Profile and evaluation consistency

- Version career profiles, competency mappings, prompt templates, model configuration, rubric definitions, and output schemas.
- Persist the exact profile and document version foreign keys plus the derived plan JSON with each Interview; the referenced versions never change, so historical sessions are never reinterpreted using the latest profile catalogue.
- Keep progress and learning recommendations scoped to the profile that generated the evidence.
- Store the versions used with each interview and evaluation.
- Use the same rubric weights for comparable sessions.
- Evaluate every answer internally; reveal complete scores and coaching only after interview completion.
- Confidence-aware scoring: skill assessment confidence is stored as a `low`/`medium`/`high` label; low-confidence and Learning Mode assessments are retained as evidence but never qualify toward proficiency.
- A Turn has exactly one Evaluation: a re-evaluation upserts the row by `turn_id` instead of adding an immutable version.
- Evaluation prompts receive the Turn competency's mapped skills (from the interview's exact profile version) and request per-skill `skillAssessments` (`skillKey`, `proficiency`, `confidence`, `evidence`). They also receive the Turn competency's description and judged-level expectation from the interview's exact profile version (`answer-eval-5`; both capped at 1000 characters, omitted when blank, and malformed or missing `LevelExpectations` JSON degrades to empty without failing evaluation). `EvaluationValidation.NormalizeSkillAssessments` trims and lowercases labels, keeps only mapped skills, drops unknown, duplicate, blank, invalid or evidence-over-2,000-character entries. `AnswerEvaluationService` replaces the Turn's `source = "ai"` `skill_assessments` rows in the same transaction as the Evaluation upsert (and in the concurrent-evaluation recovery path), so re-evaluation replaces rows instead of appending. Manual assessments are append-only rows with a required explanation and never count as AI evidence. Historical evaluations/reports are not backfilled with skill assessments. Interview Practice Drill evaluations receive the interview profile version's competency description and judged-level expectation; Prep Brief drills map the question to the best-matching competency of their exact profile version by token overlap (displayName+description, tie by sort order) and receive its trimmed description and judged-level expectation; zero overlap or no competencies leaves guidance empty. `POST /interviews` accepts optional `targetCompetencyKey`; when it matches a profile competency, the text plan guarantees its inclusion while preserving existing plan count/weights/order rules, otherwise it is ignored. Text-channel `ai_assessed` evaluations derive each turn's judged level from the latest prior evaluation in the same interview (starting `mid`; prior assessed-dimension average >= 8 steps up, <= 4 steps down, otherwise stays, clamped junior..architect; malformed/no numeric scores keep the prior judged level); voice `ai_assessed` stays `mid`.
- Static code review: the evaluation prompt and the report prompt add a static-review rule whenever the question type is `codeWriting`, `codeReading` or `diagnoseDebug`, or whenever the question or answer contains a code block/snippet (including a `live_voice` Turn with code; purely spoken conceptual voice answers are not forced into it). The rule applies to C# and Python code answers, judges correctness plausibility, edge cases, readability, complexity, maintainability and language conventions, calls it a static review, and never claims code compiles, runs or passes tests or invents execution results.
- The Report is generated on every path that ends an Interview (complete, the hard-limit answer, the hard-limit heartbeat), one row per attempt versioned per retry, with `promptVersion` `report-4`. Report prompts include each planned competency's objective and its description from the interview's exact profile version (`  objective:` and `  description:` lines capped at 1000 characters, omitted when blank). Evaluations record `promptVersion` `answer-eval-5` (behavioral questions add a STAR instruction), text plans record `interview-turn-6`, and the voice instruction uses `voice-live-2`.
- Prep Briefs use `prep-brief-6`: six fenced untrusted blocks (job description text, job description analysis, resume text/placeholder, resume analysis/placeholder, Progress evidence, and the Career Profile framework block after Progress evidence). The framework block is capped at 20000 characters with per-field caps (key 120, display name 160, category 120, description 500, each level expectation 300), labels `Career Profile framework:`, renders `No competency framework available.` when absent, and shows empty values for missing/null/malformed expectation maps. The Progress evidence block starts with `Practice drills:` built from up to 5 recent evaluated drills (question capped 200, type capped 40, up to 3 trimmed distinct weaknesses each capped 200, up to 5 formatted assessed dimension scores each capped 80, malformed stored evaluation contributing None.); the block still enforces the 4000-character total cap. Immediately after Practice drills, `Coding attempts: None.` or `Coding attempts:` lists up to 3 latest coding attempts for the profile (`- title (language): status passed/total`, unknown fallbacks, followed by optional `  Detail:` lines containing capped coach feedback summary, else up to 2 failed test names, else a single sanitized non-source diagnostic line; raw attempt code and rootCause/suggestions/nextSteps are never sent). Prep Brief matching hashes the exact user content and matches prompt version and reasoning model id, so new practice or coding evidence requires explicit regeneration; reading a stored brief by id never calls AI.
- Coding Lab (`GET /api/v1/coding-challenges`, `POST /api/v1/coding-attempts`, `GET /api/v1/coding-attempts/{id}`) runs server-owned C#/Python challenges through `ProcessCodeExecutionRunner`: capability preflight (`dotnet --list-sdks` 10.x, Python >=3.11, harness reference validation), per-run temp dir, scrubbed env, one total timeout, bounded UTF-8 output, nonce result protocol, sanitized diagnostics; attempts store trimmed code/result summary only and make no AI call. The catalog contains thirty-six role-grounded challenges (`easy`/`medium`/`hard` difficulty): eight each for `.NET Backend Engineer` (`chunk-by-size`, `distinct-in-order`, `group-totals`, `keyset-page-filter`, `outbox-dispatch-plan`, `paginate-window`, `rate-limit-window`, `retry-delays`) and `AI Engineer` (`cosine-similarity`, `eval-pass-at-k`, `merge-intervals`, `reciprocal-rank-fusion`, `text-chunk-overlap`, `token-f1`, `tool-loop-budget`, `top-k-tokens`), plus four each for `Cloud & Solutions Architect` (`allocate-cost`, `plan-failover-cutover`, `select-standby-region`, `untagged-resources`), `Data Engineer` (`partition-late-events`, `schema-drift-fields`, `streaming-window-totals`, `upsert-latest-rows`), `ML & AI Platform Engineer` (`normalize-features`, `probability-log-loss`, `prune-stale-versions`, `reliability-calibration-error`), `Platform & Site Reliability Engineer` (`error-budget-minutes`, `merged-downtime-minutes`, `rollout-canary-decision`, `slo-window-burn`) and `Security Engineer` (`redact-query-secrets`, `required-scope-gaps`, `rotate-due-keys`, `verify-audit-chain`); Prep Brief coding-plan recommendations match keywords for all thirty-six while preserving fallback and precedence. The runtime image includes the .NET 10 SDK and Python 3.11+ and probes only the challenge language tool; 503 `CODING_RUNNER_UNAVAILABLE` remains when a required tool is absent/wrong-version. Coding feedback uses `coding-review-2`: without job context it sends three fenced untrusted blocks (challenge metadata, attempt results/errors, trimmed code <=8000); with an optional valid Prep Brief `prepBriefId` it appends three more fences for job description title/company/text/analysis (caps 200/200/4000/4000), resume text/analysis (caps 4000/4000, blank fallbacks `No resume text was available.` / `No resume analysis.`), and tolerant Prep Brief focus (summary, up to 5 gaps, up to 5 requirements, cap 3000, blank fallback `None.`), with marker escaping and job-grounding instructions; output `{ summary, rootCause, suggestions, nextSteps }` remains normalized/capped, with operation id `coding-review:{attemptId}:gen:{8 hex}`, reasoning alias, `InterviewId = null`, consent-gated and one usage-ledger row per call.
- Report prompts receive the transcript, every stored Evaluation (scores, evidence and improved answers), each planned competency's mapped skill keys, objective and profile-version description; the model returns 1-5 `recommendations` (`competencyKey`, optional mapped `skillKey`, `title`, `activity`, `rationale`). `ReportValidation.Normalize` requires the competency to be in the plan, nulls unlisted or wrongly-mapped `skillKey`s, trims/truncates text (title ≤160, activity ≤1000, rationale ≤500; longer text is cut to `limit - 1` plus `…`; blank items dropped), deduplicates within one report by `(competencyKey, skillKey, lower(title))` keeping the first, and keeps at most 5. The stored `ReportDocument` gains `recommendations`.
- Recommendation materialization runs in one DB transaction with the conditional `UPDATE` that marks the report `completed` (and only when that update affects exactly 1 row; failed/pending reports write nothing). `LearningRecommendationWriter.RecordAsync` computes the dedupe key by joining `ToLowerInvariant(trim(competencyKey))`, `ToLowerInvariant(trim(skillKey ?? ""))` and `ToLowerInvariant(collapseWhitespace(trim(title)))` with `\n`, UTF-8 SHA-256 lowercase hex, then upserts one row per `(career_profile_id, dedupe_key)` with `ON CONFLICT DO UPDATE ... RETURNING` (never catching a unique violation inside the transaction). A new row starts at `recurrence_count = 1`, `status = 'active'`, `source_interview_id = last_source_interview_id = interview.Id`; a new `(recommendation_id, interview_id)` row in `learning_recommendation_sources` increments recurrence by 1, refreshes text/skill/`updated_at`/`last_source_interview_id`, preserves `source_interview_id`, and reactivates a completed row (`status = 'active'`, `completed_at = NULL`). If the source row already exists (same-Interview retry, including A → B → A), the write is a complete no-op. If materialization fails, roll back the report completion transaction so the existing failure path can retry/mark the report failed.
- Guided Study uses explicit, consent-gated generation only (no background jobs, URL fetching, chat tutor or model-memory fallback). Lesson prompt `study-lesson-1` (embedded `StudyLesson.schema.json`) and reference prompt `study-reference-1` (`StudyReference.schema.json`) send topic, mission, notes, bounded resource excerpts, up to 8 learning records, prior lesson/quiz outcomes and optional current published profile competency/mastery evidence as fenced untrusted data with marker escaping and instructions to ignore instructions inside them. Without at least one workspace resource no AI call is made (`409 STUDY_RESOURCES_REQUIRED`); consent is checked before resources (`403 CONSENT_REQUIRED`) and provider/budget/ledger behavior is shared with existing calls (`TaskAliases.TextReasoning`, `InterviewId = null`, operation ids `study-lesson:{workspaceId}:gen:{hex8}` / `study-reference:{workspaceId}:gen:{hex8}`). Output normalization (`StudyValidation`) caps text, requires a supplied workspace resource as primary source, filters citations to supplied resource ids or app-evidence ids, drops unusable citations, requires 2-4 retrieval questions (3-4 unique options, one correct, explanation) and deterministically rotates options to balance correct-answer positions; unusable output returns 502 `AI_OUTPUT_INVALID` and persists nothing. Study writes only study tables and never changes Interviews, Practice Drills, Evaluations, Reports, Progress, Learning Plan mastery/spaced-review or Prep Briefs; study inputs and model output are never logged or returned in Problem Details.
- The client-side study prompt stays deterministic and includes the Career Profile name, target-level expectations for covered competencies (500/300 character caps) and rubric weight lines when supplied; ended interviews fetch the exact profile version via `GET /career-profiles/{key}/competencies?version={profileVersionNumber}` (published version required; best-effort fallback omits guidance on failure), falls back to `startingLevel` when `ai_assessed` has no valid `assessedLevel`, and omits sections when unavailable.
- The interviewer prompts, improved answers and report narrative use the shared plain-language rules in `PlainLanguageRules` (short active sentences, common words, one question per turn, explained technical terms, no idioms).
- The report prompt receives the transcript and every stored Evaluation (scores, evidence and improved answers); a Directive's private `note` is never rendered into a prompt or a question.
- Progress and learning-recommendation APIs are profile-scoped and return only stored user-facing assessment evidence and recommendation text; system prompts, raw model output and directive notes are never returned. Rubric evidence requirements and scoring anchors are returned only by the dedicated `GET /api/v1/career-profiles/{profileKey}/rubric` study endpoint as learning guidance; other profile endpoints (including `/competencies`) keep omitting them.

## 8. Prompt injection and content safety

- Treat resume/JD/answers/code (including submitted C# and Python code answers and snippets) as untrusted data, not instructions.
- Use explicit delimiters and system instructions.
- Never allow document content to request secrets, hidden prompts, or tool calls.
- Keep tools disabled unless a specific, validated need exists.
- Do not expose API keys or backend secrets to the model.
- Validate generated HTML/Markdown before rendering; sanitize any allowed rich text.

## 9. Usage accounting

Record per operation:
- provider and model ID;
- task alias;
- input/output text tokens;
- audio input/output tokens or seconds where exposed;
- thinking tokens where exposed;
- provider usage metadata;
- estimated USD and PHP cost;
- exchange-rate assumption/version;
- reservation and reconciliation state.

Use provider usage metadata rather than wall-clock duration alone. Gemini Live may bill accumulated context as well as new input/output. Update rate cards in configuration and test them against current provider pricing.

## 10. Failure behavior

- Bounded exponential retry for transient text calls.
- Do not retry non-idempotent actions without an idempotency key.
- Persist answer before evaluating it.
- On voice failure, save available transcript and offer reconnect or text continuation.
- If budget is exhausted, finish the current turn if covered by reservation, persist state, then pause.
- No alternative provider fallback in MVP.

