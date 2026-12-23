# Prep Brief Gaps to Linked Study Paths and Learning Plan (R3-2)

**Tier:** Full · **Status:** approved · **Branch:** feat/r3-prep-brief-paths (from feat/learning-round-3)

**Goal:** A Prep Brief lists gaps, requirements and study actions as plain text. The learner cannot go from a gap to the app's study content. This change links each confidently matched gap, weak requirement and study action to a competency of the brief's Career Profile. Each link opens the Competency Hub (which holds the guided path), the filtered Prep Bank and the glossary. The learner can also add the matched competency to their Learning Plan with one explicit click. Items without a confident match stay plain text.

Product and domain context: `docs/HANDOFF_LEARNING_FEATURES_ROUND_3.md` §3 R3-2 and §4; `GLOSSARY.md` (`Prep Brief`, `Career Profile`, `Competency`, `Learning Plan`, `Competency Learning Hub`); `docs/API_SPEC.md` Prep Brief and learning-plan sections; `src/InterviewCoach.Infrastructure/PrepBriefs/PrepBriefService.cs`; `src/InterviewCoach.Infrastructure/Interviews/PrepBriefCompetencyMatcher.cs`; `src/InterviewCoach.Infrastructure/Progress/LearningPlanService.cs`.

**Risk (REQUIRES-HUMAN):** the confident-match rule (a business rule), and one additive API endpoint that writes to the existing `learning_plan_items` table. No migration, prompt, input-hash, AI or consent change.

**Ownership note:** besides the handoff's R3-2 files, this branch edits `LearningPlanService.cs`, `ProgressEndpoints.cs` and `docs/API_SPEC.md`. No other Wave 1 feature owns those files. R3-3 also edits `docs/API_SPEC.md`, and R3-3 and R3-4 (and possibly R3-1) also edit `docs/PRODUCT_SPEC.md`, each in a different section. The integrator resolves those shared docs once.

**Autonomy note:** The owner ran this work autonomously and pre-approved recommended answers. The orchestrator made every Decision below, so each one is tagged `(default)`.

## Terms

- **Study link:** a confident match between one Prep Brief item and one competency of the current published version of the brief's Career Profile.
- **Confident match:** the rule in R1.

## Requirements

**R1 — Confident matcher.**
- `PrepBriefCompetencyMatcher` must gain `MatchConfident(string text, IReadOnlyList<PrepBriefCompetencyOption> options)`.
- `MatchConfident` must score each option with the same token rule as `Match`: tokens of 4 or more letters or digits, lower case, without the stop words, counted against the option's `DisplayName` and `Description`.
- `MatchConfident` must return the best option only if its score is 2 or more and strictly greater than the second-best score. Otherwise it must return `null`.
- If `options` is empty or `text` is blank, `MatchConfident` must return `null`.
- The existing `Match` method must not change.

**R2 — View field.**
- `PrepBriefContracts.cs` must add `public sealed record PrepBriefStudyLinkView(string Section, int Index, string CompetencyKey, string CompetencyDisplayName);`.
- `PrepBriefView` must gain a trailing parameter `IReadOnlyList<PrepBriefStudyLinkView> StudyLinks`. Every `PrepBriefView` response must include `studyLinks`, as an empty array when nothing matches.
- `Section` must be one of `gap`, `requirement` or `study_action`. `Index` must be the zero-based position of the item in `content.gaps`, `content.requirements` or `content.studyActions`.
- The stored brief content, `PrepBriefContent` and the brief input hash must not change.

**R3 — Building study links.**
- `PrepBriefService.ViewAsync` must resolve the brief's Career Profile with `ProgressProfileContext.LoadAsync(db, profileKey, ct)`. That method returns only an active profile's current published version.
- `ViewAsync` must load the competencies of the version that `LoadAsync` returns.
- `ViewAsync` must run `MatchConfident` on these texts:
  - each gap: `Title`;
  - each requirement whose `Status` is `gap` or `partial` (case-insensitive): `Requirement`;
  - each study action: the action text.
