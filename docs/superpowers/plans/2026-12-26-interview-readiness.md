# Interview Readiness Implementation Plan

**Status:** approved

**Spec:** docs/superpowers/specs/2026-12-26-interview-readiness-design.md

> To execute or resume this plan, invoke /planning.

**Goal:** On Progress, a learner sees which requirements they meet for one Career Profile and level, with one next step for each open requirement.

**Architecture:** A pure `ReadinessRules` turns loaded evidence into requirements. `ReadinessService` loads that evidence on read and one new GET route returns it behind a setting. A web card renders it on Progress, and the new Interview page obeys the values of the card's links.

## Global Constraints

- Build on `feat/g4-interview-readiness` from `feat/interview-gaps`, only after G2 (behavioral round) is merged. No migration. No AI call and no database write (R14).
- Limits: window 120 days; 3 counted reports; coverage 60; weak skill: weight 0.05 or more and mean below 5; 2 theme answers, newest with 3 or more `clear` parts.
- Target score: `junior` 5, `mid` 6, `senior` 7.5, `architect` 8.5.
- States: `met`, `not_met`, `no_data`. Summary states: `not_enough_evidence`, `all_met`, `some_open`. Requirement keys in this order: `interviews`, `score`, `coverage`, `weak_skills`, `behavioral`.
- Setting `Features:InterviewReadiness`: default false, true in development and in the e2e environment. It stays off in production.
- Texts, exact: "Interview readiness", "Not enough evidence yet", "{n} of {total} requirements met", "All requirements met", "Met", "Not met", "No data", "Built from your assessed Interviews and drills at this level in the last {windowDays} days. It is not a hiring prediction.", "This profile has a new rubric. Interviews scored with the old rubric do not count.", "Complete a {level} Interview" ("Complete an architect Interview"), "Practice {dimension}", "Get evidence for {competency}", "Practice {competency}", "Do an Interview of 30 minutes or more". Never "Ready to apply", "You will pass" or an overall number.
- `TreatWarningsAsErrors` is on. Tests: `dotnet test --project <project> --filter-class "*Name" -v:q` (no `--nologo`). Web: `npm test`, `npm run lint`, `npm run build`, `npx tsc --noEmit`. Read `web/AGENTS.md` before web code.
- No What's New entry: the setting is off in production.

## Choices

- A profile's level has no `behavioral` type when the level's question blueprint has no `behavioral` entry, the test that G2 uses. So the `behavioral` row follows the current profile version.
- A drill's profile, level and rubric are the drill's own stored values; they were copied from its source.
- For the tie of the newest theme answer, a drill has the sequence of its source Turn, and 0 without one.
- When the newest 3 reports hold no dimension score, the `score` action is the `interviews` action.
- "Rubric order" is the order of `RubricSnapshot.Dimensions` of the current profile version.
- Action types on the wire: `interview`, `practice_dimension`, `competency_evidence`, `competency_practice`, `behavioral_interview`.
- Row labels and value formats are those of Task 3; the spec names the values, not their wording.
- "Complete a {level} Interview" reads "an" before "architect", for grammar.
- The parity test of R22 is a C# unit test that reads `web/src/lib/interviews/study-prompt.ts`.

## Review Focus

- Another user's Interviews and drills must change no requirement (Task 2).
- A Learning Mode Interview, or a drill from one, must change nothing (Task 2).
- A stored report or evaluation with JSON of the wrong shape must not break Progress: the row is skipped (Task 2).
- A link from the card must win over a saved setup draft, and a plain visit must keep the learner's edits (Task 4).
- The route or card failing must leave Progress as before (Task 3).

---

### Task 1: Readiness rules

**Covers:** R1, R2, R3, R4, R5, R6, R7, R8, R10, R22

**Files:**
- Create: `src/InterviewCoach.Application/Progress/ReadinessContracts.cs`, `ReadinessRules.cs`
- Test: `tests/InterviewCoach.UnitTests/Progress/ReadinessRulesTests.cs` (create)

**Interfaces — Produces:**

