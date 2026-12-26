# G2 Behavioral Round Implementation Plan

**Status:** approved
**Spec:** docs/superpowers/specs/2026-12-26-behavioral-round-design.md

> To execute or resume this plan, invoke /planning.

**Goal:** Mid, Senior and Architect Interviews on technical profiles get a behavioral round, in text and voice, and each theme answer shows its STAR parts.

**Architecture:** A fixed theme list lives in the Application layer. The planner stores the chosen theme keys in the plan JSON and two pure methods decide when a theme or the closing question is due. Fixed questions need no AI call. STAR is an optional object in the existing evaluation JSON.

## Global Constraints

- Branch `feat/g2-behavioral-round` from `feat/interview-gaps`, after G1 (`tests/grading-checks`, `tools/InterviewCoach.GradingCheck`) is merged into it.
- No EF migration. No new Career Profile version. Every new JSON field is optional when read.
- Behavioral key: a `competency_key` that starts with `behavioral.`.
- Fixed strings, exactly:
  - Opening: `Tell me about yourself and why this role fits you.`
  - Closing: `What questions do you have for me about the role or the team?`
  - The eight voice questions of spec R1, copied from its table.
- Prompt versions: `interview-turn-7`, `voice-live-3`, `answer-eval-7`. Voice instruction ≤ 8,000 characters.
- Warnings are errors. Run filtered tests while you work: `dotnet test --project tests/<project> --filter-class "*<Class>" -v:q`. Run `dotnet test -v:q` once at the end of Tasks 2, 4 and 8.
- Web: read `web/AGENTS.md` before web code. Gates: `npm test`, `npm run lint`, `npm run build`, `npx tsc --noEmit` (run in `web/`). `generated_css_matches_committed` fails locally because of CRLF checkout; that failure is expected.
- Never print or write an API key. A grading run costs at most US$5.

## Choices

- `InterviewPlan.BehavioralThemes` is an `init` property with default `[]`, not a new positional parameter. Old JSON and the positional fallback in `ReportService.ParsePlan` keep working.
- The theme history needs no new query type: `PriorTurnsAsync` also returns behavioral-key Turns of other profiles. Those keys match no competency.
- The `star` part of `Evaluation.schema.json` types the values only: no `required`, `enum` or `$ref` inside it. `GeminiProvider` rejects a whole response that breaks the schema, and R23 wants only `star` dropped.
- After a primary theme answer the model decides whether to follow up, as it does for competencies. The server limits it to one.
- The voice key match lives in `VoicePrompts`, next to the completion-sentence normaliser it reuses.
- `starAgreement` is a step 1 metric with its own gate rule (value below 0.7 fails the gate). It is not compared with the `answer-eval-6` baseline, which has no STAR samples.
- No new e2e spec. The spec's tests are unit, integration and web; existing e2e specs are updated if the fixed opening changes what they see.

## Review Focus

- A plan or an evaluation stored before this change must read and behave as before.
- After the closing answer, no text path may add a Turn, and the Interview must end.
- A bad `star` from the model must never lose the evaluation.
- Existing tests that create a 30-minute `mid` or `senior` Interview now get the fixed opening question instead of the fake provider's first question. Change the test's level or expectation; do not weaken the planner.
- Behavioral keys must not reach mastery, Proficiency, the judged level or an older directive.

---

### Task 1: Themes and planner

**Covers:** R1, R2, R3, R4, R5, R6, R8, R43
**Risk:** high (the plan JSON is persisted data)

**Files:**
- Create: `src/InterviewCoach.Application/Interviews/BehavioralThemes.cs`
- Modify: `src/InterviewCoach.Application/Interviews/InterviewPlan.cs`, `InterviewPlanner.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/InterviewProfileSnapshot.cs` (`PriorTurnsAsync`)
- Test: `tests/InterviewCoach.UnitTests/Interviews/InterviewPlannerTests.cs`, new `BehavioralThemesTests.cs`; `tests/InterviewCoach.IntegrationTests/Interviews/InterviewCreateTests.cs`

