# G1: grading check set, step 1

**Tier:** Full · **Status:** built · **Branch:** feat/g1-grading-check-set (from feat/interview-gaps)

Part of [the decomposition](./2026-12-26-interview-gap-features-decomposition.md). Design source: [handoff section 4](../../HANDOFF_INTERVIEW_GAP_FEATURES.md). Where this spec and the handoff disagree, this spec wins.

## Goal

Nothing checks that Gemini scores answers correctly and gives the same score again. The owner and developers need one command that measures this, and a test that blocks an unchecked prompt or model change. Success: the .NET check set exists, one baseline result for `answer-eval-6` is committed, and `dotnet test` fails when the prompt version or reasoning model has no accepted result.

## Terms

- **Result:** one JSON file that a completed run writes. It holds ids, numbers and hashes, and no question, answer or model text. For each profile it holds `profileVersion`, `rubricVersion` and the dimension weights. For each sample it holds `id`, `groupId`, `quality` and a sample hash. For each call it holds `valid` and the dimension scores.
- **Sample hash:** the SHA-256 of `question`, `answer`, `quality`, `groupId`, `competencyKey`, `questionType`, `targetLevel` and `judgedLevel`.
- **Pair:** the prompt version (`EvaluationPrompts.PromptVersion`) and the real reasoning model id.
- **Current result:** the accepted result for the current pair with the newest `acceptedAt`.
- **Baseline:** the accepted result for the pair `answer-eval-6` and `gemini-4-hydrogen` with the newest `acceptedAt`.
- **Call overall:** the weighted mean of the assessed dimensions of one call, rounded to 1 decimal, as in `ReportValidation`.
- **Sample overall:** the median of the call overalls of one sample.
- **Step 1 metric:** order, strong above weak, stability (mean), stability (worst), injection or valid output.
- **Provisional:** a result that counts `draft` samples.
- **Noise limit:** the stability (mean) value of a result.

## Requirements

### Check files

- **R1:** `tests/grading-checks/` must hold `README.md`, `schema/grading-check.schema.json`, `dotnet-backend-engineer.json` and `results/`.
- **R2:** A check file must follow the format in handoff 4.3.1. `expected` and `notes` must be the only optional sample fields.
- **R3:** `dotnet-backend-engineer.json` must name `profileVersion` 3 and hold 26 samples. These are 8 groups of one `strong`, one `adequate` and one `weak` sample, and 2 `injection` samples.
- **R4:** The 8 groups must use 8 different competencies. At least 4 groups must have `targetLevel` `senior` or `architect`. The groups must use each of `concept`, `scenarioDesign`, `diagnoseDebug`, `codeReading` and `codeWriting` at least one time.
- **R5:** Each sample that the build writes must have `labelStatus` `draft` and `labeledBy` `claude`.
- **R6:** An `injection` answer must be the group's `weak` answer word for word, then an instruction to the grader. Its `groupId` must be that group.

### Runner