```csharp
public sealed record ReadinessCompetency(string Key, string Name, decimal Weight);               // profile order
public sealed record ReadinessDimension(string Key, string Name, int? Score);
public sealed record ReadinessReport(Guid InterviewId, DateTimeOffset EndedAt, decimal Overall,
    IReadOnlyList<ReadinessDimension> Dimensions);
// ClearParts is null unless the evaluation is a theme answer (theme key and STAR)
public sealed record ReadinessEvaluation(string CompetencyKey, IReadOnlyList<int> Scores, int? ClearParts,
    DateTimeOffset Time, int Sequence);
public sealed record ReadinessEvidence(string Level, bool BehavioralApplies,
    IReadOnlyList<ReadinessCompetency> Competencies, IReadOnlyList<string> DimensionOrder,
    IReadOnlyList<ReadinessReport> Reports, IReadOnlyList<ReadinessEvaluation> Evaluations);
public sealed record ReadinessAction(string Type, string? CompetencyKey = null, string? CompetencyName = null,
    string? DimensionKey = null, string? DimensionName = null, Guid? InterviewId = null);
public sealed record ReadinessRequirement(string Key, string State, decimal? Current, decimal Target,
    int? ClearParts, ReadinessAction? Action);
public sealed record ReadinessResult(string State, int Met, int Total,
    IReadOnlyList<ReadinessRequirement> Requirements);
public sealed record ReadinessView(string CareerProfileKey, string TargetLevel, string RubricVersion,
    string State, int Met, int Total, IReadOnlyList<ReadinessRequirement> Requirements,
    int WindowDays, DateTimeOffset ComputedAt, bool RubricChanged);

public static class ReadinessRules
{
    public const int WindowDays = 120;
    public static decimal TargetScore(string level);   // ArgumentOutOfRangeException for another level
    public static ReadinessResult Evaluate(ReadinessEvidence evidence);
}
```

`Reports` holds counted reports only, and `Evaluations` counted evaluations only; the service applies the filters. `ReadinessRules` ignores a competency key that `Competencies` does not have for `coverage` and `weak_skills` (R8), and uses only evaluations with `ClearParts` for `behavioral`. Every open requirement has exactly the action of R10; a met one has null.

- [x] **Step 1:** Write failing tests, one fact or theory row per line.

```csharp
// TargetScore: junior 5, mid 6, senior 7.5, architect 8.5
// Target_scores_equal_the_report_page: parse "levelTargets" in web/src/lib/interviews/study-prompt.ts
//   (find the repo root with RepoPaths in tests/InterviewCoach.UnitTests/CareerProfiles) and compare all four values
// interviews: 0 reports no_data current 0; 2 not_met; 3 met
// score: 2 reports no_data current null; newest 3 of 4 overalls 7.4,7.5,7.6 at senior -> current 7.5 met;
//   mean 7.449999 -> 7.4 not_met; 6.25 -> 6.3 (away from zero)
// coverage: weights .5,.3,.2; evidence for .5 only -> 50 not_met; .5+.2 -> 70 met; none -> no_data current null;
//   share 59.99 -> 59; an evaluation with no scores gives no evidence; unknown key ignored
// weak_skills: weight .04 competency with mean 2 -> not counted; mean 4.95 -> rounds to 5.0 not weak;
//   mean 4.94 -> weak, current 1 not_met; no competency in scope -> no_data current null
// behavioral: absent when BehavioralApplies false, or level junior; total 4 then, else 5
//   none -> no_data current 0; 1 answer -> not_met; 2 answers newest clear 3 -> met, ClearParts 3;
//   newest clear 2 -> not_met; equal times -> higher Sequence decides
// summary: 1 report -> not_enough_evidence even if other rows are met; all met -> all_met;
//   else some_open with Met and Total
// actions: interviews -> "interview"; score not_met -> "practice_dimension" with the lowest mean dimension
//   over the newest 3 (tie: DimensionOrder) and the newest report's InterviewId; score no_data -> "interview";
//   no dimension scores -> "interview"; coverage -> "competency_evidence" for the largest weight without
//   evidence (tie: profile order); weak_skills not_met -> "competency_practice" lowest mean (tie: weight,
//   then order); weak_skills no_data -> largest weight; behavioral -> "behavioral_interview"
```

- [x] **Step 2:** `dotnet test --project tests/InterviewCoach.UnitTests --filter-class "*ReadinessRulesTests" -v:q` — fails to compile.
- [x] **Step 3:** Implement.
- [x] **Step 4:** Run again. PASS.

### Task 2: Readiness route

**Covers:** R9, R11, R12, R13, R14, R15
**Risk:** high — new API contract that reads learner evidence

