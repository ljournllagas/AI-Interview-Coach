# Actionable Learning Map and Practice Links

**Aligned-to:** _pending_

**Tier:** Full · **Status:** approved · **Branch:** phase-6-career-profile-learning (from main)

**Goal:** Turn the Career Profile Learning Map from a static reference into a study aid: show bounded skill evidence details, a deterministic suggested learning order driven by coverage weight and current Proficiency, and profile-filtered verified Coding Lab challenges; also remove the misleading `.NET roles`-only coding note from interview setup.

Product and domain context: `docs/CAREER_PROFILE_FRAMEWORK.md`, `docs/PRODUCT_SPEC.md` §7-8, `GLOSSARY.md` (`Learning Map`, `Proficiency`, `Coding Lab`), `docs/DECISION_LOG.md` (D-049 no readiness score, D-072/D-074 Coding Lab, D-081 explorer).

## 1. Requirements

**R1 - Suggested learning order.** Extend `CareerProfileExplorer` to derive a deterministic suggested learning order from `skillsProgress` and the selected profile's competencies. Proficiency ranks are `beginner=1`, `basic=2`, `intermediate=3`, `advanced=4`, `expert=5`; missing/unknown proficiency ranks `0` (unassessed). For each competency with at least one linked skill, average gap = sum of `(5 - rank) / 5` across its linked skills divided by the linked skill count; `priority = Math.round(coverageWeight * averageGap * 1_000_000) / 1_000_000` (rounded to six decimals so mathematically equal priorities compare equal). Competencies with no linked skills have priority `0`. Rank competencies with `priority > 0` by priority descending, then coverageWeight descending, then API order ascending; show the top 3 in a `Suggested learning order` card rendered inside the `Competencies` section immediately after the `Learning Map` heading and before the category groups. The card always renders; when no competency has `priority > 0`, it shows `No learning priorities identified from the current skill profile.` Each item shows the competency `displayName`, its `category`, coverage weight (`formatWeight(coverageWeight)`), and `{assessedCount} of {skillCount} linked skills assessed` where `assessedCount` counts linked skills whose progress entry has a known proficiency label (beginner/basic/intermediate/advanced/expert). `skillsProgress === null` is treated as every linked skill unassessed (rank 0, `assessedCount` 0, average gap 1, `priority = coverageWeight`), so the order is coverage weight descending then API order; this is distinct from R2's suppression of skill-row labels. The card must not use readiness/score language.

**R2 - Skill evidence details.** For each linked skill row, when `skillsProgress` is present and the skill key matches a progress entry (`skill.skillKey`), show the proficiency label (`Beginner`, `Basic`, `Intermediate`, `Advanced`, `Expert` or `Not yet assessed` for missing/unknown) plus, for a matched entry, `Evidence: {evidenceCount}`, `Confidence: {Low|Medium|High}` only when `confidence` is exactly `low`, `medium` or `high` (omit for null or any other value), and `Last assessed {formatManilaDate(lastAssessedAt)}` when `lastAssessedAt` is non-null. When the progress entry is absent for a key, show only `Not yet assessed` for that skill. When `skillsProgress` is null, show skill names with none of those labels/details. Existing behavior and copy for rubric, coding capability, competency descriptions/expectations and empty states remain unchanged.

**R3 - Profile-filtered Coding Lab practice.** The `/career-profiles` page issues the detail, competencies, `/api/v1/progress/skills?careerProfileKey=...` (failure → `null`) and `/api/v1/coding-challenges` (failure → `[]`) calls in one parallel batch, then passes the challenge array to `CareerProfileExplorer` as `codingChallenges` (required prop `codingChallenges: CodingChallenge[]` from `@/lib/coding/types`). The explorer filters challenges where `challenge.careerProfileKey === selectedProfile.key` preserving API order and renders a `Hands-on practice` card inside the `Scoring and practice` aside after the coding-capability card. The card always renders: when filtered challenges exist, list each with `title`, language label (`C#` for `csharp`, `Python` for `python`, else the raw language), difficulty label (`Easy` for `easy`, `Medium` for `medium`, else the raw difficulty) and a link with accessible name `Practice: {title}` and href `/coding?challenge=${encodeURIComponent(challenge.key)}#challenge-${challenge.key}`; when none match, render `No Coding Lab challenges are published for this profile yet.` The existing coding-capability card remains unchanged (it reflects interview static-review capability only, not Coding Lab availability).

**R4 - Accurate interview-setup coding note.** Replace the hardcoded `.NET roles` note in `NewInterviewForm` (`Text interviews for .NET roles can include a C# coding exercise with static review...`) with accurate profile-neutral copy: `Text interviews can include a code exercise with static review only where the Career Profile declares a coding capability. Voice interviews stay conversation-only.` Do not add profile-capability fetching or change other setup behavior.