- Requirements with any other status must get no study link.
- If `LoadAsync` returns `null` (unknown, retired or unpublished profile), or the version has no competencies, `ViewAsync` must return an empty `StudyLinks` list and must not fail.
- The study links must not affect `RecommendedCodingChallenges` or `RecommendedCodingChallengeKey`.

**R4 — Add one competency to the Learning Plan.**
- `ProgressEndpoints` must map `POST /api/v1/learning-plan/items` with query parameters `careerProfileKey` and `competencyKey`. The endpoint must require authorization and the antiforgery filter, as `POST /api/v1/learning-plan/sync` does.
- `LearningPlanService` must gain `AddItemAsync(string? careerProfileKey, string? competencyKey, CancellationToken)`.
- `AddItemAsync` must resolve the profile with the existing `LoadProfileAsync` and return the same failures for an unknown profile.
- `AddItemAsync` must trim `competencyKey` and compare it with the version's competency keys ordinally (case-sensitive).
- If `competencyKey` is blank, or is not a competency of the profile's current published version, `AddItemAsync` must return a validation failure (HTTP 400) on field `competencyKey` with the message `Choose a competency from this career profile.`
- `AddItemAsync` must insert one row with the same `INSERT … ON CONFLICT (user_id, career_profile_id, competency_key) DO NOTHING` statement that `SyncAsync` uses, with status `active`.
- If a row for that competency already exists, with any status, `AddItemAsync` must leave it unchanged.
- `AddItemAsync` must return the full `LearningPlanView` from `BuildViewAsync`.
- `AddItemAsync` must not change mastery, Proficiency, review completions or any other plan row.

**R5 — Web types.**
- `web/src/lib/prep-briefs/types.ts` must add `PrepBriefStudyLink = { section: "gap" | "requirement" | "study_action"; index: number; competencyKey: string; competencyDisplayName: string }`.
- `PrepBriefView` must gain `studyLinks?: PrepBriefStudyLink[]`. The panel must treat a missing or malformed value as an empty list. It must ignore an entry with an unknown section, a non-integer index, an index outside the matching list, or a blank key or name.
- If two valid entries have the same section and index, the panel must use the first valid one. The panel must drop invalid entries before this rule.

**R6 — Panel links.**
- In `web/src/components/prep-briefs/prep-brief-panel.tsx`, each gap, requirement row and study action with a valid study link must show a `Study this gap` group under the item text.
- The group must show the text `Linked competency: {competencyDisplayName}` and these links, built with the helpers in `web/src/lib/career-profiles/links.ts`:
  - `Open competency hub` with `competencyHubHref(profileKey, competencyKey)`;
  - `Practice Prep Bank questions` with `prepBankQuestionHref(profileKey, competencyKey)`;
  - `Browse glossary terms` with `glossaryCompetencyHref(profileKey, competencyKey)`.
- `profileKey` must be the brief's `careerProfileKey`.
- The links must have exactly these accessible names: `Open competency hub for {competencyDisplayName}`, `Practice Prep Bank questions for {competencyDisplayName}` and `Browse glossary terms for {competencyDisplayName}`.
- Each link must be at least 44 px tall (the existing `tap-link` and `min-h-11` pattern).
- Items without a valid study link must render exactly as today.

**R7 — Add to Learning Plan action.**
- Each `Study this gap` group must show an `Add to learning plan` button. After the visible text, the button must contain a visually hidden span ` ({competencyDisplayName})`, so the accessible name keeps the visible text first.
- The accessible name must be exactly `Add to learning plan ({competencyDisplayName})` when idle and `Adding… ({competencyDisplayName})` while the request runs.
- The add state must be keyed by `competencyKey`. All groups for the same competency must show the same state and result.
- The add state must reset when `brief.id` changes.
- The button must call `POST /api/v1/learning-plan/items?careerProfileKey={key}&competencyKey={key}` once per click through `apiFetch`, which adds the antiforgery header.
- While the request runs, the button must be disabled and show `Adding…`.
- If the returned plan has an item with this `competencyKey`, the group must show `Added to your learning plan.` in a `role="status"` element and a link `Open learning plan` to `/progress?profile={careerProfileKey}`.
- If the returned plan has no item with this `competencyKey`, the group must show `This competency is already completed in your learning plan.` in a `role="status"` element and the same link.
- If the request fails, the group must show the `userMessage` error with fallback `Couldn't add to the learning plan. Try again.` in a `role="alert"` element, and the button must become enabled again.
- The panel must never call this endpoint without a click.