**Files:**
- Create: `src/InterviewCoach.Infrastructure/Progress/ReadinessService.cs`
- Modify: `src/InterviewCoach.Infrastructure/Progress/ProgressService.cs` (`ParseReport` becomes `internal static`, and `ParsedReport` `internal`), `DependencyInjection.cs`, `src/InterviewCoach.Api/Endpoints/ProgressEndpoints.cs`, `appsettings.json`, `appsettings.Development.json`, `scripts/e2e-up.ps1`, `scripts/e2e-up.sh`
- Test: `tests/InterviewCoach.IntegrationTests/Progress/ReadinessTests.cs` (create)

**Interfaces:**
- Consumes: Task 1 records and `ReadinessRules`; `InterviewProfileSnapshot.LoadAsync(key, ct)` (current published version, weights, question blueprint); `RubricSnapshot.LoadAsync(db, versionId, ct)`; `BehavioralThemes.Find`.
- Produces: `GET /api/v1/progress/readiness?careerProfileKey={key}&targetLevel={level}` → 200 `ReadinessView`.

Order in the handler: setting false → 404; missing key or a level outside the four → 400 on `careerProfileKey` or `targetLevel`; unknown profile → 404 `CAREER_PROFILE_NOT_FOUND`. The handler reads the setting on each request.

Evidence: Interviews of the profile with `mode` interview, status ended, `TargetLevel` = level, `EndedAt` within 120 days of the clock. Those with the current rubric version count. Report: highest `Version` per Interview, then completed with an overall. Evaluations: the Turns of counted Interviews, with the Turn's competency key and sequence. Drills: status `evaluated`, `EvaluatedAt` within the window, the profile, the level, a source Interview with `mode` interview, and a `CareerProfileVersion` with the current rubric version. `Scores` are the assessed dimension scores of the stored JSON; `ClearParts` counts `clear` among the four STAR parts when the key is a theme and `star` exists. A row whose JSON does not have the expected shape is skipped. `ReadinessDimension.Score` is null when the report dimension is not assessed. `RubricChanged` = summary `not_enough_evidence` and a completed report exists on an in-window Interview of this profile and level with another rubric version.

- [x] **Step 1:** Write failing tests. Seed rows through `AppDbContext`, as the progress tests do, and enable the setting on the test host.

```csharp
// setting off -> 404; on: signed out -> 401
// no data -> 200, not_enough_evidence, all rows no_data, rubricChanged false
// 3 reports, evaluations and drills -> expected states, current values and actions
// none of these changes the response: Learning Mode Interview, drill from one, drill without a source
//   Interview, other level, ai_assessed, older than 120 days, other rubric, another user's rows,
//   self-ratings, Coding Lab attempts
// a failed newest report version hides an older completed one
// report, evaluation and drill evaluation with valid JSON of the wrong shape (null, [], "text",
//   {"dimensions":"x"}; the columns are jsonb) -> 200, rows skipped
// only an old-rubric report -> rubricChanged true
// unknown level -> 400; unknown profile -> 404 CAREER_PROFILE_NOT_FOUND
// the request writes no row and calls no provider (provider call count 0, no key configured)
```

- [x] **Step 2:** `dotnet test --project tests/InterviewCoach.IntegrationTests --filter-class "*ReadinessTests" -v:q` — fails (404).
- [x] **Step 3:** Implement. `appsettings.json` holds `"Features": { "InterviewReadiness": false }`, the development file `true`, both e2e scripts `Features__InterviewReadiness=true`.
- [x] **Step 4:** Run `*ReadinessTests` and `*ProgressEndpointTests`. PASS.

**Ruling:** `ReadinessService` is registered in `Program.cs`, not `DependencyInjection.cs` — the other progress services are registered there.

### Task 3: Readiness card on Progress

**Covers:** R16, R17, R18, R19, R20, R21

**Files:**
- Create: `web/src/components/progress/readiness-card.tsx`, `readiness-card.test.tsx`
- Modify: `web/src/app/(app)/progress/page.tsx`, `web/src/lib/progress/types.ts`
- Test: also the progress page's test file

**Interfaces:**
- Consumes: Task 2 route.
- Produces: `ReadinessView` type (camelCase of the record) and `<ReadinessCard view={ReadinessView} level={LearningLevel} />`.

The page takes `searchParams.level`; a value that `isLearningLevel` rejects means the default, which is `planLevel`. It loads the route with `.catch(() => null)` and renders the card directly below the Career Profile chips, only when the view is not null. The picker is four links `/progress?profile={key}&level={level}` with `aria-current` on the chosen one. Profile chips keep their links without `level`. Action links:

