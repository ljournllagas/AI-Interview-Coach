# Prep Brief Study Paths Implementation Plan

**Status:** approved

**Spec:** `docs/superpowers/specs/2026-12-23-prep-brief-study-paths-design.md`

> To execute or resume this plan, invoke /planning.

**Goal:** Link confidently matched Prep Brief gaps, weak requirements and study actions to Career Profile competencies, and let the learner add a matched competency to the Learning Plan with one click.

**Architecture:** A new `MatchConfident` method on `PrepBriefCompetencyMatcher` scores items against the current published profile version's competencies. `PrepBriefService.ViewAsync` adds a computed `StudyLinks` list to every `PrepBriefView`; stored content and the input hash do not change. A new `POST /api/v1/learning-plan/items` endpoint reuses the idempotent plan insert, and the panel renders a `Study this gap` group with links and an `Add to learning plan` button.

## Global Constraints

- No migration, prompt, input-hash, AI or consent change (spec Risk line).
- `PrepBriefCompetencyMatcher.Match` must keep its exact behaviour (R1).
- Exact copy (R6, R7): `Study this gap`, `Linked competency: {competencyDisplayName}`, `Open competency hub`, `Practice Prep Bank questions`, `Browse glossary terms`, `Add to learning plan`, `Adding…`, `Added to your learning plan.`, `This competency is already completed in your learning plan.`, `Open learning plan`, `Couldn't add to the learning plan. Try again.`, `Choose a competency from this career profile.`
- Exact accessible names: `Open competency hub for {name}`, `Practice Prep Bank questions for {name}`, `Browse glossary terms for {name}`, `Add to learning plan ({name})`, `Adding… ({name})`.
- Links and buttons are at least 44 px tall (`tap-link` with `min-h-11`, or `Button` with `className="min-h-11"`).
- The panel never calls the add endpoint without a click (R7).
- Do not edit `docs/DECISION_LOG.md`, `GLOSSARY.md` or the handoff (R9).
- One task per commit, tests in the same commit, subject `task N: <summary>`.

## Choices

- `PrepBriefService.ViewAsync` loads the competency options with the same query shape as `PracticeDrillService` (line ~326): `db.ProfileCompetencies.AsNoTracking().Where(row => row.CareerProfileVersionId == context.VersionId).OrderBy(row => row.SortOrder).Select(row => new PrepBriefCompetencyOption(row.Competency.CompetencyKey, row.Competency.DisplayName, row.Competency.Description, row.LevelExpectations, row.SortOrder))`. Reason: an existing, tested projection.
- `StudyLinks` order: all gap links by index, then requirement links by index, then study-action links by index. Reason: deterministic output for tests and the client.
- The competency-key message is a new constant `ProgressErrors.LearningPlanCompetencyInvalid = "Choose a competency from this career profile."` next to `ProgressErrors.CareerProfileRequired`. Reason: the existing messages live there.
- `AddItemAsync` checks `careerProfileKey` first (existing `LoadProfileAsync`), then `competencyKey`. Reason: same order as the other plan routes; an unknown profile cannot validate a competency.
- The client parser lives in a new file `web/src/lib/prep-briefs/study-links.ts` (`normalizeStudyLinks`), unit-tested on its own. Reason: R5's tolerance rules are pure logic and easier to test outside the panel.
- The add state is `useState<{ briefId: string | null; byKey: Record<string, AddState> }>`. Rendering reads `byKey` only when `adds.briefId === brief.id`, and uses `{}` otherwise. The load effect also clears the state (`{ briefId: null, byKey: {} }`) after its `setBrief(null)`. A click runs `setAdds((prev) => ({ briefId: clickedId, byKey: { ...(prev.briefId === clickedId ? prev.byKey : {}), [competencyKey]: { status: "busy" } } }))`; each later update is functional and does nothing when the stored `briefId` differs from that id. Reason: resets per brief (R7), and a late response for an old brief cannot overwrite the new brief's state.
- Each button is disabled only while its own competency's request runs. Reason: R7 keys state by competency; other competencies stay usable.
- The study-actions list changes from `map((action) => …)` with `key={action}` to `map((action, index) => …)` with `key={`${action}-${index}`}`, each `<li>` keeps `flex gap-2` and its bullet dot, and only a linked action wraps its text span and `StudyLinkGroup` in `<div className="flex min-w-0 flex-col gap-2">`. Reason: the index is the R2 address, and duplicate action text must not collide.