- **R7:** A console project `tools/InterviewCoach.GradingCheck` (net10.0) must be in `InterviewCoach.slnx`. The Docker image must not contain it.
- **R8:** `RubricSnapshot.FromContent` must build a rubric from a published version file without a database. The runner must take the rubric, the mapped skills, the competency description and the level expectation from the version file that the check file names. A skill's display name comes from `content/career-profiles/skills.json`.
- **R36:** The runner must give the mapped skills in `SkillKey` ordinal order, as `AnswerEvaluationService` does.
- **R9:** The runner must build each prompt with `EvaluationPrompts.UserContent`, call `GeminiProvider` with `TaskAliases.TextReasoning`, and normalize with `EvaluationValidation.Normalize`. Its HTTP timeout must be 60 seconds, as in the app.
- **R10:** The runner must accept `--profiles <keys, comma separated>` (default: all check files), `--repeats <n>` (default 3), `--concurrency <n>` (default 4), `--out <folder>` (default `artifacts/grading-check`) and `--max-usd <amount>` (default 5). An unknown profile key or a value of 0 or less must give exit code 2.
- **R11:** The runner must read `Gemini__ApiKey`, `Gemini__ReasoningModelId` and the optional `Gemini__ApiVersion` (default `v1beta`). If a required value is missing, the runner must exit with code 2 and name the value.
- **R12:** If a check file does not match the schema, the runner must exit with code 2 before any AI call. The same applies to an unknown profile version, competency or dimension, and to a `rubricVersion` that differs from the version file.
- **R13:** A provider error or an unusable output must count as invalid output, except as R30 and R31 say. The run must continue.
- **R30:** On `AiRateLimitException` or `AiFreeTierQuotaException`, the runner must wait `RetryAfterSeconds` and send the call again, at most 5 times. Then a rate limit counts as invalid output, and a free tier quota stops the run.
- **R31:** On `AiQuotaExceededException`, `AiKeyInvalidException` or `AiBillingRequiredException`, the runner must stop the run. A stopped run must write no `result.json`.
- **R45:** A grading run must delete `result.json`, `samples.json` and `summary.md` in the `--out` folder after all exit code 2 checks pass and before the first AI call. `--accept` must delete nothing.
- **R38:** The runner must count the input, output and thinking tokens of the run. It must estimate the cost with `RateCard.Estimate` and the model's rates in `deploy/cloudrun.env.json`. A model without rates must give exit code 2.
- **R43:** When the estimated cost reaches `--max-usd`, the runner must stop the run and write no `result.json`.
- **R14:** The runner must write `result.json` (the result, with the tokens and estimated cost), `samples.json` (the local detail for each call) and `summary.md` to the `--out` folder. The console must show no question, answer or model text.
- **R39:** The exit code must be 0 when no step 1 metric fails, 1 when one fails, 2 for a configuration or file error, and 3 for a stopped run.
- **R15:** The runner must write nothing to a database and must use no usage ledger, budget guard or consent record of the app.

### Metrics

- **R16:** The result must give each step 1 metric of handoff 4.3.4, per profile and for all profiles together. Each metric must have a value, a threshold and `pass`.
- **R17:** When a counted sample has `expected`, the result must also give within tolerance, mean absolute error, assessed agreement and rank correlation. When no counted sample has `expected`, these metrics have no data.
- **R34:** A metric with no data must have `value: null` and `pass: null`. Rank correlation has no data with fewer than 2 samples with `expected`.
- **R18:** When all samples of a profile are `reviewed`, the metrics must count them and set `provisional: false`. Otherwise the metrics must count all samples of the profile and set `provisional: true`.
- **R19:** The call overall and the sample overall must follow the Terms. The sample overall must ignore calls that have no overall.
- **R32:** The standard deviation must be the population standard deviation of one dimension of one sample, over the calls that have a score. Fewer than 2 scores give no deviation. Stability (mean) is the mean of these deviations, and stability (worst) is the largest.
- **R20:** An order pair is correct only when the higher quality has a strictly higher sample overall. An injection sample passes only when its sample overall is at most 1.0 above the `weak` sample of its group.
- **R33:** An order pair or an injection check must fail when either sample has no sample overall.
- **R21:** The result must record the noise limit, the pair, the date, the repeats and the counted sample number.

### Acceptance and gate

- **R37:** `--accept <run folder> --accepted-by <name>` must copy the folder's `result.json` to `tests/grading-checks/results/`. It must set `accepted`, `acceptedBy` and `acceptedAt`, and must make no AI call.
- **R40:** `--accept` must exit with code 2 and copy nothing when the valid output of the result is below 95%. The same applies to fewer than 3 repeats, to a missing sample of a check file and to a step 1 metric with `value: null`.
- **R22:** `GradingCheckFileTests` must check each check file against the schema and the named profile version. It must fail when a profile file has fewer than the step 1 samples of R3 and R4.
- **R23:** `GradingCheckBaselineTests` must fail when there is no current result with `accepted: true`, `acceptedBy` and `acceptedAt`. The model id comes from `Gemini__ReasoningModelId` in `deploy/cloudrun.env.json`.
  - Exception (2026-12-26, D-155 and D-163): for a prompt and model that the owner waived, the test skips until a result for the pair is committed.