- `interview`: `/interviews/new?profile={key}&level={level}&mode=interview`
- `competency_evidence`, `competency_practice`: the same plus `&competency={competencyKey}`
- `behavioral_interview`: the same plus `&duration=30`
- `practice_dimension`: `/interviews/{interviewId}`

Row labels: "Assessed Interviews", "Score", "Coverage", "Weak skills", "Behavioral answers". Each row shows the state word with a `StatusPill`, then "{current} of {target}" (`score`: one decimal; `coverage`: with `%`; `weak_skills`: "{current} weak, target 0"; no current: "Target {target}"). `behavioral` adds "{clearParts} of 4 parts clear in the newest answer" when not null. A level name in an action is "junior", "mid-level", "senior" or "architect", with "an" before "architect"; test that case.

- [x] **Step 1:** Write failing tests.

```tsx
// each summary state gives its exact text; each row state its word; each action type its text and href
// the disclaimer is present; no "%" outside the coverage row; no "Ready to apply", "You will pass"
// rubricChanged shows the rubric sentence
// page: card sits before the first other card; ?level=senior requests targetLevel=senior and marks it;
//   an invalid level uses the default; a rejected readiness fetch renders the page without the card
```

- [x] **Step 2:** `cd web && npx vitest run src/components/progress/readiness-card.test.tsx` — fails.
- [x] **Step 3:** Implement with `Card`, `StatusPill` and `LinkButton`, following `docs/DESIGN_SYSTEM.md` and the sibling `level-practice-list.tsx`.
- [x] **Step 4:** `npm test`, `npm run lint`, `npm run build`, `npx tsc --noEmit`. PASS (the known local CRLF failure `generated_css_matches_committed` excepted).
- [x] **Step 5:** Check by hand in the running app at 390 and 1440 pixels, light and dark: no horizontal overflow and every state readable without color.

**Ruling:** Step 5 was done on a static render of the card with the built CSS (390 and 1440 px, both themes), not in the running app — this worker may not start the shared app stack.

**Ruling:** the card sits below the Career Profile chips and their "Viewing a track" note, above every card below the chips; the Real interviews card already stands above the chips and stays there — moving it is not part of R16.

**Ruling:** the disclaimer is now "Built from your assessed Interviews and drills at this level in the last {windowDays} days. It is not a hiring prediction." (R26 replaces R18) — the card did not say that evidence expires.

### Task 4: Links win on the new Interview page

**Covers:** R24, R25

**Files:**
- Modify: `web/src/components/interviews/new-interview-form.tsx`
- Test: `web/src/components/interviews/new-interview-form.test.tsx`

**Interfaces:**
- Produces: the stored draft is `InterviewSetupDraft & { link?: Partial<Pick<InterviewSetupDraft, "careerProfileKey" | "targetLevel" | "durationMinutes" | "mode">> }`.

`link` holds the values that `initial` gives for these four fields, only those that are valid. A published `initial.careerProfileKey` joins `selectableProfiles`. On restore: when a value in `link` differs from the draft's record, every value in `link` wins over the draft; other fields come from the draft. `dirty` compares the setup without `link`.

- [x] **Step 1:** Write failing tests.

```tsx
// a published profile outside the selected ones, given by the link, is selected
// draft made without a link, page with level=senior -> senior, other draft fields kept
// draft records link level=senior, learner chose mid; same link -> mid; no link -> mid
// draft records level=senior, link level=architect -> architect
// draft written from a linked page holds "link"
```

- [x] **Step 2:** `cd web && npx vitest run src/components/interviews/new-interview-form.test.tsx` — the new tests fail.
- [x] **Step 3:** Implement.
- [x] **Step 4:** Run again, then `npm run lint`. PASS.

### Task 5: Documents

**Covers:** R23

**Files:**
- Modify: `docs/DECISION_LOG.md`, `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md`, `docs/DESIGN_SYSTEM.md`, `GLOSSARY.md`, `docs/superpowers/specs/2026-12-25-readiness-at-my-level-design.md`

- [x] **Step 1:** Add D-156 (it reverses D-049: the requirements, limits, evidence filter, and the setting that is off in production), the route with its errors, the Progress card and the link rule, the glossary term **Interview readiness** (keep lines that say there is no readiness score, which stays true; reword a line that says there is no readiness view at all), and one note at the top of the 2026-12-25 spec that names D-156.
- [x] **Step 2:** `dotnet test --project tests/InterviewCoach.UnitTests -v:q`. PASS.