**Interfaces — Produces:**

```csharp
public sealed record BehavioralTheme(string Key, string AsksAbout, string DisplayName, string VoiceQuestion);

public static class BehavioralThemes
{
    public const string Prefix = "behavioral.";
    public const string IntroductionKey = "behavioral.introduction";   // "Introduction"
    public const string ClosingKey = "behavioral.your-questions";      // "Your questions"
    public const string OpeningQuestion = "Tell me about yourself and why this role fits you.";
    public const string ClosingQuestion = "What questions do you have for me about the role or the team?";
    public const string QuestionType = "behavioral";
    public static IReadOnlyList<BehavioralTheme> All { get; }          // R1 order
    public static bool IsBehavioralKey(string? key);                   // starts with Prefix
    public static BehavioralTheme? Find(string? key);                  // one of All, else null
    public static string? DisplayName(string? key);                    // All, introduction, closing; else null
    public static string? FixedQuestion(string? key);                  // opening, closing or voice question
    public static bool AsksStar(string questionType, bool isFollowUp, string competencyKey);
}

// InterviewPlan, in the record body
public IReadOnlyList<string> BehavioralThemes { get; init; } = [];

// InterviewPlanner
public static string? RequiredTheme(InterviewPlan plan, IReadOnlyList<PlanTurnEvidence> turns, int remainingMinutes);
public static bool ClosingDue(InterviewPlan plan, IReadOnlyList<PlanTurnEvidence> turns, int remainingMinutes);
```

`AsksAbout` is the text of handoff 5.3.1. `DisplayName` of a theme is `Behavioral: <word after the dot>`, for example `Behavioral: conflict`.

- [ ] **Step 1:** Write failing tests. Use the planner test file's input builder.

```csharp
[Theory]
[InlineData("junior", 45, 0)] [InlineData("mid", 15, 0)] [InlineData("mid", 30, 1)] [InlineData("mid", 60, 1)]
[InlineData("senior", 30, 1)] [InlineData("senior", 45, 2)] [InlineData("architect", 45, 2)] [InlineData("ai_assessed", 45, 1)]
// mix without "behavioral": plan.BehavioralThemes.Count == expected

// mix with "behavioral" at the starting level: Assert.Empty(plan.BehavioralThemes)
// 30-min mid, 8 competencies: Assert.Equal(4, plan.Competencies.Count); Assert.Equal(22, plan.Competencies.Sum(c => c.Minutes)); Assert.Equal(27, plan.ActiveMinutes)
// 45-min senior, 8 competencies: 6 competencies, minutes sum 34
// priors answered conflict (old) and failure (new), 45-min senior: themes == ["behavioral.ownership", "behavioral.influence"]
// all eight answered, conflict oldest: themes[0] == "behavioral.conflict"
// Parse of a plan JSON without "behavioralThemes": Assert.Empty(plan.BehavioralThemes); serialize/parse keeps the list
// RequiredTheme, 1 theme: remaining 6 -> key; remaining 7 -> null; theme already has a Turn -> null
// RequiredTheme, 2 themes, none asked: remaining 9 -> first; 10 -> null
// ClosingDue: themed, a theme Turn, remaining 3 -> true; remaining 4 -> false; no theme Turn -> false;
//             closing Turn exists -> false; plan without themes -> false
// AsksStar: ("behavioral", false, "behavioral.conflict") true; follow-up false; introduction false; closing false;
//           ("concept", false, "x") false
// All.Count == 8 and each VoiceQuestion equals the R1 table
Assert.Equal("interview-turn-7", InterviewPlanner.PromptVersion);
```

Integration (R5 across profiles): a learner with an ended Interview on profile A that has an answered `behavioral.conflict` Turn creates a 30-minute `mid` Interview on profile B; `plan.behavioralThemes == ["behavioral.failure"]`.

