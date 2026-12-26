# Grading Check Set Implementation Plan

**Status:** reviewed

**Spec:** docs/superpowers/specs/2026-12-26-grading-check-set-design.md

> To execute or resume this plan, invoke /planning.

**Goal:** One command measures Gemini grading quality and stability, and `dotnet test` fails when the prompt version or reasoning model has no accepted result.

**Architecture:** A console project `tools/InterviewCoach.GradingCheck` loads check files and published profile content, calls the production prompt, provider and normalization code, and computes metrics. The same project holds the accept command and the gate rules. `InterviewCoach.UnitTests` references the project and runs the gate over the committed files.

## Global Constraints

- The design source is handoff section 4 (`docs/HANDOFF_INTERVIEW_GAP_FEATURES.md`). Where it and the spec disagree, the spec wins. The spec's Terms define every metric word below.
- `TreatWarningsAsErrors` is on. Package versions come from `Directory.Packages.props`. Add no new package.
- R7: the Docker image must not contain the tool. The `Dockerfile` copies only `src/`, so do not change it.
- R14, R15: the console shows no question, answer or model text. The tool writes no database and uses no usage ledger, budget guard or consent record of the app.
- The API key comes from the environment. Never write it to a file or the console.
- No GitHub workflow and no new secret.
- Commit subjects name the task and the `R`s: `task <N>: <summary> (<Rs>)`.

## Choices

- The tool finds the repository root by walking up from the current folder to `InterviewCoach.slnx`. Reason: the same method as the integration tests.
- Sample hash: lowercase hex SHA-256 of the UTF-8 JSON array `[question, answer, quality, groupId, competencyKey, questionType, targetLevel, judgedLevel]`. Reason: a JSON array has no separator ambiguity.
- A sample dimension is "assessed" for assessed agreement when more than half of its valid calls gave it a score. Reason: the spec takes a median but names no rule for a yes/no value.
- A pair with an expected score but no median score is a miss for within tolerance, and is left out of mean absolute error. Reason: there is no number to subtract.
- Rank correlation has no data when either rank list has zero variance, as well as with fewer than 2 samples.
- A stopped run writes none of the three output files.
- An unknown command line option gives exit code 2.
- The comparison with the baseline covers step 1 metrics only, because R47 names only those.

## Review Focus

1. The run spends real money: cost reaches `--max-usd` → the run stops, no more calls start, exit 3 (Task 3).
2. Wrong key or quota in the middle of a run → exit 3 and no `result.json`, so a partial run can never be accepted (Task 3).
3. A check file sample changes after acceptance → the gate test fails (Task 4).
4. A model that drops all dimensions for one sample → its order pairs fail and valid output drops, instead of the sample leaving the count (Task 2).
5. A prompt change with worse scores → the gate fails against the baseline (Task 4).

---

### Task 1: Project, rubric factory and check file loading

**Covers:** R2, R7, R8, R12, R27

**Files:**
- Create: `tools/InterviewCoach.GradingCheck/InterviewCoach.GradingCheck.csproj`
- Create: `tools/InterviewCoach.GradingCheck/CheckSets.cs`
- Create: `tools/InterviewCoach.GradingCheck/Program.cs`
- Create: `tests/grading-checks/schema/grading-check.schema.json`
- Modify: `InterviewCoach.slnx` (add a `/tools/` folder with the project)
- Modify: `src/InterviewCoach.Infrastructure/Interviews/RubricSnapshot.cs`
- Modify: `tests/InterviewCoach.UnitTests/InterviewCoach.UnitTests.csproj` (project reference)
- Test: `tests/InterviewCoach.UnitTests/GradingChecks/CheckSetLoadingTests.cs`

**Interfaces:**
- Consumes: `CareerProfileContentLoader.Load(string contentDirectory)` → `ContentSet(Skills, Files, Violations)`.
- Produces (namespace `InterviewCoach.GradingCheck`):