## Review Focus

1. A tie or a one-word overlap must give no link (Task 1 tests `MatchConfident_returns_null_on_tie` and `MatchConfident_requires_score_two`).
2. A requirement with status `strong` must get no link even when its text matches (Task 2 test `View_returns_confident_study_links_for_gaps_weak_requirements_and_actions`).
3. A retired profile must still render the brief, with `studyLinks: []` (Task 2 test `View_returns_empty_study_links_when_profile_is_not_active`).
4. Adding a completed competency must leave it completed and show the completed message (Task 3 test `Add_item_leaves_completed_row_completed`; Task 5 test `shows_completed_message_when_plan_has_no_item`).
5. Malformed `studyLinks` must not break the panel (Task 4 tests in `study-links.test.ts`).

### Task 1: Confident matcher

**Covers:** R1

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Interviews/PrepBriefCompetencyMatcher.cs`
- Test: `tests/InterviewCoach.UnitTests/Interviews/PrepBriefCompetencyMatcherTests.cs`

**Interfaces:**
- Produces: `public static PrepBriefCompetencyOption? MatchConfident(string text, IReadOnlyList<PrepBriefCompetencyOption> options)`

- [ ] **Step 1: Write the failing tests** (options built with `new PrepBriefCompetencyOption(key, displayName, description, "{}", sortOrder)`):

```
// a: "Async and concurrency" / "Tasks, cancellation and thread pool behaviour." (sort 1)
// b: "Messaging workflows" / "Queues, retries and dead-lettering." (sort 2)
MatchConfident_returns_best_with_score_two_and_strict_lead:
  Assert.Equal("a", MatchConfident("Cancellation and thread pool tuning", [a, b])?.Key);   // a=3 (cancellation, thread, pool), b=0
MatchConfident_requires_score_two:
  Assert.Null(MatchConfident("Queues only", [a, b]));                                     // b=1
MatchConfident_returns_null_on_tie:
  // c: "Retry queues" / "Queues and retries." (sort 3); text "queues retries" -> b=2, c=2
  Assert.Null(MatchConfident("queues retries", [a, b, c]));
MatchConfident_returns_null_for_blank_text_or_no_options:
  Assert.Null(MatchConfident("   ", [a, b]));
  Assert.Null(MatchConfident("Cancellation and thread pool tuning", []));
Match_is_unchanged_for_single_overlap:
  Assert.Equal("b", Match("Queues only", [a, b])?.Key);
```

- [ ] **Step 2: See it fail.** Run `dotnet test tests/InterviewCoach.UnitTests -v:q --filter "FullyQualifiedName~PrepBriefCompetencyMatcherTests"`. Expected: FAIL (build error: `MatchConfident` does not exist).
- [ ] **Step 3: Implement** `MatchConfident` with the same `Tokens` rule and option text `$"{option.DisplayName} {option.Description}"` as `Match`. Return the top-scoring option only when its score is at least 2 and strictly greater than every other option's score. Return null for blank `text` or empty `options`. Do not change `Match`.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS. Commit `task 1: add confident competency matcher`.

### Task 2: Study links on the Prep Brief view

**Covers:** R2, R3, R8
**Risk:** high — changes the Prep Brief response contract and applies the confident-match rule.

**Files:**
- Modify: `src/InterviewCoach.Application/PrepBriefs/PrepBriefContracts.cs`
- Modify: `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefService.cs`
- Test: `tests/InterviewCoach.IntegrationTests/PrepBriefs/PrepBriefTests.cs`

**Interfaces:**
- Consumes: `PrepBriefCompetencyMatcher.MatchConfident` (Task 1); `ProgressProfileContext.LoadAsync(AppDbContext db, string key, CancellationToken)`
- Produces: `public sealed record PrepBriefStudyLinkView(string Section, int Index, string CompetencyKey, string CompetencyDisplayName);` and trailing `IReadOnlyList<PrepBriefStudyLinkView> StudyLinks` on `PrepBriefView`; JSON `studyLinks: [{ section, index, competencyKey, competencyDisplayName }]`.

- [ ] **Step 1: Write the failing tests.** Use `ai.Respond = _ => BriefModel() with { … }` and the existing create flow (`POST /api/v1/job-descriptions/{jobId}/prep-briefs` with `ProfileKey = "dotnet-backend-engineer"`).

`View_returns_confident_study_links_for_gaps_weak_requirements_and_actions`:

```
Requirements = [
  new PrepRequirementModel("Structured logging and distributed tracing", "required", "partial", "r", "i", "a"),
  new PrepRequirementModel("Structured logging and distributed tracing", "required", "strong", "r", "i", "a"),
],
Gaps = [
  new PrepGapModel("EF Core query translation and change tracking", "high", "w", "a"),
  new PrepGapModel("Containers knowledge", "low", "w", "a"),
],
StudyActions = ["Practise idempotent operations and caching invalidation."],

