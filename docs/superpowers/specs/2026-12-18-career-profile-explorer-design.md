# Career Profile Explorer and Learning Map

**Aligned-to:** _pending_

**Tier:** Full · **Status:** approved · **Branch:** phase-6-career-profile-learning (from main)

**Goal:** Help a signed-in user choose a Career Profile and study it effectively by surfacing the published profile's framework in-app: description, competencies with coverage weights and level expectations, linked skills with the user's current proficiency, rubric dimensions, and coding capability. Also replace the hardcoded Career Profile hints and coverage chips in interview setup with API-provided descriptions and a link to the explorer.

Product and domain context: `docs/CAREER_PROFILE_FRAMEWORK.md`, `docs/PRODUCT_SPEC.md` §7, `docs/API_SPEC.md` §4, `GLOSSARY.md`, `docs/DECISION_LOG.md` (D-080).

## 1. Requirements

**R1 - Route and navigation.** Add an authenticated server-rendered page at `web/src/app/(app)/career-profiles/page.tsx` reachable at `/career-profiles`, plus a `Career Profiles` primary navigation item placed after `Dashboard` and before `New Interview` (icon from the existing Lucide set). The page title is `Career Profiles`; the compact header short title is `Profiles`. `isCurrent` marks the item current for `/career-profiles` and nested paths. The page follows the existing app page conventions: read `x-pathname`, redirect `UnauthorizedError` to `/signin?returnUrl=${encodeURIComponent(path)}`, render `ConnectingShell` for `NotReadyError`, and rethrow other errors. Add `/career-profiles` to the e2e accessibility/responsive route lists where comparable routes are enumerated.

**R2 - Profile selection and default indicator.** The page accepts query parameters `profile` (profile key) and `level` (`junior` | `mid` | `senior` | `architect`). It loads `GET /api/v1/career-profiles` and `GET /api/v1/developer-profile`; a failure of `/developer-profile` is tolerated as `{ defaultCareerProfileKey: null, defaultTargetLevel: null }` so the page still renders. The selected profile is the `profile` key when it matches a listed profile, else the developer profile's `defaultCareerProfileKey` when it matches, else the first listed profile (API order). The selected level is the `level` query value when it is one of the four keys, else the developer profile's `defaultTargetLevel` when it is one of the four keys, else `mid`; the developer profile's `ai_assessed` value is not a selectable learning level and falls back to `mid`. When the profile list is empty, render the shared `EmptyState` (no active Career Profiles available). The profile picker renders every listed profile as a link to `/career-profiles?profile=${key}&level=${selectedLevel}` showing `displayName`, API `description`, and `currentVersion`, marks the selected profile with `aria-current="page"`, and shows a `Default` pill on the profile whose key equals `defaultCareerProfileKey`. Picking a profile preserves the selected level.

**R3 - Learning Map for the selected profile.** For the selected profile the page loads in parallel `GET /api/v1/career-profiles/{key}`, `GET /api/v1/career-profiles/{key}/competencies`, and `GET /api/v1/progress/skills?careerProfileKey={key}`. The detail and competencies calls are required and follow R1's error convention (`UnauthorizedError` redirect, `NotReadyError` connecting shell, other errors propagate); the progress-skills call is best-effort and any failure is treated as no progress data (skills still render without proficiency). The map renders:
- A header with `displayName`, API `description`, `currentVersion`, `rubricVersion`, `publishedAt` formatted with the existing Manila date formatter, a `Default` pill when applicable, and actions: `Start interview` linking to `/interviews/new?profile=${key}&level=${level}`, `View progress` linking to `/progress?profile=${key}`, and `Change default` linking to `/settings#developer-profile`.
- A target-level selector of four links (`Junior`, `Mid-level`, `Senior`, `Architect`) preserving the selected profile in the query string and marking the selected level with `aria-current="page"`.
- Rubric dimensions as a list showing each `displayName` and weight formatted as a percentage (e.g. `35%`, `5.5%`). When `rubricDimensions` is empty, render `No rubric dimensions are published for this profile.` instead of the list.
- A coding-capability section: `codingCapabilities` is the untyped JSON array from `/career-profiles/{key}`; each entry is read leniently as `{ language?: string; editorMode?: string; execution?: boolean }`. When the array is non-empty, render one row per entry with its `language` and `editorMode` (omitting blank fields) and a plain-language note `Verified test execution` when `execution === true`, otherwise `Static review only`. When the array is empty, the section is omitted; malformed non-object entries are skipped.
- Competencies grouped by `category` in the order returned by the API (stable first-seen category order, competency order preserved within each category). When `competencies` is empty, render `No competencies are published for this profile.` instead of category groups. Each category heading shows its combined coverage weight formatted as a percentage. Each competency shows `displayName`, formatted `coverageWeight`, `description`, the target-level expectation from `levelExpectations[selectedLevel]` (falling back to `No expectation published for this level.` when absent or blank), and its linked `skills` in API order. When a competency has no skills, render `No linked skills are published.` Each skill shows `displayName` and, when progress data is available, a proficiency label (`Beginner`, `Basic`, `Intermediate`, `Advanced`, `Expert`) or `Not yet assessed`, matched by joining the competency skill's `key` to the progress entry's `skillKey`; when progress data is missing entirely, skills render with no proficiency label. Percentages use one decimal only when needed (`0.055` → `5.5%`, `0.07` → `7%`).