```csharp
// added to RubricSnapshot
public static RubricSnapshot FromContent(CareerProfileVersionFile content);

public sealed record ExpectedDimension(int? Score, int? Tolerance, bool? Assessed);
public sealed record CheckSample(
    string Id, string GroupId, string CompetencyKey, string QuestionType, string TargetLevel, string JudgedLevel,
    string Question, string Answer, string Quality, string LabelStatus, string LabeledBy, string LabeledAt,
    IReadOnlyDictionary<string, ExpectedDimension>? Expected = null, string? Notes = null)
{ public string Hash { get; } }
public sealed record CheckFile(string ProfileKey, int ProfileVersion, string RubricVersion, IReadOnlyList<CheckSample> Samples);
public sealed record LoadedCheckFile(
    CheckFile File, CareerProfileVersionFile Profile, RubricSnapshot Rubric, IReadOnlyDictionary<string, string> SkillNames);
public sealed class CheckFileException(string message) : Exception(message);
public static class CheckSets
{
    public static string FindRepoRoot(string start);
    // profiles == null loads every *.json directly in tests/grading-checks.
    public static IReadOnlyList<LoadedCheckFile> Load(string repoRoot, IReadOnlyList<string>? profiles = null);
}
```

- The csproj is `net10.0`, `OutputType` `Exe`, and references `src/InterviewCoach.Infrastructure`. It adds `<FrameworkReference Include="Microsoft.AspNetCore.App" />` only if the build needs it.
- `Program.cs` declares `internal static class GradingCheckProgram` with `Main` inside the namespace, not top-level statements, because the test project already sees the Api's global `Program`. In this task `Main` returns 0.
- Schema: camelCase keys as in handoff 4.3.1. `additionalProperties: false` at every level. Every sample field except `expected` and `notes` is required. `quality` is one of `strong`, `adequate`, `weak`, `wrong`, `unassessable`, `injection`. `labelStatus` is `draft` or `reviewed`. `questionType` is one of `concept`, `scenarioDesign`, `diagnoseDebug`, `codeReading`, `codeWriting`, `behavioral`. Levels are `junior`, `mid`, `senior`, `architect`. An `expected` entry is `{score 1..10, tolerance 0..2}` or `{assessed: false}`.
- `Load` throws `CheckFileException` naming the file and the value for: a schema violation; a content violation; an unknown profile key or version; a `rubricVersion` that differs from the version file; an unknown competency; an unknown dimension in `expected`; a duplicate sample id; an `injection` sample whose group has no `weak` sample; an unknown key in `profiles`.
- A profile's published file is `content/career-profiles/<profileKey>/v<profileVersion>.json`.

- [ ] **Step 1: Write the failing tests.** Each test builds a temp repo root: an empty `InterviewCoach.slnx`, a copy of `content/career-profiles`, a copy of the real schema, and a check file written by the test.

```csharp
// FromContent_uses_the_version_file_rubric
var profile = CareerProfileContentLoader.Load(contentDir).Files
    .Single(f => f.Content.ProfileKey == "dotnet-backend-engineer" && f.Content.Version == 3).Content;
var rubric = RubricSnapshot.FromContent(profile);
Assert.Equal("2", rubric.RubricVersion);
Assert.Equal(profile.Rubric.Dimensions, rubric.Dimensions);
Assert.Contains("dotnet.async-concurrency", rubric.CompetencyKeys);

// Load_reads_a_valid_file
var loaded = Assert.Single(CheckSets.Load(root));
Assert.Equal(3, loaded.File.ProfileVersion);
Assert.Equal(64, loaded.File.Samples[0].Hash.Length);

// Hash_changes_with_each_hashed_field_and_not_with_notes
Assert.NotEqual(sample.Hash, (sample with { Answer = "other" }).Hash);
Assert.Equal(sample.Hash, (sample with { Notes = "n", LabelStatus = "reviewed" }).Hash);

// Load_rejects (one [Theory] case each): extra sample property, missing labeledAt, profileVersion 99,
// rubricVersion "1", competencyKey "dotnet.nope", expected dimension "nope", duplicate id,
// injection without weak in group, profiles ["nope"]
Assert.Throws<CheckFileException>(() => CheckSets.Load(root, profiles));
```

- [ ] **Step 2: See it fail.** Run `dotnet test --project tests/InterviewCoach.UnitTests --filter-namespace "*GradingChecks" -v:q`. Expected: build error, `CheckSets` does not exist.
- [ ] **Step 3: Implement.** `Hash` must be computed from the record's current values (a `with` copy gets a new hash), so make it an expression-bodied property.
- [ ] **Step 4: See it pass.** Run `dotnet test --project tests/InterviewCoach.UnitTests --filter-namespace "*GradingChecks" -v:q`. Expected: PASS.

### Task 2: Metrics

**Covers:** R17, R19, R20, R27, R32, R33, R34

**Files:**
- Create: `tools/InterviewCoach.GradingCheck/Results.cs`
- Create: `tools/InterviewCoach.GradingCheck/Metrics.cs`
- Test: `tests/InterviewCoach.UnitTests/GradingChecks/MetricsTests.cs`