**R5 - Tests, documentation and gates.** Web tests cover R1-R4: priority ranking (including unassessed, partial, expert, no-skills, rounded tie preservation, top-3 cap, null progress), no-priority empty copy, skill evidence details (evidence count, confidence only for known lowercase values, Manila date, absent entry, null progress, unknown values), profile-filtered coding challenges (correct profile only, order preserved, language/difficulty labels, exact href including `#challenge-` fragment/name, empty list, fallback labels), page coding-challenges fetch success/failure, setup note copy, and preservation of existing explorer/setup tests. The Suggested learning order card uses `CardTitle` (`h2`, matching other cards) and non-heading item labels so existing `getAllByRole("heading", { level: 3 })`/`level: 4` assertions remain unchanged. Existing `renderExplorer` helper in `career-profile-explorer.test.tsx` supplies `codingChallenges: []` by default; existing `setupApi` in `career-profiles-page.test.tsx` is updated to route `/api/v1/coding-challenges` to fixture challenges (one matching .NET, one matching AI) so current page tests keep passing, plus new cases for profile-filtered challenge rendering and fetch failure tolerance. Update `docs/PRODUCT_SPEC.md` §7 explorer paragraph, update the existing single `Learning Map` definition in `GLOSSARY.md` to include suggested learning order and Coding Lab practice links (no new term), and append `docs/DECISION_LOG.md` D-082; `docs/API_SPEC.md` unchanged (no API change). Full gates: `dotnet test`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.

## 2. Design

- Extend the existing presentational `CareerProfileExplorer` with pure helper functions exported for direct tests: `proficiencyRank(value: string | null | undefined): number`, `learningPriorities(competencyViews: CompetencyView[], skillsProgress: SkillsProgressView | null): LearningPriority[]` returning only entries with `priority > 0` as `{ competencyKey, displayName, category, coverageWeight, assessedCount, skillCount, priority }[]` in ranked order (callers slice top 3; zero-priority/no-skills competencies are excluded), `languageLabel(value: string): string`, `difficultyLabel(value: string): string`. No new client state; all derivations are deterministic and render server-side.
- The page's coding-challenges fetch matches the best-effort parallel pattern, falling back to `[]`; a failed call renders the empty-challenges message without failing the page.
- Skill evidence uses existing `SkillsProgressView` fields (`proficiency`, `evidenceCount`, `confidence`, `lastAssessedAt`) and existing `formatManilaDate`; no API payload or backend change.
- Coding challenge links reuse the existing Coding Lab `?challenge=` focus parameter (D-074) and the `#challenge-` fragment used by Prep Brief links (`prep-brief-panel.tsx:555`, D-075), plus the existing `CodingChallenge` web type.

## 3. Decisions

- Proficiency rank maps Beginner..Expert to 1..5 and unassessed/unknown to 0; priority = coverageWeight × average gap across linked skills; top 3 only. (default)
- Suggested order is shown as a separate card, not by reordering category groups, so the framework order stays stable. (default)
- Coding Lab challenges are filtered client-side from the existing `/api/v1/coding-challenges` response and joined to Coding Lab via `?challenge=`; no challenge catalogue API change. (default)
- The coding-capability card continues to show only published interview coding capabilities; verified Coding Lab challenges live in their own `Hands-on practice` card. (default)
- Progress-skills and coding-challenges fetches are both best-effort; required detail/competencies stay per D-081. (default)
- Replace the setup coding note with profile-neutral copy rather than fetching profile capabilities into the setup form. (default)

## 4. Out of scope

- Backend/API/schema/migration/seed-content/prompt/consent changes.
- New Coding Lab challenges or Prep Brief coding-plan rules for profiles without them.
- Exposing scenario seeds, question-type mixes, rubric anchors or evidence requirements.
- AI-generated study plans, readiness scores, spaced repetition or saved learning paths.
- Changing `Progress & Insights`, Prep Briefs, Practice Drills or interview behavior beyond the setup note copy.
- Per-skill manual proficiency editing on the explorer page.

## 5. Verification approach

- Unit/component tests in `web/src/components/career-profiles/career-profile-explorer.test.tsx` for helpers and rendered order/skill details/practice card.
- Page tests in `web/src/app/(app)/career-profiles/career-profiles-page.test.tsx` for coding-challenges fetch and failure tolerance; setup test in `new-interview-form.test.tsx` for the new note.
- Commands: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build` from `web/`; `dotnet test` from root. Manual check of generated route and docs diff.