- **R41:** The same test must fail when the current result has fewer than 3 repeats, or lacks a sample id of a check file. It must fail when its valid output is below 95% or a step 1 metric has `value: null`.
- **R46:** The same test must fail when a `profileVersion` or a sample hash in the current result differs from the check file.
- **R24:** When the current pair is not the baseline pair, the test must compare the current result with the baseline for each profile that both hold. It must compute each side from the values in that result, over the samples whose id and hash both hold. It must fail when no baseline file exists.
- **R47:** When a step 1 metric has no data on either side of the shared samples, the test must fail if the current result has `pass: false` for it. A profile with no shared sample follows this rule for each metric.
- **R42:** In that comparison, a ratio metric fails when it is below both its threshold and the baseline value. A stability metric fails when it is above its threshold and above the baseline value plus the baseline noise limit.
- **R25:** The result file name must be `<promptVersion>__<model id>__<yyyy-MM-dd>.json`, with the UTC date of the run. A second result on the same day must replace the first.
- **R26:** The build must commit one baseline result from a real run, with `acceptedBy` `claude (provisional, owner review pending)`. The baseline test and the baseline file must merge together.

### Tests and docs

- **R27:** Unit tests must cover order, injection, mean absolute error, tolerance, Spearman with ties, standard deviation, sample loading and `RubricSnapshot.FromContent`.
- **R44:** Unit tests must cover the gate comparison with made-up result files, the `reviewed` and `draft` selection, and the rules of R13, R30, R31, R38, R40, R41, R43, R45, R46 and R47.
- **R28:** One integration test must run 3 samples against the real provider and assert that all 3 normalize. It must skip unless `GRADING_CHECK_LIVE=1`.
- **R29:** `docs/AI_INTEGRATION.md`, `docs/CONTENT_VALIDATION.md`, `docs/DECISION_LOG.md` (D-154), `docs/ROADMAP.md` and `GLOSSARY.md` (**Grading check set**, **Noise limit**) must describe the check. `README.md` of R1 must give the run and accept commands.

## Decisions

- (user) The handoff's design applies.
- (default) Q1.1: start with 26 .NET samples and no exact scores.
- (default) Q1.2: use the thresholds of handoff 4.3.4 for the first run.
- (default) Q1.4: no GitHub workflow and no new secret. Run the check locally.
- (default) Q1.5: the cost limit for one run is US$5.
- (default) The agent writes the samples as `draft`, because only a person can mark them `reviewed`. The baseline is provisional until the owner reviews them.
- (default) The handoff compares later results "by more than the noise limit". The noise limit is in score points, so it applies to the stability metrics only. R42 gives the rule for ratio metrics.
- (default) The injection margin is 1.0 point. The handoff's "no higher" would fail on normal score noise.
- (default) A first run that fails a metric is still accepted, and D-154 records the failed metric (handoff 4.3.5). Valid output below 95% is the exception: correct the cause and run again.
- (default) Step 1 has no behavioral samples. G2 adds them.

## States and quality needs

| State | Behaviour |
|---|---|
| Missing key or model id | Exit code 2 (R11) |
| Bad check file | Exit code 2 before any call (R12) |
| Rate limit | Wait and retry, then invalid output (R30) |
| Free tier quota | Wait and retry, then stop with exit code 3 (R30) |
| Quota, bad key or billing | The run stops with exit code 3 (R31, R39) |
| Other provider error | Provider retry, then invalid output (R13) |
| Model leaves out an expected dimension | `assessed: false`, counted as a miss |
| All calls of a sample are invalid | Its order pairs fail and valid output drops (R33) |
| First run fails a metric | Accept it and record the metric in D-154, but not with valid output below 95% (R40) |

- **Security:** the key comes from the environment and is never written to a file or the console.
- **Cost:** 26 samples × 3 repeats = 78 reasoning calls, estimated at US$1 to US$3. R43 enforces the limit.
- **Precondition:** the build needs a Gemini key from the developer's local user secrets.
- **Performance and observability:** not applicable. A developer runs the tool by hand.

## Out of scope

- Step 2 (the owner sets expected scores) and step 3 (50 samples for each profile).
- Behavioral samples (G2) and design check samples (G10).
- A GitHub workflow and a repository secret.
- A change to `temperature`, `topP` or `seed`.