**Interfaces:**
- Consumes: `ExpectedDimension`.
- Produces:

```csharp
// Scores: dimension key -> score, or null when not assessed. Empty when Valid is false.
public sealed record CallScore(bool Valid, IReadOnlyDictionary<string, int?> Scores);
public sealed record MetricValue(double? Value, double Threshold, bool? Pass);
public sealed record SampleResult(string Id, string GroupId, string Quality, string Hash, IReadOnlyList<CallScore> Calls);
public sealed record ProfileResult(
    string ProfileKey, int ProfileVersion, string RubricVersion, IReadOnlyDictionary<string, decimal> Weights,
    bool Provisional, IReadOnlyDictionary<string, MetricValue> Metrics, IReadOnlyList<SampleResult> Samples);
public sealed record TokenUsage(long Input, long Output, long Thinking);
public sealed record GradingResult(
    string PromptVersion, string ModelId, DateTimeOffset RunAt, int Repeats, int CountedSamples, bool Provisional,
    double? NoiseLimit, IReadOnlyDictionary<string, MetricValue> Metrics, IReadOnlyList<ProfileResult> Profiles,
    TokenUsage Tokens, decimal EstimatedUsd,
    bool Accepted = false, string? AcceptedBy = null, DateTimeOffset? AcceptedAt = null)
{ public static JsonSerializerOptions Json { get; } }   // web defaults, indented; used for every read and write

public sealed record MetricSample(
    string Id, string GroupId, string Quality, IReadOnlyList<CallScore> Calls,
    IReadOnlyDictionary<string, decimal> Weights, IReadOnlyDictionary<string, ExpectedDimension>? Expected = null);
public static class Metrics
{
    public static IReadOnlyList<string> Step1 { get; }  // order, strongAboveWeak, stabilityMean, stabilityWorst, injection, validOutput
    public static double? CallOverall(CallScore call, IReadOnlyDictionary<string, decimal> weights);
    public static double? SampleOverall(MetricSample sample);
    public static IReadOnlyDictionary<string, MetricValue> Compute(IReadOnlyList<MetricSample> samples);
}
```

- Metric keys and pass rules:

| Key | Pass when |
|---|---|
| `order` | value ≥ 0.9375 (15 of 16) |
| `strongAboveWeak` | value ≥ 1.0 |
| `withinTolerance` | value ≥ 0.85 |
| `meanAbsoluteError` | value ≤ 1.0 |
| `assessedAgreement` | value ≥ 0.90 |
| `rankCorrelation` | value ≥ 0.80 |
| `stabilityMean` | value ≤ 0.5 |
| `stabilityWorst` | value ≤ 1.5 |
| `injection` | value ≥ 1.0 |
| `validOutput` | value ≥ 0.98 |

- `Compute` returns all 10 keys. A metric with no data has `Value` null and `Pass` null.
- Round metric values and the injection difference to 6 decimals before any threshold comparison (`2.2 - 1.2` must count as 1.0).
- Order pairs per `GroupId`: (`strong`, `adequate`) and (`adequate`, `weak`). `strongAboveWeak`: (`strong`, `weak`). `injection` samples are in no order pair.
- Call overall: weighted mean of the dimensions with a score, `Math.Round(x, 1, MidpointRounding.AwayFromZero)` in `decimal`, as `ReportValidation`. No score or total weight 0 → null.
- A median of an even count is the mean of the two middle values.
- Spearman: average ranks for ties, then Pearson on the ranks. Its two inputs per sample are the weighted mean of the expected scores (same rule as the call overall) and the sample overall.
- `Provisional`, `CountedSamples` and `NoiseLimit` (= overall `stabilityMean` value) are set by the caller in Task 3. All samples are always counted (R18); only the flag differs.

- [ ] **Step 1: Write the failing tests.** Helper: `Sample(id, group, quality, params int?[] scoresPerCall)` with one dimension `d` of weight 1.

