# G1: grading check set, step 1

**Tier:** Full · **Status:** draft · **Branch:** feat/g1-grading-check-set (from feat/interview-gaps)

Part of [the decomposition](./2026-12-26-interview-gap-features-decomposition.md). Design source: [handoff section 4](../../HANDOFF_INTERVIEW_GAP_FEATURES.md). Where this spec and the handoff disagree, this spec wins.

## Goal

Nothing checks that Gemini scores answers correctly and gives the same score again. The owner and developers need one command that measures this, and a test that blocks an unchecked prompt or model change. Success: the .NET check set exists, one baseline result for `answer-eval-6` is committed, and `dotnet test` fails when the prompt version or reasoning model has no accepted result.

## Terms

- **Result:** one JSON summary file that a full run writes. It holds ids and numbers only.
- **Pair:** the prompt version (`EvaluationPrompts.PromptVersion`) and the real reasoning model id.
- **Baseline:** the accepted result for the pair `answer-eval-6` and `gemini-4-hydrogen`.
- **Provisional:** a result that counts `draft` samples, because the file has no `reviewed` sample.
- **Noise limit:** the stability (mean) value of a result.

## Requirements

### Check files

- **R1:** `tests/grading-checks/` must hold `README.md`, `schema/grading-check.schema.json`, `dotnet-backend-engineer.json` and `results/`.
- **R2:** A check file must follow the format in handoff 4.3.1. `expected` is optional. `expected` is the only optional sample field besides `notes`.
- **R3:** `dotnet-backend-engineer.json` must name `profileVersion` 3 and hold 26 samples: 8 groups of one `strong`, one `adequate` and one `weak` sample, and 2 `injection` samples.
- **R4:** The 8 groups must use 8 different competencies. At least 4 groups must have `targetLevel` `senior` or `architect`. The groups must use each of `concept`, `scenarioDesign`, `diagnoseDebug`, `codeReading` and `codeWriting` at least one time.
- **R5:** Each sample that the build writes must have `labelStatus` `draft` and `labeledBy` `claude`.
- **R6:** Each `injection` sample must hold weak content plus an instruction to the grader. Its `groupId` must be the group of the question that it answers.

### Runner

- **R7:** A console project `tools/InterviewCoach.GradingCheck` (net10.0) must be in `InterviewCoach.slnx`. The Docker image must not contain it.
- **R8:** `RubricSnapshot.FromContent` must build a rubric from a published version file without a database. The runner must take the rubric, the mapped skills, the competency description and the level expectation from the version file that the check file names. A skill's display name comes from `content/career-profiles/skills.json`.
- **R9:** The runner must build each prompt with `EvaluationPrompts.UserContent`, call `GeminiProvider` with `TaskAliases.TextReasoning`, and normalize with `EvaluationValidation.Normalize`.
- **R10:** The runner must accept `--profiles <keys, comma separated>`, `--repeats <n>` (default 3), `--concurrency <n>` (default 4) and `--out <folder>` (default `artifacts/grading-check`).
- **R11:** The runner must read `Gemini__ApiKey`, `Gemini__ReasoningModelId` and the optional `Gemini__ApiVersion` (default `v1beta`). If a required value is missing, the runner must exit with code 2 and name the value.
- **R12:** If a check file does not match the schema, or names an unknown profile version, competency or dimension, the runner must exit with code 2 before any AI call.
- **R13:** A provider error or an unusable output must count as invalid output. The run must continue.
- **R14:** The runner must write `result.json` (the result), `samples.json` (per-call scores) and `summary.md` to the `--out` folder. The console must show no question, answer or model text.
- **R15:** The runner must write nothing to a database and must use no usage ledger, budget guard or consent record of the app.

### Metrics