- [ ] **Step 2:** `dotnet test --project tests/InterviewCoach.UnitTests --filter-class "*InterviewPlannerTests" -v:q` — fails to compile (`BehavioralThemes` missing).
- [ ] **Step 3:** Implement. In `Build`, count themes from the starting level and `DurationLimitMinutes` when the level's mix has no `behavioral`; choose by least recently answered (never answered first, ties in `All` order); compute the competency limit and minutes from `activeMinutes - 3 * themes - (themes > 0 ? 2 : 0)`; keep `ActiveMinutes`. `RequiredTheme` returns the first plan theme without a Turn when `remainingMinutes <= plan.WrapUpMinutes + 3 * unasked`. `ClosingDue` is true when the plan has themes, `remainingMinutes <= plan.WrapUpMinutes`, no Turn has `ClosingKey` and a Turn has a theme key. In `PriorTurnsAsync` change the profile condition to `interview.CareerProfileKey == profileKey || turn.CompetencyKey.StartsWith("behavioral.")`; the status filter stays.
- [ ] **Step 4:** Run the two unit classes and `*InterviewCreateTests` — pass (fix create tests whose competency counts changed, see Review Focus).

### Task 2: Text Interview flow

**Covers:** R7, R9, R10, R11, R12, R13
**Risk:** high (ending and concurrency of an Interview)

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Interviews/InterviewTurnService.cs`, `TurnValidation.cs`, `InterviewPrompts.cs`, `InterviewService.cs` (`ContinueInTextAsync`)
- Test: `tests/InterviewCoach.UnitTests/Interviews/TurnValidationTests.cs`, `InterviewPromptsTests.cs`; `tests/InterviewCoach.IntegrationTests/Interviews/InterviewTurnTests.cs`, `ContinueInTextTests.cs`

**Interfaces:**
- Consumes: Task 1.
- Produces: `TurnPromptInput` gains `bool ThemeFollowUpAllowed = false, bool NoFollowUp = false`. `InterviewTurnService.EndAsync` becomes `internal`.

- [ ] **Step 1:** Write failing tests.

```csharp
// TurnValidation: requested = theme
//   type "concept" first -> Correct; corrected -> Fallback, key == theme, type "behavioral", IsFollowUp false
//   IsFollowUp true -> Correct (no follow-up on a required theme)
// answered = theme, followUpsUsed 0, model follow-up "behavioral" -> Accept, key == theme, IsFollowUp true
//   follow-up "concept" -> Correct; corrected -> Fallback, key == theme, type "behavioral", IsFollowUp true
//   followUpsUsed 1 -> follow-up rejected
// answered = introduction or closing: follow-up rejected
// Prompts: requested theme -> contains AsksAbout, "behavioral", "work, project or study example";
//          no "ask a closing question" line even when remaining <= wrap-up
//          ThemeFollowUpAllowed -> contains the one-follow-up offer; NoFollowUp -> "Do not ask a follow-up"
//          no theme and no flags -> none of those strings

