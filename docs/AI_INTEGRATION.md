# Gemini Integration Specification

**Provider:** Google Gemini Developer API | **MVP provider count:** one

## 1. Model routing

Use configuration aliases; do not hardcode model IDs throughout the codebase.

| Alias | Workload | Routing intent |
|---|---|---|
| `gemini.text.economy` | Resume/JD semantics, extraction normalization, routine summaries | Lowest-cost model that passes structured-output quality tests |
| `gemini.text.reasoning` | Interview plan, adaptive questions, answer evaluation, C# code review, final report | Stronger model for technical reasoning and evidence quality |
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

Backend resolves the selected published career-profile version and stores the Interview snapshot as immutable version foreign keys (career profile version and the selected Job Description/Resume versions) plus the derived plan JSON. The plan is a derived snapshot — selected competency weights, objectives and seeds, question mix, difficulty, time allocation and follow-up rules — not a copy of the rubric or blueprint; the referenced versions never change. The plan JSON carries competency coverage, question mix, difficulty bounds, time allocation, follow-up rules, and the turn template's `promptVersion` and `modelId`. JD/resume signals can tune emphasis within the selected profile. Gemini dynamically generates questions and follow-ups only within that snapshot. Each answer transcript is persisted, then the next question and the evaluation of the answered Turn run as two provider calls in parallel — the evaluation in its own child DI scope with its own `AppDbContext`, so neither blocks the answer response. The backend upserts the Evaluation, which holds the scores plus a non-scoring Directive. The Directive is stored on the Evaluation, and a new question sees only directives one completed turn behind, so a Directive steers a later turn or topic change rather than the immediate next question (D-042, D-043).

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
- Confidence-aware scoring: low confidence is retained as uncertain evidence and excluded from automatic skill-level changes.
- A Turn has exactly one Evaluation: a re-evaluation upserts the row by `turn_id` instead of adding an immutable version.
- The Report is generated on every path that ends an Interview (complete, the hard-limit answer, the hard-limit heartbeat), one row per attempt versioned per retry, with `promptVersion` `report-2`. Evaluations record `promptVersion` `answer-eval-2`, and plans record `promptVersion` `interview-turn-3`; the voice instruction uses `voice-live-2`.
- The interviewer prompts, improved answers and report narrative use the shared plain-language rules in `PlainLanguageRules` (short active sentences, common words, one question per turn, explained technical terms, no idioms).
- The report prompt receives the transcript and every stored Evaluation (scores, evidence and improved answers); a Directive's private `note` is never rendered into a prompt or a question.

## 8. Prompt injection and content safety

- Treat resume/JD/answers/code as untrusted data, not instructions.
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