// on the 201 body and on GET /api/v1/prep-briefs/{id}:
links = body.studyLinks as (section, index, competencyKey, competencyDisplayName)
Assert.Equal(
  [("gap", 0, "dotnet.efcore-data-access", "EF Core data access"),
   ("requirement", 0, "dotnet.observability-operations", "Observability and operations"),
   ("study_action", 0, "dotnet.consistency-idempotency", "Consistency, idempotency and caching")],
  links);
// content.requirements, content.gaps and content.studyActions are unchanged (same text, same order).
```

`View_returns_empty_study_links_when_profile_is_not_active`: create a brief with the same model, then set the `dotnet-backend-engineer` `CareerProfiles.LifecycleStatus` to `"retired"` and `GET /api/v1/prep-briefs/{id}`. Expected: 200 and `studyLinks` is an empty array. Restore `LifecycleStatus = "active"` in a `finally` block, because the test collection shares the database.

`View_returns_empty_study_links_when_nothing_matches`: the default `BriefModel()` gives 201 with `studyLinks: []`.

In the existing `Recommended_coding_challenge_follows_profile_and_is_null_without_track` (its profile has `CurrentVersionNumber = null`), also assert that `studyLinks` is an empty array (no published version gives `[]`).

- [ ] **Step 2: See it fail.** Run `dotnet test tests/InterviewCoach.IntegrationTests -v:q --filter "FullyQualifiedName~PrepBriefTests"`. Expected: FAIL (`studyLinks` property not found).
- [ ] **Step 3: Implement.** Add the record and the trailing `StudyLinks` parameter. In `ViewAsync`, after `content` is deserialized: `var context = await ProgressProfileContext.LoadAsync(db, careerProfileKey, ct)`; when null, `StudyLinks = []`. Else load options (see Choices), and when there are none, `[]`. Else run `MatchConfident` on each gap `Title` (section `gap`), each requirement `Requirement` whose `Status` equals `gap` or `partial` with `StringComparison.OrdinalIgnoreCase` (section `requirement`), and each study action string (section `study_action`), adding `new PrepBriefStudyLinkView(section, index, option.Key, option.DisplayName)` for each non-null match. Pass the list as the last `new PrepBriefView(...)` argument. Do not touch `PrepBriefCodingPlan`, the input hash or stored content.
- [ ] **Step 4: See it pass.** Same command, then the full `dotnet test tests/InterviewCoach.IntegrationTests -v:q --filter "FullyQualifiedName~PrepBrief"`. Expected: PASS, existing Prep Brief tests green. Commit `task 2: add study links to prep brief view`.

### Task 3: Add one competency to the Learning Plan

**Covers:** R4
**Risk:** high — new external API endpoint that writes persisted user data (`learning_plan_items`).

**Files:**
- Modify: `src/InterviewCoach.Application/Progress/ProgressContracts.cs` (the `ProgressErrors` class, about line 164)
- Modify: `src/InterviewCoach.Infrastructure/Progress/LearningPlanService.cs`
- Modify: `src/InterviewCoach.Api/Endpoints/ProgressEndpoints.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Progress/LearningPlanTests.cs`

**Interfaces:**
- Produces: `public async Task<DocumentOutcome<LearningPlanView>> AddItemAsync(string? careerProfileKey, string? competencyKey, CancellationToken cancellationToken)`; route `POST /api/v1/learning-plan/items?careerProfileKey={key}&competencyKey={key}` returning 200 `LearningPlanView`.

- [ ] **Step 1: Write the failing tests** (use the file's `Dotnet` constant, `PostPlanAsync`, `AssertValidationAsync`, `AssertProblemAsync`):

```
Add_item_requires_auth_and_antiforgery:
  anonymous POST /api/v1/learning-plan/items?careerProfileKey={Dotnet}&competencyKey=dotnet.secure-coding -> 401
  signed in, no token -> 400, content type application/problem+json