// Integration (fake provider), 30-minute senior themed Interview:
// start -> Turn 1 question == OpeningQuestion, key introduction, type behavioral, provider call count 0
// answer with remaining <= 6 -> next Turn key == the plan theme, type behavioral
// theme asked and remaining <= 3 -> next question == ClosingQuestion, no AI call for the question
// no theme asked and remaining <= 3 -> theme first, then closing
// answer the closing question -> status "ended", Turn count unchanged, report row exists
// repeat that answer request (same answerId) with the Interview forced back to active and no later Turn -> ended, no new Turn
// continue-in-text when the newest voice Turn is an answered closing question -> ended, no new Turn
// an answered closing question followed by a later voice Turn: answer, replay and continue-in-text all end, no new Turn
// turn prompt has no "If a follow-up is useful" line when a theme is requested, or after a theme Turn used its follow-up
// a competency follow-up count ignores behavioral Turns
```

- [ ] **Step 2:** `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*InterviewTurnTests" -v:q` — the new tests fail.
- [ ] **Step 3:** Implement.
  - `GenerateOpeningAsync`: themed plan returns `new OpeningTurnDraft(OpeningQuestion, IntroductionKey, false, "behavioral")` with no AI call.
  - `GenerateNextDecisionAsync`: if `ClosingDue` return an `Accept` decision for the closing question with no AI call. Else `requested = RequiredTheme(...) ?? NextCompetency(...)`. `ThemeFollowUpAllowed` = the answered Turn is a primary theme Turn, it has no follow-up and no theme is required. `NoFollowUp` = the answered key is introduction, or a theme is requested, or the answered key is behavioral and `ThemeFollowUpAllowed` is false.
  - `TurnValidation.Decide` (same signature): a theme `requestedCompetency` allows only type `behavioral` and no follow-up. A follow-up on a theme `answeredCompetency` allows only `behavioral`, cap 1, and falls back to the theme key with `IsFollowUp` true. No follow-up after introduction or closing. The correction text for a required or followed-up theme names type `behavioral`.
  - `InterviewPrompts.UserContent`: theme branch for the requested key (no `plan.Competencies.First` for it), the two flag lines, and no wrap-up line for a theme. `NoFollowUp` replaces the generic "If a follow-up is useful" line, and the theme follow-up offer names type `behavioral`.
  - Ending: **closed** means any Turn of the Interview with `ClosingKey` has an answer, because a voice reply after the closing question becomes a new Turn. In `AnswerAsync` use the hard-limit path when `hardLimit || closed`. In `ReplayAsync`, when closed and the Interview is active in text, call `EndAsync` and return the envelope. In `ContinueInTextAsync`, when closed, do not generate a decision; after the channel switch commits, call `turns.EndAsync`.
- [ ] **Step 4:** Run the covering classes, then `dotnet test -v:q` and fix tests that expected the AI opening.

### Task 3: Voice Interview