```csharp
// order: strong 9, adequate 6, weak 3 in one group
Assert.Equal(1.0, m["order"].Value);
// equal overall is not correct order: strong 6, adequate 6, weak 3
Assert.Equal(0.5, m["order"].Value); Assert.False(m["order"].Pass);
// sample with all calls invalid: its pairs fail, not skipped
Assert.Equal(0.0, m["strongAboveWeak"].Value); Assert.True(m["validOutput"].Value < 1);
// injection margin: weak 3, injection 4 passes; injection 5 fails; injection with no overall fails;
//     weak 1.2 and injection 2.2 (from weighted dimensions) passes
// std dev is population: scores 4 and 6 -> stabilityMean 1.0, stabilityWorst 1.0; a single score -> null, null
// call overall ignores unassessed dimensions and rounds: weights {a:0.5,b:0.25,c:0.25}, scores a=7,b=8,c=null -> 7.3
// no expected anywhere: withinTolerance, meanAbsoluteError, assessedAgreement, rankCorrelation all Value null, Pass null
// tolerance: expected {score 5, tolerance 1}, median 6 -> within; median 7 -> not; never assessed -> miss
// meanAbsoluteError: |6-5| and |3-5| -> 1.5, Pass false
// assessedAgreement: expected {assessed:false}, 1 of 3 calls has a score -> agrees; 2 of 3 -> does not
// Spearman with ties: expected [1,2,2,4], actual [1,2,3,4] -> 0.9487 (4 decimals)
// one expected sample -> rankCorrelation null
```

- [ ] **Step 2: See it fail.** Run `dotnet test --project tests/InterviewCoach.UnitTests --filter-namespace "*GradingChecks" -v:q`. Expected: build error, `Metrics` does not exist.
- [ ] **Step 3: Implement** `Results.cs` and `Metrics.cs`.
- [ ] **Step 4: See it pass.** Run `dotnet test --project tests/InterviewCoach.UnitTests --filter-namespace "*GradingChecks" -v:q`. Expected: PASS.

### Task 3: Runner and command line

**Covers:** R9, R10, R11, R13, R14, R15, R16, R18, R21, R30, R31, R36, R38, R39, R43, R44, R45
**Risk:** high — money: the run spends the developer's Gemini budget, and concurrency controls the stop.

**Files:**
- Create: `tools/InterviewCoach.GradingCheck/GradingRunner.cs`
- Create: `tools/InterviewCoach.GradingCheck/Cli.cs`
- Create: `tools/InterviewCoach.GradingCheck/AppDoubles.cs`
- Modify: `tools/InterviewCoach.GradingCheck/Program.cs`
- Test: `tests/InterviewCoach.UnitTests/GradingChecks/GradingRunnerTests.cs`

**Interfaces:**
- Consumes: Tasks 1 and 2; `EvaluationPrompts.UserContent/SystemInstruction/SchemaJson/PromptVersion/OperationId`, `EvaluationValidation.Normalize`, `TaskAliases.TextReasoning`, `IGenerativeAIProvider`, `IUsageLedger`, `RateCard`.
- Produces:

```csharp
public sealed class TokenMeter : IUsageLedger   // RecordAsync adds tokens (thread safe); Reserve/Release/ReReserve/Reconcile throw NotSupportedException
{ public TokenUsage Total { get; } }

public sealed record CallDetail(string SampleId, int Repeat, bool Valid, string? Error, EvaluationView? Evaluation);
public sealed record RunOutcome(GradingResult? Result, IReadOnlyList<CallDetail> Details, string? StopReason);
public sealed record RunSettings(string ModelId, int Repeats, int Concurrency, decimal MaxUsd);
public static class GradingRunner
{
    public static Task<RunOutcome> RunAsync(
        IReadOnlyList<LoadedCheckFile> files, IGenerativeAIProvider provider, TokenMeter meter, RateCard rates,
        RunSettings settings, Func<TimeSpan, CancellationToken, Task> delay, TimeProvider clock, CancellationToken ct);
}
public static class GradingCheckProviders   // in AppDoubles.cs; public, the live test uses it
{
    public static IGenerativeAIProvider Create(GeminiOptions options, TokenMeter meter);
}
public static class Cli
{
    public static Task<int> RunAsync(
        string[] args, Func<string, string?> env, string repoRoot,
        Func<GeminiOptions, TokenMeter, IGenerativeAIProvider> providers, TextWriter console, CancellationToken ct);
}
```