Add_item_inserts_one_active_row_idempotently:
  first = PostPlanAsync(..., "/api/v1/learning-plan/items?careerProfileKey={Dotnet}&competencyKey=dotnet.secure-coding")
  item = first.items.Single(i => i.competencyKey == "dotnet.secure-coding")
  second = PostPlanAsync(same path with competencyKey=%20dotnet.secure-coding%20)   // trimmed
  Assert.Equal(item.id, second.items.Single(i => i.competencyKey == "dotnet.secure-coding").id)
  DB: exactly 1 learning_plan_items row for that user/profile/key, Status "active"

Add_item_leaves_completed_row_completed:
  add dotnet.secure-coding, complete it via POST /api/v1/learning-plan/items/{id}/complete?careerProfileKey={Dotnet}
  again = PostPlanAsync(add path)
  Assert.DoesNotContain(again.items, i => i.competencyKey == "dotnet.secure-coding")
  Assert.Equal(1, again.completedCount)
  DB row Status "completed", CompletedAt unchanged

Add_item_validates_profile_and_competency:
  competencyKey missing, "", "   ", "DOTNET.SECURE-CODING", "unknown.key", "ai.agent-patterns" (an `ai-engineer` key)
    -> AssertValidationAsync(response, "competencyKey", "Choose a competency from this career profile.")
  careerProfileKey missing -> AssertValidationAsync(response, "careerProfileKey", "Choose a career profile.")
  careerProfileKey=unknown-profile -> AssertProblemAsync(response, 404, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.")
  no learning_plan_items rows were written for this user

Add_item_does_not_touch_another_user:
  user A adds dotnet.secure-coding; user B (`ApiClient.SignedInAsync(host, email: "learning-plan-add-b@example.test")`) GET /api/v1/learning-plan?careerProfileKey={Dotnet} has no items
```

- [ ] **Step 2: See it fail.** Run `dotnet test tests/InterviewCoach.IntegrationTests -v:q --filter "FullyQualifiedName~LearningPlanTests"`. Expected: FAIL (404 or 405 on the new route).
- [ ] **Step 3: Implement.** `AddItemAsync`: `LoadProfileAsync` (return its failure); trim `competencyKey`; load the version's competency keys with the existing `LoadCompetenciesAsync(profile, cancellationToken)` (its rows have `CompetencyKey`) and require an ordinal match, else return `DocumentOutcome<LearningPlanView>.Invalid` on `competencyKey` with `ProgressErrors.LearningPlanCompetencyInvalid`. Run the same `INSERT … ON CONFLICT (user_id, career_profile_id, competency_key) DO NOTHING` SQL as `SyncAsync` with status `'active'` and the trimmed key. Return `Ok(await BuildViewAsync(profile, cancellationToken))`. Endpoint: `plan.MapPost("/items", AddLearningPlanItem).AddEndpointFilter<AntiforgerySetup.Filter>();` with handler `AddLearningPlanItem(string? careerProfileKey, string? competencyKey, LearningPlanService service, CancellationToken cancellationToken)` shaped like `SyncLearningPlan`. Map it before `/items/{id:guid}/complete`.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS. Commit `task 3: add learning plan item endpoint`.

### Task 4: Web types, parser and study links

**Covers:** R5, R6

**Files:**
- Modify: `web/src/lib/prep-briefs/types.ts`
- Create: `web/src/lib/prep-briefs/study-links.ts`
- Create: `web/src/lib/prep-briefs/study-links.test.ts`
- Modify: `web/src/components/prep-briefs/prep-brief-panel.tsx`
- Test: `web/src/components/prep-briefs/prep-brief-panel.test.tsx`

**Interfaces:**
- Consumes: `competencyHubHref`, `prepBankQuestionHref`, `glossaryCompetencyHref` from `@/lib/career-profiles/links`
- Produces: `export type PrepBriefStudyLink = { section: "gap" | "requirement" | "study_action"; index: number; competencyKey: string; competencyDisplayName: string }`; `studyLinks?: PrepBriefStudyLink[]` on `PrepBriefView`; `export function normalizeStudyLinks(brief: PrepBriefView): Map<string, PrepBriefStudyLink>` keyed `` `${section}:${index}` ``.

- [ ] **Step 1: Write the failing tests.**

`study-links.test.ts`:

```
const valid = { section: "gap", index: 0, competencyKey: "k1", competencyDisplayName: "Name 1" };
returns_empty_map_for_missing_or_non_array: studyLinks undefined, null, "x", {} -> size 0
keeps_valid_entries_keyed_by_section_and_index: [valid] -> get("gap:0") equals valid
drops_invalid_entries: unknown section "likely_question"; index 1.5; index -1; index 5 with 1 gap; competencyKey "  "; competencyKey 5; competencyDisplayName ""; missing competencyDisplayName; null entry -> size 0
first_valid_duplicate_wins_after_dropping_invalid:
  [{...valid, competencyKey: " "}, {...valid, competencyKey: "k2", competencyDisplayName: "Two"}, {...valid, competencyKey: "k3", competencyDisplayName: "Three"}]
  -> get("gap:0").competencyKey === "k2"
index_range_uses_matching_list: requirement index 0 with 1 requirement kept; study_action index 1 with 1 action dropped
```

`prep-brief-panel.test.tsx` (leave the `brief()` content as it is; set `studyLinks` per test):

```
renders_study_this_gap_links_for_linked_items:
  studyLinks: [{ section: "gap", index: 0, competencyKey: "dotnet.efcore-data-access", competencyDisplayName: "EF Core data access" }]
  within the gap item: text "Study this gap", "Linked competency: EF Core data access"
  getByRole("link", { name: "Open competency hub for EF Core data access" }) has href competencyHubHref(careerProfileKey, "dotnet.efcore-data-access")
  "Practice Prep Bank questions for EF Core data access" -> prepBankQuestionHref(...)
  "Browse glossary terms for EF Core data access" -> glossaryCompetencyHref(...)
  each link has class "min-h-11"
items_without_links_render_unchanged:
  studyLinks: [] -> queryByText("Study this gap") is null
malformed_study_links_are_ignored:
  studyLinks: [{ section: "gap", index: 9, competencyKey: "x", competencyDisplayName: "X" }] -> no "Study this gap"
```

- [ ] **Step 2: See it fail.** From `web/`: `npx vitest run src/lib/prep-briefs/study-links.test.ts src/components/prep-briefs/prep-brief-panel.test.tsx`. Expected: FAIL (module not found, then missing text).
- [ ] **Step 3: Implement.** Add the types and `normalizeStudyLinks` (R5 rules: non-array → empty; drop entries that are not objects, have an unknown section, a non-integer or negative index, an index not below the matching list length, or a `competencyKey` or `competencyDisplayName` that is not a string with non-blank trimmed text; then keep the first entry per key). In the panel, compute the map once per render from `brief`, and render a local `StudyLinkGroup` under the item text for each gap, requirement and study action whose `` `${section}:${index}` `` has a link (study-action list change: see Choices). The group: a `<div role="group" aria-label="Study this gap">` holding a `<p>` `Study this gap`, a `<p>` `Linked competency: {name}`, and three `Link`s with `className="tap-link inline-flex min-h-11 items-center font-medium text-primary hover:underline"`, visible text as in Global Constraints and `aria-label` with ` for {name}`.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS. Commit `task 4: render prep brief study links`.

### Task 5: Add to learning plan button

**Covers:** R7

**Files:**
- Modify: `web/src/components/prep-briefs/prep-brief-panel.tsx`
- Test: `web/src/components/prep-briefs/prep-brief-panel.test.tsx`

**Interfaces:**
- Consumes: `apiFetch` from `@/lib/api/client`, `userMessage` from `@/lib/api/errors`, `LearningPlanView` from `@/lib/progress/types`; `StudyLinkGroup` and the study-link map (Task 4).
- Produces: `type AddState = { status: "idle" | "busy" | "added" | "completed" | "error"; error?: string }` (local to the panel file).

- [ ] **Step 1: Write the failing tests.** Route `apiFetchMock` by URL: the existing brief GET returns the brief; `/api/v1/learning-plan/items?…` returns the test's value. Use a brief with a gap and a study action both linked to `dotnet.efcore-data-access` ("EF Core data access") and `careerProfileKey: "dotnet-backend-engineer"`.

```
makes_no_add_request_on_render:
  after load, no apiFetchMock call URL contains "/api/v1/learning-plan/items"
adds_on_click_with_busy_state_and_added_message:
  deferred promise; click getAllByRole("button", { name: "Add to learning plan (EF Core data access)" })[0]
  expect one call to "/api/v1/learning-plan/items?careerProfileKey=dotnet-backend-engineer&competencyKey=dotnet.efcore-data-access" with { method: "POST" }
  both buttons now named "Adding… (EF Core data access)" and disabled
  resolve { items: [{ competencyKey: "dotnet.efcore-data-access", … }] }
  getAllByRole("status") includes text "Added to your learning plan." in both groups
  getAllByRole("link", { name: "Open learning plan" })[0] has href "/progress?profile=dotnet-backend-engineer"
shows_completed_message_when_plan_has_no_item:
  resolve { items: [] } -> "This competency is already completed in your learning plan." in role="status" and the Open learning plan link
shows_error_and_re_enables:
  reject new ApiError(400, "Choose a competency from this career profile.", "VALIDATION_ERROR") -> role="alert" with that message; button enabled again named "Add to learning plan (EF Core data access)"
  reject new Error("x") -> role="alert" "Couldn't add to the learning plan. Try again."
resets_add_state_for_new_brief:
  after "Added…", load a brief with a different id (change the selected job or profile the same way the existing load tests do) -> no "Added to your learning plan." text
resets_add_state_after_regenerate:
  click add on brief-1, resolve -> "Added to your learning plan." shows
  click "Regenerate prep brief"; the POST returns id "brief-2" with the same studyLinks
    -> no "Added to your learning plan."; add buttons are enabled
  repeat with brief-1's add request still pending at regenerate, then resolve it -> same result
late_response_for_old_brief_is_ignored:
  click add on brief A (deferred A); load brief B (different id); click add on brief B (deferred B); resolve A -> B's buttons are still named "Adding… (EF Core data access)" and disabled, and no "Added to your learning plan." shows
resets_add_state_when_the_same_brief_reloads:
  after "Added…" on brief-1, switch Career Profile to brief B, then switch back so the GET returns brief-1 again -> no "Added to your learning plan." and the buttons are enabled
```

- [ ] **Step 2: See it fail.** `npx vitest run src/components/prep-briefs/prep-brief-panel.test.tsx`. Expected: FAIL (button not found).
- [ ] **Step 3: Implement.** In `StudyLinkGroup`, add `<Button type="button" variant="outline" size="sm" className="min-h-11 w-fit">` with visible `Add to learning plan` (or `Adding…` while busy) followed by `<span className="sr-only"> ({name})</span>`, `disabled` while that competency is busy (Step 1 checks both buttons of the same competency). On click: set busy, `await apiFetch<LearningPlanView>(`/api/v1/learning-plan/items?careerProfileKey=${encodeURIComponent(brief.careerProfileKey)}&competencyKey=${encodeURIComponent(competencyKey)}`, { method: "POST" })`, then `added` if `items.some((item) => item.competencyKey === competencyKey)` else `completed`; on error `{ status: "error", error: userMessage(caught, "Couldn't add to the learning plan. Try again.") }`. Render the status `<p role="status">` with the message and a `Link` `Open learning plan` to `` `/progress?profile=${encodeURIComponent(brief.careerProfileKey)}` `` for `added`/`completed`, and `<p role="alert">` for `error`. Store state per Choices.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS. Commit `task 5: add learning plan action to prep brief`.

### Task 6: Docs and gates

**Covers:** R9

**Files:**
- Modify: `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md`

- [ ] **Step 1:** `API_SPEC.md` Prep Brief section: in the `View:` bullet (about line 119) add `studyLinks: [{ section, index, competencyKey, competencyDisplayName }]` with the R2/R3 rules (sections `gap`/`requirement`/`study_action`, zero-based index into the matching content list, confident match = score ≥ 2 with a strict lead, current published profile version only, `[]` for an inactive profile, computed at read time, stored content and input hash unchanged).
- [ ] **Step 2:** `API_SPEC.md` progress routes table (about lines 283–285): add the row `| POST | `/learning-plan/items?careerProfileKey={key}&competencyKey={key}` | Add one current-profile competency to the learning plan as an active item (idempotent; completed rows stay completed) |`. In the learning-plan bullet (about line 313), add the validation (`competencyKey` trimmed, ordinal, 400 on `competencyKey` "Choose a competency from this career profile.") and that it returns the view.
- [ ] **Step 3:** `PRODUCT_SPEC.md`: add one paragraph after the Learning Plan paragraph (the one starting `Progress includes a persisted per-profile Learning Plan`) describing the Prep Brief `Study this gap` links, the confident-match rule, the `Add to learning plan` action and its two outcome messages, and that nothing changes mastery or Proficiency.
- [ ] **Step 4: Run the gates.** Repo root `dotnet test -v:q`; from `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`. Expected: all pass. Commit `task 6: document prep brief study paths`.