**Covers:** R14, R15, R16, R17, R18, R19, R20
**Risk:** high (external model contract)

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Interviews/VoicePrompts.cs`, `LiveTokenService.cs`, `TranscriptSegmentService.cs`
- Test: `tests/InterviewCoach.UnitTests/Interviews/VoicePromptsTests.cs`, `VoiceSummaryTests.cs`; `tests/InterviewCoach.IntegrationTests/Interviews/TranscriptSegmentTests.cs`, `LiveTokenTests.cs`

**Interfaces — Produces:**

```csharp
public sealed record VoicePriorTurn(string CompetencyKey, string Question, bool Answered);
// VoicePromptInput gains: IReadOnlyList<VoicePriorTurn>? PriorTurns = null
public static string? VoicePrompts.FixedQuestionKey(InterviewPlan plan, string question);
```

- [ ] **Step 1:** Write failing tests.

```csharp
// themed plan, no prior turns: instruction has OpeningQuestion, then each plan theme's VoiceQuestion in plan order,
//   then the topics, then ClosingQuestion; says word for word, project or study example, no follow-up,
//   do not answer the candidate's questions; no "Start with"; Length <= 8000 also with the longest plan in the test
// a theme with an answered Turn: its voice question is absent; no opening when turns exist
// last Turn unanswered, key theme: "ask this question again first" + its VoiceQuestion, once
// last Turn unanswered, technical: stored question appears inside the untrusted-data fence
// last Turn unanswered closing: ClosingQuestion appears exactly once
// remaining <= WrapUpMinutes, no closing Turn: "Ask no theme" + closing once + completion sentence; no theme questions
// closing Turn answered: ClosingQuestion absent
// plan mix has "behavioral": behavioral instruction line present; plan without themes and without behavioral: unchanged
// FixedQuestionKey: ignores case and punctuation; two fixed questions -> the later one; unrelated -> null;
//   plan without themes -> null
// TranscriptSegment: model speaks the conflict voice question -> Turn key behavioral.conflict, type "behavioral";
//   other question -> key as before, type "live_voice"
// steering: themed plan with an unasked theme, not in wrap-up -> no note; in wrap-up without closing Turn ->
//   note says ask no theme and the closing question once; after the closing Turn -> the note as before
Assert.Equal("voice-live-3", VoicePrompts.PromptVersion);
```

- [ ] **Step 2:** `dotnet test --project tests/InterviewCoach.UnitTests --filter-class "*VoicePromptsTests" -v:q` — fails.
- [ ] **Step 3:** Implement. Put the behavioral-round block before the variable sections so the 8,000-character cut cannot drop it, and make the existing "ask one brief follow-up" sentence exclude the fixed questions. `LiveTokenService` passes the Turns in sequence order. `FixedQuestionKey` checks the opening, the closing and the plan themes' voice questions with the `IsCompletionMessage` normaliser and takes the match with the last position. `MaterializeTurnsAsync` uses it before `VoiceNextCompetency` and sets type `behavioral` for a behavioral key. `BuildSteeringContextAsync` keeps setting `VoiceNextCompetency` and applies R17 to the returned note.
- [ ] **Step 4:** Run the four classes and `*InterviewVoiceCreateTests` (it asserts the voice prompt version) — pass.

### Task 4: STAR in the evaluation

**Covers:** R21, R22, R23, R24, R25, R26, R27, R28, R30
**Risk:** high (AI output contract, persisted evaluation JSON)

**Files:**
- Modify: `src/InterviewCoach.Application/Interviews/EvaluationContracts.cs`, `PracticeDrillContracts.cs`, `ReportContracts.cs`
- Modify: `src/InterviewCoach.Infrastructure/Interviews/Evaluation.schema.json`, `EvaluationPrompts.cs`, `EvaluationValidation.cs`, `AnswerEvaluationService.cs`, `PracticeDrillService.cs`, `ReportService.cs`, `EvaluationLevelProgression.cs`
- Test: `EvaluationPromptsTests.cs`, `EvaluationValidationTests.cs`, `PracticeDrillOriginalTests.cs` (unit); `EvaluationTests.cs`, `PracticeDrillTests.cs`, `ReportTests.cs` (integration)

**Interfaces:**
- Consumes: `BehavioralThemes.AsksStar`, `IsBehavioralKey`.
- Produces:

```csharp
public sealed record StarPartView(string Rating, string Evidence);          // "missing" | "weak" | "clear"
public sealed record StarView(StarPartView Situation, StarPartView Task, StarPartView Action, StarPartView Result,
    string? Ownership, bool? MeasurableResult, decimal Completeness);
public sealed record StarPartModel(string? Rating, string? Evidence);
public sealed record StarModel(StarPartModel? Situation, StarPartModel? Task, StarPartModel? Action,
    StarPartModel? Result, string? Ownership, bool? MeasurableResult);