**R4 - Interview setup uses API descriptions.** Extend the new-interview page's `CareerProfileOption` to include `description` and pass it to `NewInterviewForm` (component accepts `profiles: { key: string; displayName: string; description: string }[]`). Delete the hardcoded `profileHints` and `profileCoverage` maps. Each profile radio card renders the profile's API `description` instead of a hardcoded hint. In the session summary sidebar, replace the `Typical coverage` chips with an `Explore this Career Profile` link to `/career-profiles?profile=${careerProfileKey}` plus `&level=${targetLevel}` only when `targetLevel` is one of the four learning levels, shown whenever a profile is selected. Existing form behavior (draft restore, validation, submission, consent, status text) is unchanged.

**R5 - Tests, documentation and gates.** Web tests cover R1-R4: route nav order/title/short title/current match; page redirect/connecting/empty states; profile selection precedence (query, default, first) and invalid query fallback; level selection precedence (valid query, else developer default when one of the four keys, else `mid`; `ai_assessed` or invalid query falls through to the developer default before `mid`); profile picker links preserving level and default pill; all four level expectations and selector links; rubric percentages and empty-rubric state; coding capability presence/absence and execution vs static note; category grouping/order and category weight totals; empty-competencies and empty-skills states; weight formatting; skills in order with proficiency labels and `Not yet assessed` joined by skill `key`; progress-skills failure tolerated; start-interview/progress/settings links; interview setup renders API descriptions, explorer link with valid level only, and no hardcoded hint text. Update `new-interview-form` and app-shell tests for the changed props/nav. Documentation updates: `docs/PRODUCT_SPEC.md` notes the Career Profile explorer and learning map; `GLOSSARY.md` already contains the single `Learning Map` term added with this spec, so keep it once and do not duplicate it; `docs/DECISION_LOG.md` appends D-081; `docs/API_SPEC.md` needs no change because no endpoint changes. Full gates: `dotnet test`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.

## 2. Design

- New server page `/career-profiles` composes three existing authenticated APIs; no backend, schema, migration, AI prompt, consent or seed-content change.
- The profile picker is a list of links (server-rendered, no client state) so selection, sharing and back/forward work by URL. A small client-free page keeps complexity low and matches `/progress?profile=`.
- A presentational component `CareerProfileExplorer` receives the loaded profiles, selected profile detail, competencies, optional skills progress, selected level and default keys; the page performs fetching/redirect guards. Tests cover both page wiring (mocked `serverApiJson`) and rendering branches.
- Weight formatting helper lives beside the component and is unit-tested. Proficiency labels reuse the existing skill catalogue labels.
- Existing shared UI primitives (`PageHeader`, `Card`, `EmptyState`, `LinkButton`, `StatusPill`, `cn`) and Stagecraft tokens are used; no new dependency.

## 3. Decisions

- Use existing Career Profile and progress-skills APIs; no new endpoint or payload fields. (default)
- Do not expose hidden blueprint fields (`scenarioSeeds`, `questionTypeMix`, `anchors`, `evidenceRequirement`) in the API or UI. (default)
- The learning-level selector exposes only `junior`, `mid`, `senior`, `architect`; `ai_assessed` and invalid values fall back to the developer default when valid, else `mid`. (default)
- Progress-skills overlay is best-effort; failure renders skills without proficiency. (default)
- Profile selection falls back query → developer default → first; profile list order stays the API order (alphabetical display name). (default)
- Replace hardcoded `profileHints` and `profileCoverage` maps in interview setup with API descriptions and an explorer link. (default)
- Nav item sits between `Dashboard` and `New Interview`; page is a server component with no client state. (default)

## 4. Out of scope

- Backend/API/schema/migration or seed-content changes; new profile versions or new competencies.
- Side-by-side profile comparison, AI-generated study plans, diagnostic/pre-assessment, spaced repetition, or saved learning paths.
- Exposing scenario seeds, question-type mixes, rubric anchors or evidence requirements.
- Editing the default Career Profile on the explorer page (links to Settings instead).
- Changing Progress & Insights, Prep Briefs, Practice Drills, Coding Lab or interview prompts.
- Per-competency manual proficiency editing on this page (remains in Progress & Insights).

## 5. Verification approach

- Web unit/route tests described in R5; run `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`.
- Backend unaffected; run `dotnet test` once for the full-gate evidence.
- Manual/static check: page renders from API shapes matching `CareerProfileViews` and `CareerProfileCompetencies` records; inspect generated route in build output.