**R8 — No other behaviour changes.**
- Prep Brief generation, caching, the input hash, regeneration through the nested GET, coding recommendations and likely-question practice must work as before.
- Briefs generated before this change must render. Their study links are computed when the view is read.

**R9 — Docs.**
- `docs/API_SPEC.md` must document `studyLinks` on the Prep Brief view and the new `POST /api/v1/learning-plan/items` endpoint.
- `docs/PRODUCT_SPEC.md` must describe the study links, the confident-match rule and the Add to learning plan action.
- The worker must not edit `docs/DECISION_LOG.md`, `GLOSSARY.md` or the handoff. The integrator adds those entries.

## Decisions

- Deterministic matching in the view layer; no prompt change. Reason: the handoff recommends this MVP; it needs no AI call, no consent review and no regeneration of existing briefs. (default)
- Confident match means a score of 2 or more and a strict lead over the runner-up. Reason: one shared word is often noise, and a tie means the item fits two competencies equally. (default)
- Match gap titles and requirement text only, not the longer `Why` or `Action` text. Reason: short text gives fewer false links. (default)
- Match against the current published profile version. Reason: links must open live Hub, Prep Bank and glossary pages. (default)
- Store links in a separate `studyLinks` list keyed by section and index. Reason: stored brief content and `PrepBriefContent` stay unchanged. (default)
- Add a single-competency endpoint instead of reusing `sync`. Reason: `sync` saves the top-ranked suggestions, not the competency the learner chose. The new endpoint reuses the same idempotent insert. (default)
- Leave an existing completed row unchanged. Reason: reactivating would change plan history; the learner sees an honest message. (default)
- Link to the Competency Hub for the guided path instead of a separate guided-path link. Reason: the guided path renders inside the Hub. (default)
- No mastery or review-timing display in the brief. Reason: the handoff makes it optional; the Hub already shows it. (default)
- No Coding Lab link in the group. Reason: the brief already shows coding recommendations. (default)
- Wave 1 workers do not edit `DECISION_LOG.md` or `GLOSSARY.md`. Reason: parallel branches would conflict on entry numbers. (default)

## Out of scope

- A prompt bump or AI-produced competency keys (`prep-brief-7`).
- Reactivating a completed learning plan item.
- Mastery or review timing inside the Prep Brief panel.
- Links for likely questions.

## Implementation notes

Tasks in order (each a commit with its tests):

1. **Matcher (R1).** `PrepBriefCompetencyMatcher.cs`; unit tests: score 2 with a strict lead matches; score 1 returns `null`; a tie returns `null`; blank text and empty options return `null`; `Match` results unchanged.
2. **View study links (R2, R3, R8).** `PrepBriefContracts.cs`, `PrepBriefService.cs`; integration tests: gap, partial requirement and study action get links; `strong` requirement gets none; brief on a retired profile gets `[]`; unmatched items get none; missing published version gives `[]`; existing Prep Brief tests stay green.
3. **Add-item endpoint (R4).** `LearningPlanService.cs`, `ProgressEndpoints.cs`; integration tests: adds one active row; second call is idempotent; completed row stays completed; unknown competency gives 400; unknown profile gives the existing failure; missing antiforgery is rejected; another user's plan is unaffected.
4. **Web types and links (R5, R6).** `types.ts`, `prep-brief-panel.tsx`; Vitest: links and accessible names; malformed `studyLinks` ignored; items without links unchanged.
5. **Add to learning plan (R7).** `prep-brief-panel.tsx`; Vitest: no request on render; one request per click; `Adding…` state; added message in `role="status"`; already-completed message; error and retry; two groups for one competency share the result; state resets for a new brief id.
6. **Docs (R9)** and the full gates.