// Last optional member "Star = null" on EvaluationModel (StarModel?), EvaluationView, ReportEvaluationView,
// PracticeDrillEvaluationView and both EvaluationScores records (StarView?).
// EvaluationPromptInput gains: bool AskStar = false
// EvaluationValidation.Normalize gains: bool askStar = false
```

- [ ] **Step 1:** Write failing tests.

```csharp
// Normalize: askStar false -> Star null; a missing part -> null, other fields kept; rating "good" -> null;
//   evidence 400 chars -> 300; ownership "we" -> null Ownership, star kept;
//   ratings clear, clear, weak, missing -> Completeness == 2.5m
//   behavioral competency key -> Directive == EvaluationDirective.None even when the model sent a topic directive
// the schema accepts a response whose star lacks a part and has rating "good"
// Prompts: AskStar -> mentions star, the three ratings, "from the answer only", leave out if not behavioral, evidence;
//   AskStar false -> no "star"; introduction key -> relevance and length, no STAR/past-example line;
//   closing key -> specific and useful, no STAR/past-example line; EvaluationPrompts.PromptVersion == "answer-eval-7"
// Integration: theme Turn evaluation stores scores.star with completeness; report evaluation returns it;
//   technical, opening, closing and follow-up Turns return star null;
//   an evaluation row without star reads with star null; the report overall and dimensions equal with and without star
// Drill: primary behavioral source -> evaluation.star set, original.star set; follow-up source -> null;
//   prep-brief behavioral drill (no source Turn) -> set
// ai_assessed: a behavioral Turn scored 10 between two technical Turns does not raise the next judged level
```

- [ ] **Step 2:** `dotnet test --project tests/InterviewCoach.UnitTests --filter-class "*EvaluationValidationTests" -v:q` — fails to compile.
- [ ] **Step 3:** Implement. Schema: optional `star` object with `situation`, `task`, `action`, `result` objects (`rating` string, `evidence` string), `ownership` string, `measurableResult` boolean; no `required`, `enum` or `$ref` inside (see Choices). `AnswerEvaluationService` and `PracticeDrillService` pass `AsksStar(type, isFollowUp, key)` as `AskStar` and `askStar`; a drill reads `IsFollowUp` from its source Turn, false without one. Every mapping from stored JSON to a view carries `Star`, also `StoredEvaluationScores` in `PracticeDrillService.cs`. `AiAssessedLevelAsync` adds `&& !turn.CompetencyKey.StartsWith("behavioral.")` to its query. The overall calculation in `ReportValidation` does not change.
- [ ] **Step 4:** Run the covering classes, then `dotnet test -v:q`. Two tests fail until Task 8: the G1 gate test ("No accepted result for prompt version 'answer-eval-7'") and `GradingRunnerTests`, which asserts `answer-eval-6`. Every other test passes.

### Task 5: Display names and other data

**Covers:** R29, R31, R35 (server)

**Files:**
- Modify: `PracticeDrillService.cs`, `LearningHintService.cs`, `src/InterviewCoach.Infrastructure/Progress/ReviewQueueService.cs` (both display-name lookups), `AnswerLibrary/AnswerLibraryService.cs` (`CompetencyAsync`)
- Test: `LearningHintTests.cs`, `PracticeDrillTests.cs`, `Progress/ReviewQueueTests.cs`, `AnswerLibrary/AnswerLibraryTests.cs`, `Progress/ProgressEndpointTests.cs`

- [ ] **Step 1:** Write failing tests: a drill, a review-queue item and an answer-library entry from a `behavioral.conflict` Turn show `Behavioral: conflict`; an `introduction` one shows `Introduction`; after an evaluated behavioral Turn (the fake model also returns a skill assessment) there is no `skill_assessments` row for the Turn and the learning plan and progress responses are unchanged; a hint and an explanation on a behavioral Turn return 200.
- [ ] **Step 2:** `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*PracticeDrillTests" -v:q` — the name assertions fail. The mastery and hint tests can pass at once; keep them as regression tests.
- [ ] **Step 3:** Put `BehavioralThemes.DisplayName(key) ??` before each raw-key fallback; in `LearningHintService` use it when the plan has no competency for the key.
- [ ] **Step 4:** Run the five classes — pass.

### Task 6: Web views

**Covers:** R30 (weakest answer), R32, R33, R34, R35 (web), R36

**Files:**
- Create: `web/src/lib/interviews/behavioral.ts`, `web/src/components/interviews/star-row.tsx`, `star-row.test.tsx`
- Modify: `web/src/lib/interviews/types.ts`, `web/src/lib/practice/types.ts`, `components/interviews/report-view.tsx`, `answer-form.tsx`, `interview-room.tsx`, `components/practice/practice-drill-room.tsx`, `lib/interviews/study-prompt.ts`
- Test: `report-view.test.tsx`, `answer-form.test.tsx`, `practice-drill-room.test.tsx`, `study-prompt.test.ts`