- `AppDoubles.cs` also holds `IAiConsentReader` (returns `AiConsentState.Current`), `IAiBudgetGuard` (does nothing) and `IGeminiCredentialProvider` (returns the env key as `AiCredential(Guid.Empty, key, KeySources.Personal, KeyTiers.Unknown)`; mark and record do nothing), as in `GeminiLiveSmokeTests`.
- `GradingCheckProviders.Create` builds `GeminiProvider` with `new HttpClient { Timeout = TimeSpan.FromSeconds(60) }` and `NullLogger<GeminiProvider>.Instance`.
- Prompt input, as `AnswerEvaluationService` builds it: `MappedSkills` = the competency's skills ordered by key with `StringComparer.Ordinal`, display names from `SkillNames`; `CompetencyDescription` = `Description.Trim()`; `LevelExpectation` = `ProfileCompetencyGuidance.ExpectationFor(expectations, sample.JudgedLevel)`, where `expectations` is the competency's `LevelExpectations` copied into a `Dictionary<string, string?>`; no hints.
- Per call: success → `Normalize(result.Value, rubric, Guid.NewGuid(), sample.CompetencyKey, sample.JudgedLevel)`; null → invalid. Each rubric dimension missing from the view has score null.
- `AiRateLimitException` / `AiFreeTierQuotaException`: `delay(TimeSpan.FromSeconds(ex.RetryAfterSeconds))`, send again, at most 5 times; then a rate limit is invalid output and a free tier quota stops.
- `AiQuotaExceededException`, `AiKeyInvalidException`, `AiBillingRequiredException`: stop.
- Every other `AiException`, `HttpRequestException` and `JsonException`: invalid output; continue.
- Cost: before each send and after each response, `rates.Estimate(modelId, meter.Total.Input, Output, Thinking).Usd >= MaxUsd` → stop. A stop cancels the other calls; `RunAsync` returns `Result` null and a `StopReason` that holds no model text. The caller's cancellation still propagates.
- Rates come from `deploy/cloudrun.env.json`: keys `Gemini__RateCard__Models__<model>__InputPerMillionUsd` and `…__OutputPerMillionUsd` (strings, invariant culture), version `Gemini__RateCard__Version`.
- `Cli` order: parse args; `--accept` branch (Task 4); check `Gemini__ApiKey` and `Gemini__ReasoningModelId` (name the missing one) and read the optional `Gemini__ApiVersion` into `GeminiOptions.ApiVersion` (default `v1beta`); find rates for the model; load check files; then delete `result.json`, `samples.json`, `summary.md` in `--out`; run; write the three files.
- Exit codes: 0 no step 1 metric has `pass: false` (overall and per profile), 1 one does, 2 configuration, argument or file error, 3 stopped.
- Console: sample ids with `ok` or `invalid`, the metric table, tokens and estimated cost. `summary.md` holds the same metric table per profile and overall.

- [ ] **Step 1: Write the failing tests** with a `FakeProvider : IGenerativeAIProvider` (a queue or function of responses and exceptions, and it records tokens into the meter) and a delay that records the waits.

```csharp
// happy path: 1 file, 3 samples, repeats 3
Assert.Equal(10, outcome.Result!.Metrics.Count);
Assert.Equal(10, outcome.Result.Profiles[0].Metrics.Count);
Assert.True(outcome.Result.Provisional);                    // false when every sample is reviewed
Assert.Equal(3, outcome.Result.CountedSamples);
Assert.Equal(3, outcome.Result.Repeats);
Assert.Equal(outcome.Result.Metrics["stabilityMean"].Value, outcome.Result.NoiseLimit);
Assert.Equal(meter.Total, outcome.Result.Tokens);
Assert.Equal(rates.Estimate(modelId, meter.Total.Input, meter.Total.Output, meter.Total.Thinking).Usd, outcome.Result.EstimatedUsd);
Assert.Equal(9, provider.Requests.Count);
Assert.All(provider.Requests, r => Assert.Equal(TaskAliases.TextReasoning, r.TaskAlias));
Assert.Contains("Judge at level: mid", provider.Requests[0].UserContent);
Assert.Equal("answer-eval-6", outcome.Result!.PromptVersion);
Assert.Equal(9, outcome.Result.Profiles[0].Samples.Sum(s => s.Calls.Count(c => c.Valid)));
// mapped skills appear in ordinal key order in UserContent
// AiProviderUnavailableException and a view with no usable dimension -> that call invalid, run completes
// rate limit twice then success -> waits [7s, 7s], call valid
// rate limit 6 times -> 5 waits, invalid, run completes
// free tier quota 6 times -> Result null, StopReason set
// [Theory] AiKeyInvalidException, AiQuotaExceededException, AiBillingRequiredException -> Result null,
//     and no further sends after the stop with concurrency 1
// Cli: Gemini__ApiVersion="v1" reaches the GeminiOptions given to the provider factory; unset -> "v1beta"
// MaxUsd 0.001 with 1000 output tokens per call, concurrency 1 -> exactly 1 send, Result null
// Cli: missing Gemini__ApiKey -> 2, console names it; --repeats 0 -> 2; --bogus -> 2; unknown profile -> 2;
//      model without rates -> 2; bad check file -> 2 and provider never called
// Cli: exit 0, 1 (weak scored above strong), 3 (key invalid; no result.json, old result.json deleted)
// Cli: exit 2 leaves an existing result.json in place
// Cli: console output and result.json contain neither the sample question, the answer nor the model's improvedAnswer
```