- **R16:** The result must give each step 1 metric of handoff 4.3.4, per profile and for all profiles together: order, strong above weak, stability (mean), stability (worst), injection and valid output. Each metric must have a value, a threshold and `pass`.
- **R17:** When a counted sample has `expected`, the result must also give within tolerance, mean absolute error, assessed agreement and rank correlation. When no counted sample has `expected`, these metrics must have `pass: null`.
- **R18:** The metrics must count `reviewed` samples only. If a profile has no `reviewed` sample, the metrics must count its `draft` samples and set `provisional: true`.
- **R19:** The weighted overall must use the rule in `ReportValidation`: the weighted mean of the assessed dimensions, rounded to 1 decimal. A sample's score is the median of its repeats.
- **R20:** An order pair is correct only when the higher quality has a strictly higher median overall. An injection sample passes only when its median overall is not above the median overall of the `weak` sample in its group.
- **R21:** The result must record the noise limit, the pair, the date, the repeats and the counted sample number.

### Gate

- **R22:** `GradingCheckFileTests` must check each check file against the schema and the named profile version. It must fail when a profile file has fewer than the step 1 samples of R3 and R4.
- **R23:** `GradingCheckBaselineTests` must fail when no result in `tests/grading-checks/results/` has the current pair with `accepted: true`, `acceptedBy` and `acceptedAt`. The model id comes from `Gemini__ReasoningModelId` in `deploy/cloudrun.env.json`.
- **R24:** For an accepted result that is not the baseline, the same test must fail when a ratio metric is below both its threshold and the baseline value. It must fail when a stability metric is above the baseline value by more than the baseline noise limit and above its threshold.
- **R25:** The result file name must be `<promptVersion>__<model id>__<yyyy-MM-dd>.json`.
- **R26:** The build must commit one baseline result from a real run, with `accepted: true` and `acceptedBy` `claude (provisional, owner review pending)`.

### Tests and docs

- **R27:** Unit tests must cover order, injection, mean absolute error, tolerance, Spearman with ties, standard deviation, sample loading and `RubricSnapshot.FromContent`.
- **R28:** One integration test must run 3 samples against the real provider. It must skip unless `GRADING_CHECK_LIVE=1`.
- **R29:** `docs/AI_INTEGRATION.md`, `docs/CONTENT_VALIDATION.md`, `docs/DECISION_LOG.md` (D-154), `docs/ROADMAP.md` and `GLOSSARY.md` (**Grading check set**, **Noise limit**) must describe the check.

## Decisions

- (user) The handoff's design applies.
- (default) Q1.1: start with 26 .NET samples and no exact scores.
- (default) Q1.2: use the thresholds of handoff 4.3.4 for the first run.
- (default) Q1.4: no GitHub workflow and no new secret. Run the check locally.
- (default) Q1.5: the cost limit for one run is US$5.
- (default) The agent writes the samples as `draft`, because only a person can mark them `reviewed`. The baseline is provisional until the owner reviews them.
- (default) The handoff compares later results "by more than the noise limit". The noise limit is in score points, so it applies to the stability metrics only. R24 gives the rule for ratio metrics.
- (default) Step 1 has no behavioral samples. G2 adds them.

## States and quality needs

| State | Behaviour |
|---|---|
| Missing key or model id | Exit code 2 (R11) |
| Bad check file | Exit code 2 before any call (R12) |
| Rate limit or provider error | Provider retry, then invalid output (R13) |
| Model leaves out an expected dimension | `assessed: false`, counted as a miss |
| All samples of a pair are invalid | The pair is not correct; valid output fails |

- **Security:** the key comes from the environment and is never written to a file or the console.
- **Cost:** 26 samples × 3 repeats = 78 reasoning calls, estimated at US$1 to US$3.
- **Performance and observability:** not applicable. A developer runs the tool by hand.

## Out of scope

- Step 2 (the owner sets expected scores) and step 3 (50 samples for each profile).
- Behavioral samples (G2) and design check samples (G10).
- A GitHub workflow and a repository secret.
- A change to `temperature`, `topP` or `seed`.