**Interfaces:**
- Consumes: the JSON `star` of Task 4: `{situation,task,action,result: {rating,evidence}, ownership: string|null, measurableResult: boolean|null, completeness: number} | null`.
- Produces: `behavioralName(key: string): string | null`; `<StarRow star={Star} />`; `AnswerForm` prop `nameWarning?: boolean`.

- [ ] **Step 1:** Write failing tests.

```tsx
// StarRow: heading "STAR structure"; four items with text Situation/Task/Action/Result, each with Missing|Weak|Clear and its evidence
// ownership own -> "Your own actions: Clear"; mixed -> "Your own actions: Partly. Say what you did yourself.";
//   team -> "Your own actions: Not shown. Say what you did yourself."; null -> no line
// measurableResult true -> "Measurable result: Yes"; false -> "Measurable result: No. Give a number or a concrete outcome."; null -> no line
// report-view: row only for an evaluation with star; name "Behavioral: conflict" where a name shows;
//   weakest-answer action skips behavioral.introduction and behavioral.your-questions even with the lowest scores
// drill room: row under the new evaluation and under the original when each has star
// answer-form: nameWarning shows "Do not use names of real people or companies."; absent without it
// study-prompt: a behavioral key renders its display name, never "behavioral."
```

- [ ] **Step 2:** In `web/`, `npx vitest run src/components/interviews/star-row.test.tsx` — fails (module missing).
- [ ] **Step 3:** Implement. Read `docs/DESIGN_SYSTEM.md`; use the tokens and the chip style the report already has; the rating word carries the meaning, not color. `behavioral.ts` mirrors the ten keys and names. `competencyName` in `report-view.tsx` and `study-prompt.ts` tries `behavioralName(key)` first. Room and drill page pass `nameWarning` when `questionType === "behavioral"`.
- [ ] **Step 4:** `npm test`, `npm run lint`, `npm run build`, `npx tsc --noEmit`.

### Task 7: Sample report

**Covers:** R37

**Files:**
- Modify: `web/src/lib/sample-report/sample.ts`
- Test: `web/src/lib/sample-report/sample.test.ts`, `web/src/app/sample-report/page.test.tsx`

**Interfaces — Consumes:** `ReportEvaluation.star`, `behavioralName`.

- [ ] **Step 1:** Write failing tests: first Turn is the opening (`behavioral.introduction`), last is the closing (`behavioral.your-questions`); exactly one `behavioral.conflict` Turn, and only its evaluation has `star` with a `completeness` that equals clear + 0.5 × weak; `coverage.length <= 4` and minutes sum 22 (change the R8 test from 27); behavioral keys are not in coverage, covered or missed (change the R14 and R36 loops to skip them); at least one competency is still missed.
- [ ] **Step 2:** `npx vitest run src/lib/sample-report/sample.test.ts` — fails.
- [ ] **Step 3:** Keep async (6), consistency (6), SQL (6) and secure coding (4, stays missed); drop code quality and its two Turns. Add the opening and closing answers with invented, plain content, and turn the disagreement answer into the `behavioral.conflict` theme Turn with its STAR object. Update report evidence text that names code review.
- [ ] **Step 4:** Both test files pass.

### Task 8: Grading check for STAR

**Covers:** R38, R39, R40, R41
**Risk:** high — changes the check schema and the merge gate, and calls the paid Gemini API with the real key

**Files:**
- Modify: `tests/grading-checks/schema/grading-check.schema.json`, `tests/grading-checks/dotnet-backend-engineer.json`, `tests/grading-checks/README.md`, `tools/InterviewCoach.GradingCheck/CheckSets.cs`, `GradingRunner.cs`, `Results.cs`, `Metrics.cs`, `BaselineGate.cs`
- Create: `tests/grading-checks/results/<the accepted answer-eval-7 file>`
- Test: `tests/InterviewCoach.UnitTests/GradingChecks/`