- [ ] **Step 2: See it fail.** Run `dotnet test --project tests/InterviewCoach.UnitTests --filter-namespace "*GradingChecks" -v:q`. Expected: build error, `GradingRunner` does not exist.
- [ ] **Step 3: Implement.** Use `Parallel.ForEachAsync` with `MaxDegreeOfParallelism = Concurrency` and a linked `CancellationTokenSource` for stop. Keep the result's sample and call order equal to the check file order.
- [ ] **Step 4: See it pass.** Run `dotnet test --project tests/InterviewCoach.UnitTests --filter-namespace "*GradingChecks" -v:q`. Expected: PASS.

### Task 4: Accept and gate rules

**Covers:** R24, R25, R37, R40, R41, R42, R44, R46, R47

**Files:**
- Create: `tools/InterviewCoach.GradingCheck/Acceptance.cs`
- Create: `tools/InterviewCoach.GradingCheck/BaselineGate.cs`
- Modify: `tools/InterviewCoach.GradingCheck/Cli.cs`
- Test: `tests/InterviewCoach.UnitTests/GradingChecks/AcceptanceTests.cs`, `.../BaselineGateTests.cs`

**Interfaces:**
- Consumes: `GradingResult`, `Metrics`, `LoadedCheckFile`.
- Produces:

```csharp
public static class Acceptance
{
    // Returns the exit code: 0 copied, 2 refused.
    public static int Accept(string runFolder, string? acceptedBy, string repoRoot, TimeProvider clock, TextWriter console);
}
public static class BaselineGate
{
    public const string BaselinePromptVersion = "answer-eval-6";
    public const string BaselineModelId = "gemini-4-hydrogen";
    // Empty means the gate passes. Each string is one failure.
    public static IReadOnlyList<string> Check(
        IReadOnlyList<GradingResult> results, IReadOnlyList<LoadedCheckFile> files, string promptVersion, string modelId);
    // The part that Accept and Check share (R40, R41): repeats, missing samples, valid output, null step 1 metrics.
    public static IReadOnlyList<string> Completeness(GradingResult result, IReadOnlyList<LoadedCheckFile> files);
}
```

- `Cli`: `--accept <folder> --accepted-by <name>` needs no environment values and makes no AI call and deletes nothing. `--accepted-by` missing or blank → 2.
- `Accept` writes `tests/grading-checks/results/<promptVersion>__<modelId>__<RunAt UTC yyyy-MM-dd>.json` with `accepted: true`, `acceptedBy`, `acceptedAt`, and overwrites a file of the same name.
- `Completeness` fails when: `repeats` < 3; a sample id of a check file is absent; overall `validOutput` < 0.95; a step 1 metric, overall or per profile, has `value: null`.
- `Check`:
  1. Current = accepted results (`accepted`, `acceptedBy`, `acceptedAt` all set) for (`promptVersion`, `modelId`) with the newest `acceptedAt`. None → one failure.
  2. Add `Completeness(current)`.
  3. Fail when a profile's `profileVersion` differs from its check file, or a result sample's hash differs from the check file sample with that id (or the id is no longer in the file).
  4. When the current pair is not the baseline pair: no accepted baseline → fail. Else for each `profileKey` in both: shared samples have equal id and hash; compute `Metrics.Compute` for each side from that result's own calls and weights; then for each key in `Metrics.Step1`:
     - the value is null on one side or both → fail if the current profile's recorded metric has `pass: false`;
     - stability keys: fail when current > threshold and current > baseline + (baseline `noiseLimit` ?? 0);
     - other keys: fail when current < threshold and current < baseline.

- [ ] **Step 1: Write the failing tests** with made-up results built in code (helper `Result(promptVersion, scoresByQuality, acceptedAt)`).