**Interfaces:**
- Consumes: `EvaluationPromptInput.AskStar`, `Normalize(..., askStar)`, `EvaluationView.Star`.
- Produces: `CheckSample.ExpectedStar` and `MetricSample.ExpectedStar` (`IReadOnlyDictionary<string,string>?`, keys `situation|task|action|result`); `CallScore.Star` (same type, optional); metric key `starAgreement`, threshold 0.7.

- [ ] **Step 1:** Write failing tests.

```csharp
// the schema accepts expectedStar with four ratings; rejects three parts or "good"
// a sample with competencyKey "behavioral.conflict" loads; "behavioral.nope" is rejected
// its request has no skills, description or level expectation and asks for star
// Hash without expectedStar equals the hash computed before this change (assert one existing sample's literal hash)
//   and changes when a rating changes
// starAgreement: 2 samples x 3 calls, one call without star -> matched / (4 * calls); no expectedStar -> value null
// gate: starAgreement 0.69 -> failure; 0.7 -> none; a profile without expectedStar samples -> no "has no value" failure
// the committed set has 6 new samples: 2 groups of strong, adequate, weak, each with expectedStar and labelStatus draft
```

- [ ] **Step 2:** `dotnet test --project tests/InterviewCoach.UnitTests --filter-namespace "*GradingChecks" -v:q` — fails to compile.
- [ ] **Step 3:** Implement. `starAgreement` joins `Metrics.Step1`; `Completeness` asks for its value only for a profile whose file has `expectedStar`; `Check` fails a current result whose `starAgreement` fails; `Worse` skips it. Append `expectedStar` to the hash array only when present. Update the `GradingRunnerTests` assertions on the prompt version and the metric count. Write the 6 samples (conflict and failure, plain .NET work stories, `questionType` `behavioral`, level `senior`, `labeledBy` as the existing draft samples).
- [ ] **Step 4:** Run the filtered tests — pass, except the gate test for the missing result.

**Ruling:** Steps 5 and 6 were not run. R41 is waived (D-155).

- [ ] **Step 5:** Real run. Export the key without printing it: `export Gemini__ApiKey="$(dotnet user-secrets list --project src/InterviewCoach.Api | sed -n 's/^Gemini:ApiKey = //p')"` and `export Gemini__ReasoningModelId=gemini-4-hydrogen`, then `dotnet run --project tools/InterviewCoach.GradingCheck -- --out artifacts/grading-check --max-usd 5` with the baseline model. Expected: exit 0 or 1 and `starAgreement >= 0.7`. If below 0.7, improve the prompt or correct a wrong expected rating, and run again; three runs at most. Still below: stop, report, do not merge.
- [ ] **Step 6:** Accept with `--accept artifacts/grading-check --accepted-by "claude (provisional, owner review pending)"`, then `dotnet test -v:q` — all pass, including the gate. Commit the result file.

### Task 9: Docs

**Covers:** R42

**Files:**
- Modify: `docs/AI_INTERVIEWER_GUIDELINES.md`, `docs/AI_INTEGRATION.md`, `docs/PRODUCT_SPEC.md`, `docs/API_SPEC.md`, `docs/DESIGN_SYSTEM.md`, `docs/DECISION_LOG.md`, `GLOSSARY.md`

- [ ] **Step 1:** Describe the behavior as R42 lists it: the round and theme counts, fixed questions, voice differences and accepted limits from the spec's state table; `star` in the evaluation, report and drill shapes; the theme keys; the STAR row; D-155 with the measured `starAgreement` and run cost; that Interviews before and after have a different mix of questions; the glossary terms **Behavioral round** (part of one Interview, not a word for a Turn), **Behavioral theme**, **STAR structure**, and `answer-eval-7` in **AI Answer Coach** (state there which prompt version the coach uses after this change).
- [ ] **Step 2:** `rtk grep "answer-eval-6\|interview-turn-6\|voice-live-2" docs GLOSSARY.md` — only historical mentions remain (old decisions, the baseline, earlier specs and plans).