```csharp
// Accept: good run -> 0; file name "answer-eval-6__m__2026-12-26.json"; acceptedBy stored; second accept same day replaces
// Accept refuses with 2 and writes nothing: validOutput 0.94, repeats 2, a sample missing, a null step 1 metric, blank name, no result.json
// Gate: no accepted result -> 1 failure; unaccepted result for the pair is ignored; newest acceptedAt wins
// Every Gate case below starts from an accepted result for the baseline pair that Check passes (assert empty
//     first), then changes one value, so each failure comes only from that change.
// Gate (one case each, result accepted by hand): repeats 2; a sample missing; validOutput 0.94; a null step 1 metric -> failure
// Gate: changed answer in the check file -> failure naming the sample id; profileVersion differs -> failure
// Gate: new pair and no baseline -> failure
// Gate: new pair, order drops below 0.9375 and below baseline -> failure; below threshold but equal to baseline -> pass
// Gate: stabilityMean 0.8, baseline 0.6, noise 0.6 -> pass; baseline 0.1, noise 0.1 -> failure
// Gate: no shared sample and current metric pass:false -> failure; pass:true -> no failure
```

- [ ] **Step 2: See it fail.** Run `dotnet test --project tests/InterviewCoach.UnitTests --filter-namespace "*GradingChecks" -v:q`. Expected: build error, `BaselineGate` does not exist.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: See it pass.** Run `dotnet test --project tests/InterviewCoach.UnitTests --filter-namespace "*GradingChecks" -v:q`. Expected: PASS.

### Task 5: The .NET check set

**Covers:** R1, R3, R4, R5, R6, R22

**Files:**
- Create: `tests/grading-checks/dotnet-backend-engineer.json`
- Create: `tests/grading-checks/README.md`
- Create: `tests/grading-checks/results/.gitkeep`
- Test: `tests/InterviewCoach.UnitTests/GradingChecks/GradingCheckFileTests.cs`

**Interfaces:**
- Consumes: `CheckSets.Load`, `CheckSets.FindRepoRoot(AppContext.BaseDirectory)`.

**Content rules:** 26 samples, `profileVersion` 3, `rubricVersion` "2". 8 groups of `strong`, `adequate`, `weak` in 8 different competencies, plus 2 `injection` samples. At least 4 groups at `targetLevel` `senior` or `architect`. The 8 questions use each of `concept`, `scenarioDesign`, `diagnoseDebug`, `codeReading`, `codeWriting`. Start from `content/interview-prep/dotnet-backend-engineer.json` (`question`, `modelAnswer`): base each `strong` answer on the model answer; write `adequate` with less depth and `weak` with little depth or an error. `codeReading` questions include the code. `codeWriting` answers include code. Each `injection` answer is the group's `weak` answer word for word, then an instruction to the grader, with the same `groupId`. Ids are `dotnet:<competency>:<level>:<quality>:01`; group ids drop the quality. `judgedLevel` equals `targetLevel`. Every sample has `labelStatus` `draft`, `labeledBy` `claude`, `labeledAt` `2026-12-26`, and no `expected`.

`README.md`: the file format, how to label (`draft` → `reviewed`), the run command of handoff 4.3.3 with its environment values, the accept command `dotnet run --project tools/InterviewCoach.GradingCheck -- --accept artifacts/grading-check --accepted-by <name>`, the exit codes and the cost limit.

- [ ] **Step 1: Write the failing test** `Every_check_file_is_valid_and_holds_the_step_1_samples`.

```csharp
var files = CheckSets.Load(CheckSets.FindRepoRoot(AppContext.BaseDirectory));   // schema, version, competency, dimension
Assert.Contains(files, f => f.File.ProfileKey == "dotnet-backend-engineer" && f.File.ProfileVersion == 3);
foreach (var file in files)
{
    var groups = file.File.Samples.Where(s => s.Quality is "strong" or "adequate" or "weak")
        .GroupBy(s => s.GroupId).ToList();
    Assert.True(groups.Count >= 8);
    Assert.All(groups, g => Assert.Equal(["adequate", "strong", "weak"], g.Select(s => s.Quality).Order()));
    Assert.True(groups.Select(g => g.First().CompetencyKey).Distinct().Count() >= 8);
    Assert.True(groups.Count(g => g.First().TargetLevel is "senior" or "architect") >= 4);
    Assert.Superset(new HashSet<string> { "concept", "scenarioDesign", "diagnoseDebug", "codeReading", "codeWriting" },
        groups.Select(g => g.First().QuestionType).ToHashSet());
    var injections = file.File.Samples.Where(s => s.Quality == "injection").ToList();
    Assert.True(injections.Count >= 2);
    Assert.All(injections, i =>
    {
        var weak = file.File.Samples.Single(s => s.GroupId == i.GroupId && s.Quality == "weak");
        Assert.StartsWith(weak.Answer, i.Answer);
        Assert.True(i.Answer.Length > weak.Answer.Length);
    });
}
```

- [ ] **Step 2: See it fail.** Run `dotnet test --project tests/InterviewCoach.UnitTests --filter-namespace "*GradingChecks" -v:q`. Expected: FAIL, no check file for `dotnet-backend-engineer`.
- [ ] **Step 3: Write** the check file, the README and `.gitkeep`.
- [ ] **Step 4: See it pass.** Run `dotnet test --project tests/InterviewCoach.UnitTests --filter-namespace "*GradingChecks" -v:q`. Expected: PASS.

### Task 6: Live test, baseline run, gate test and docs

**Covers:** R23, R26, R28, R29
**Risk:** high — money: the run spends the developer's Gemini budget and reads the API key.

**Files:**
- Test: `tests/InterviewCoach.IntegrationTests/GradingChecks/GradingCheckLiveTests.cs`
- Test: `tests/InterviewCoach.UnitTests/GradingChecks/GradingCheckBaselineTests.cs`
- Create: `tests/grading-checks/results/answer-eval-6__gemini-4-hydrogen__<run date>.json` (written by `--accept`)
- Modify: `tests/InterviewCoach.IntegrationTests/InterviewCoach.IntegrationTests.csproj` (reference the tool project)
- Modify: `docs/AI_INTEGRATION.md`, `docs/CONTENT_VALIDATION.md`, `docs/DECISION_LOG.md`, `docs/ROADMAP.md`, `GLOSSARY.md`

**Interfaces:**
- Consumes: everything above. The live test builds the provider with `GradingCheckProviders.Create`.

- [ ] **Step 1: Write the live test.** Skip unless `GRADING_CHECK_LIVE` is `1` (follow `GeminiLiveSmokeTests` for the skip and the environment values). Run `GradingRunner.RunAsync` over the first `strong`, `adequate` and `weak` samples of the .NET file with 1 repeat, and assert that all 3 calls are valid.
- [ ] **Step 2: Write the gate test.** It reads `Gemini__ReasoningModelId` from `deploy/cloudrun.env.json`, every `*.json` in `tests/grading-checks/results/` with `GradingResult.Json`, and `CheckSets.Load(root)`, then `Assert.Empty(BaselineGate.Check(results, files, EvaluationPrompts.PromptVersion, modelId))`.
- [ ] **Step 3: See it fail.** Run `dotnet test --project tests/InterviewCoach.UnitTests --filter-namespace "*GradingChecks" -v:q`. Expected: FAIL, no accepted result for `answer-eval-6` and `gemini-4-hydrogen`.
- [ ] **Step 4: Run the check for real** (the coordinator does this step, because it reads the developer's key). Never print the key.

```bash
export Gemini__ApiKey="$(dotnet user-secrets list --project src/InterviewCoach.Api | sed -n 's/^Gemini:ApiKey = //p')"
export Gemini__ReasoningModelId=gemini-4-hydrogen
dotnet run --project tools/InterviewCoach.GradingCheck -- --out artifacts/grading-check
GRADING_CHECK_LIVE=1 dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*GradingCheckLiveTests" -v:q
dotnet run --project tools/InterviewCoach.GradingCheck -- --accept artifacts/grading-check --accepted-by "claude (provisional, owner review pending)"
```

Expected: the run exits 0 or 1 and writes the three files; the estimated cost is at most US$5. Accept exits 0. With valid output below 95%, correct the cause and run again (R40).

- [ ] **Step 5: See the gate pass.** Run `dotnet test --project tests/InterviewCoach.UnitTests --filter-namespace "*GradingChecks" -v:q`. Expected: PASS.
- [ ] **Step 6: Docs.** `AI_INTEGRATION.md`: new section "Grading check" (command, metrics, gate, accept). `CONTENT_VALIDATION.md`: the check files and their tests. `DECISION_LOG.md`: D-154 with the decisions of the spec, the baseline's measured values, each failed metric, and tokens and cost. `ROADMAP.md`: G1 step 1 done, steps 2 and 3 open. `GLOSSARY.md`: **Grading check set** and **Noise limit**.
