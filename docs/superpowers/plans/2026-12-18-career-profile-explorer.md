# Career Profile Explorer and Learning Map Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Surface each published Career Profile's full framework in a new `/career-profiles` explorer (profile picker, competencies grouped by category with coverage weights and level expectations, linked skills with current proficiency, rubric dimensions, coding capability) and replace hardcoded interview-setup profile hints/coverage chips with API descriptions and a link to the explorer.

**Architecture:** Frontend-only. A server page fetches existing Career Profile and progress-skills APIs, enforces profile/level query precedence and page error conventions, and renders a pure presentational `CareerProfileExplorer` component. Interview setup consumes the API `description` and links to the explorer. No backend, schema, migration, prompt, consent or seed-content change.

**Tech Stack:** Next.js App Router, TypeScript, React, Tailwind/Stagecraft tokens, Vitest + React Testing Library, Playwright e2e lists.

**Spec:** `docs/superpowers/specs/2026-12-18-career-profile-explorer-design.md`
**Branch:** phase-6-career-profile-learning (from main) - final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(career-profile-explorer): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with full "Rulings I made" list in commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- No AI attribution/tool names in commits/code/comments; no workflow/plan/AC references in code/comments/test names; imperative commit subjects <=72 chars; never push/deploy. Commands from `web/`: `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; repo root: `dotnet test` (no `--nologo` for xUnit v3).
- Frontend-only (R1-R5): no backend/API/schema/migration/seed-content/prompt/consent change; use existing authenticated endpoints `GET /api/v1/career-profiles`, `GET /api/v1/career-profiles/{key}`, `GET /api/v1/career-profiles/{key}/competencies`, `GET /api/v1/progress/skills?careerProfileKey={key}`, `GET /api/v1/developer-profile`. Never render hidden blueprint fields (`scenarioSeeds`, `questionTypeMix`, `anchors`, `evidenceRequirement`).
- Query precedence (R2): selected profile = `profile` query key when it matches a listed profile, else `developer-profile.defaultCareerProfileKey` when it matches, else first listed profile (API order; alphabetical displayName). Selected learning level = `level` query when it is one of `junior|mid|senior|architect`, else `developer-profile.defaultTargetLevel` when it is one of those four, else `mid`; `ai_assessed` and invalid values fall through to the developer default before `mid`. A failed `/api/v1/developer-profile` call is tolerated as `{ defaultCareerProfileKey: null, defaultTargetLevel: null }`.
- Fetch/error convention (R1, R3): page reads `x-pathname` (default `/career-profiles`); `UnauthorizedError` redirects to `/signin?returnUrl=${encodeURIComponent(path)}`; `NotReadyError` renders `ConnectingShell`; other errors rethrow. List, selected-profile detail and competencies calls are required and follow that convention; only `/progress/skills?careerProfileKey={key}` is best-effort with any failure treated as `null` (no proficiency labels). Empty profile list renders the shared `EmptyState` and makes no detail/competencies calls.
- Explorer rendering (R2, R3, R5): profile picker links to `/career-profiles?profile=${encodeURIComponent(key)}&level=${selectedLevel}` showing `displayName`, API `description`, `currentVersion`; selected profile has `aria-current="page"`; `Default` `StatusPill`/badge when key equals `defaultCareerProfileKey`. Header shows `displayName`, API `description`, version `{currentVersion}`, rubric version `{rubricVersion}`, `publishedAt` via `formatManilaDate`, actions `Start interview` → `/interviews/new?profile=${encodeURIComponent(key)}&level=${selectedLevel}`, `View progress` → `/progress?profile=${encodeURIComponent(key)}`, `Change default` → `/settings#developer-profile`. Level selector links `Junior`/`Mid-level`/`Senior`/`Architect` → `/career-profiles?profile=${encodeURIComponent(key)}&level=${value}` preserving profile, selected level `aria-current="page"`. Exact copy strings: `No competencies are published for this profile.`, `No rubric dimensions are published for this profile.`, `No linked skills are published.`, `No expectation published for this level.`, `Not yet assessed`, `Verified test execution`, `Static review only`. Proficiency labels: `Beginner`, `Basic`, `Intermediate`, `Advanced`, `Expert` (title-cased; unknown/null -> `Not yet assessed`). Rubric rows show `displayName` and `formatWeight(weight)`. Competencies grouped by first-seen `category` order, preserving API competency order; category heading shows `formatWeight(sum of coverageWeight in category)`.
- Weight formatting helper `formatWeight(weight: number): string`: `const percent = Math.round(weight * 1000) / 10; return Number.isInteger(percent) ? `${percent}%` : `${percent.toFixed(1)}%`;` so `0.07` → `7%`, `0.055` → `5.5%`, `0.25` → `25%`, `0.35` → `35%`.
- Type field mapping (R3): API `CareerProfileDetail.codingCapabilities` is untyped JSON; expose as `unknown` and read entries leniently as `{ language?: unknown; editorMode?: unknown; execution?: unknown }`. Skip `null`/non-object entries and arrays with no valid object entries; render trimmed string `language`/`editorMode` when non-blank (omit blank fields); note is `Verified test execution` only when `execution === true`, otherwise `Static review only`; omit the section when no entries render. Competency skills shape is `{ key, displayName, category }`; join competency skill `key` to `SkillsProgressView.skills[].skillKey`; when `skillsProgress` is null render skill names with no proficiency label; when present and no matching entry render `Not yet assessed`.
- Navigation (R1): add `{ href: "/career-profiles", label: "Career Profiles", icon: Layers, match: (pathname) => pathname.startsWith("/career-profiles") }` immediately after `Dashboard` and before `New Interview` in `web/src/components/app-shell/nav.ts`; `pageTitles` entry `{ match: (pathname) => pathname.startsWith("/career-profiles"), title: "Career Profiles" }`; `pageShortTitle("/career-profiles")` returns `"Profiles"`.
- Interview setup (R4): `NewInterviewPage`'s local `CareerProfileOption` gains `description: string`; `NewInterviewForm` prop type is `profiles: { key: string; displayName: string; description: string }[]`; delete `profileHints` and `profileCoverage`; each radio card renders `profile.description`; show link `Explore this Career Profile` in the summary sidebar whenever `careerProfileKey !== ""` with href `/career-profiles?profile=${encodeURIComponent(careerProfileKey)}` plus `&level=${encodeURIComponent(targetLevel)}` only when `targetLevel` is one of the four learning levels; no `Typical coverage` heading remains; existing draft/validation/submission/consent/status behavior unchanged.
- Docs (R5): update `docs/PRODUCT_SPEC.md` §7 to describe the Career Profile explorer/learning map; append `D-081` row to `docs/DECISION_LOG.md`; `GLOSSARY.md` already contains exactly one `Learning Map` entry (keep it single; do not edit other terms); no `docs/API_SPEC.md` change.

## Review Focus

1. Profile and level precedence, including `ai_assessed`/invalid levels and failed developer-profile fetch.
2. Required-vs-best-effort fetch error handling and all empty-state copy.
3. Explorer rendering: category grouping/weight totals, level expectation fallback, skill `key`→`skillKey` join, coding capability `execution === true`, exact copy.
4. Interview setup API descriptions and explorer link level filtering.
5. Nav order/title/current matching, e2e route lists, single `Learning Map` glossary entry.

---

### Task 1: Career profile types, weight helper and presentational explorer

**Covers:** R2, R3, R5

**Files:**
- Create: `web/src/lib/career-profiles/types.ts`
- Create: `web/src/components/career-profiles/career-profile-explorer.tsx`
- Test: `web/src/components/career-profiles/career-profile-explorer.test.tsx`

**Interfaces:**
- `types.ts` exports `LearningLevel = "junior" | "mid" | "senior" | "architect"`, `learningLevels: readonly { value: LearningLevel; label: string }[]` (`Junior`, `Mid-level`, `Senior`, `Architect`), `isLearningLevel(value: unknown): value is LearningLevel`, `CareerProfileSummary { key; displayName; description; currentVersion }`, `CodingCapability { language?: unknown; editorMode?: unknown; staticReview?: unknown; execution?: unknown }` (lenient shape matching Global Constraints; the renderer must narrow `typeof value === "string"` and `value === true` and skip malformed entries — never cast `detail.codingCapabilities` to a well-formed array), `CareerProfileDetail { key; displayName; description; currentVersion; publishedAt; codingCapabilities; rubricVersion }` with `codingCapabilities: unknown`, `CompetencySkillView { key; displayName; category }`, `CompetencyView { key; category; displayName; description; coverageWeight; levelExpectations: Record<string, string | null | undefined>; skills: CompetencySkillView[] }`, `RubricDimensionView { key; displayName; weight }`, `CareerProfileCompetencies { key; version; rubricVersion; competencies; rubricDimensions }`.
- `career-profile-explorer.tsx` exports `formatWeight(weight: number): string` and `CareerProfileExplorer({ profiles, defaultProfileKey, selectedProfile, detail, competencies, skillsProgress, selectedLevel }: { profiles: CareerProfileSummary[]; defaultProfileKey: string | null; selectedProfile: CareerProfileSummary; detail: CareerProfileDetail; competencies: CareerProfileCompetencies; skillsProgress: SkillsProgressView | null; selectedLevel: LearningLevel })` returning the picker + Learning Map JSX per Global Constraints. Imports include at minimum `SkillsProgressView` from `@/lib/progress/types`, `formatManilaDate` from `@/lib/dates`, `StatusPill` from `@/components/ui/status-pill`, `Link` from `next/link`, `cn` if needed; this list is a floor, not exhaustive — use the shared primitives named in the spec Design (`PageHeader` only if appropriate but page owns it, `Card`/`CardContent`/`CardHeader`/`CardTitle`, `LinkButton`, `EmptyState` page-owned) so the explorer matches the app's Stagecraft surfaces rather than hand-rolled cards or plain action links. Renders no `PageHeader`/`EmptyState` (page owns those).
- Tests use jsdom, `@testing-library/react` (`render`, `screen`, `within`, `cleanup`), `vi.mock` not needed (Link renders normally in jsdom). Fixtures for two profiles, detail, competencies with 2 categories (category order `Alpha` then `Beta`, weights summing to e.g. `0.07` + `0.055` = `12.5%`), rubric dimensions, `skillsProgress`.

- [ ] **Step 1: Write failing tests** in `career-profile-explorer.test.tsx`:
  - `formatWeight` cases: `0.07`→`7%`, `0.055`→`5.5%`, `0.25`→`25%`, `0.35`→`35%`, `0`→`0%`.
  - `renders_profile_picker_with_descriptions_and_preserves_level`: every profile `displayName`, API `description`, `currentVersion`, link href includes `profile=` and `level=selectedLevel`, selected profile link has `aria-current="page"`, `Default` pill only on default profile.
  - `renders_header_actions_and_level_selector`: header description, version/rubric text, formatted `publishedAt`, `Start interview` href `/interviews/new?profile=...&level=...`, `View progress` href `/progress?profile=...`, `Change default` href `/settings#developer-profile`; four level links preserve selected profile and mark selected level `aria-current="page"`.
  - `renders_rubric_dimensions_with_formatted_weights` and `renders_empty_rubric_message` (`No rubric dimensions are published for this profile.`).
  - `renders_coding_capabilities_with_execution_note`: mixed entries including `execution: true` → `Verified test execution`, `execution: false` → `Static review only`, blank fields omitted, non-object/null entries skipped; `renders_no_coding_section_when_empty`.
  - `groups_competencies_by_category_with_category_totals_and_selected_expectation`: category headings order `Alpha`, `Beta`; category weight text `12.5%`; competency order preserved; selected level expectation rendered; missing/blank expectation renders `No expectation published for this level.`; competency description and `formatWeight(coverageWeight)` shown.
  - `renders_each_level_expectation`: loop over `junior`, `mid`, `senior`, `architect`, render the explorer with `selectedLevel={level}` and assert the competency fixture's distinct `levelExpectations[level]` text is visible.
  - `joins_skills_to_progress_by_key_and_shows_not_assessed`: skill label matches `skillKey` (not displayName) to show `Intermediate` etc.; unknown skill → `Not yet assessed`; `skillsProgress={null}` renders skill names with no `Not yet assessed`/proficiency text; competency with empty skills renders `No linked skills are published.`
  - `renders_empty_competencies_message` (`No competencies are published for this profile.`).
- [ ] **Step 2: Implement** `types.ts` and `career-profile-explorer.tsx` per Global Constraints; keep components small (profile picker section, rubric list, coding section, category/competency cards) and use existing Stagecraft token classes (`rounded-panel`, `border-border`, `bg-surface`, `text-text-primary`, etc.) and semantic headings.
- [ ] **Step 3: Run** `npx vitest run src/components/career-profiles/career-profile-explorer.test.tsx` from `web/`; fix until green.
- [ ] **Step 4: Commit:** `git add web/src/lib/career-profiles web/src/components/career-profiles && git commit -m "feat(career-profiles): add learning map explorer component"`.

---

### Task 2: `/career-profiles` page, navigation and e2e route lists

**Covers:** R1, R2, R3, R5

**Files:**
- Create: `web/src/app/(app)/career-profiles/page.tsx`
- Test: `web/src/app/(app)/career-profiles/career-profiles-page.test.tsx`
- Modify: `web/src/components/app-shell/nav.ts`
- Modify: `web/src/components/app-shell/app-shell.test.tsx`
- Modify: `web/e2e/accessibility-responsive.spec.ts` (add `"/career-profiles"` to `appRoutes`)
- Modify: `web/e2e/ui-audit.spec.ts` (add `["career-profiles", "/career-profiles"]` to `routes`)

**Interfaces:**
- `page.tsx` default-exports async server component `CareerProfilesPage(props?: { searchParams?: Promise<{ profile?: string | string[]; level?: string | string[] }> })` (same searchParams shape as `progress/page.tsx`). Imports career-profile types (including `CareerProfileSummary`) from `@/lib/career-profiles/types` (not the identically shaped `CareerProfileSummary` in `@/lib/progress/types`), and `SkillsProgressView` from `@/lib/progress/types`. Reads `headers()` `x-pathname` default `/career-profiles`; normalizes `profile`/`level` query only when string.
- Page loads `serverApiJson<CareerProfileSummary[]>("/api/v1/career-profiles")`, `serverApiJson<{ defaultCareerProfileKey: string | null; defaultTargetLevel: string | null }>("/api/v1/developer-profile").catch(() => ({ defaultCareerProfileKey: null, defaultTargetLevel: null }))`; resolves selected profile/level per Global Constraints. Empty profiles -> `<PageHeader title="Career Profiles" description="Choose a Career Profile and see what it covers, how it is scored and what to learn next." />` + `<EmptyState ... title="No active career profiles" description="No active Career Profiles are available right now. A learning map appears once a Career Profile is published." />` using an existing Lucide icon imported from `lucide-react`. Otherwise fetch in parallel `serverApiJson<CareerProfileDetail>(`/api/v1/career-profiles/${encodeURIComponent(selected.key)}`)`, `serverApiJson<CareerProfileCompetencies>(`/api/v1/career-profiles/${encodeURIComponent(selected.key)}/competencies`)`, `serverApiJson<SkillsProgressView>(`/api/v1/progress/skills?careerProfileKey=${encodeURIComponent(selected.key)}`).catch(() => null)`. Required detail/competencies errors follow redirect/connecting/rethrow.
- Page renders `<PageHeader title="Career Profiles" description="Choose a Career Profile and see what it covers, how it is scored and what to learn next." />` and `<CareerProfileExplorer profiles={profiles} defaultProfileKey={developerProfile.defaultCareerProfileKey} selectedProfile={selected} detail={detail} competencies={competencies} skillsProgress={skillsProgress} selectedLevel={level} />`.
- `nav.ts` changes per Global Constraints.
- Page tests mock `next/headers`, `next/navigation` (redirect throws `redirect:<url>`, `useRouter` for shell not needed on page), `@/lib/api/server-fetch` (`serverApiJson` mock), and `@/lib/api/client` if needed by component imports; mock `CareerProfileExplorer`? No, render real component with fixture data and assert key text/hrefs.
- Page tests:
  - `nav` app-shell test update expected labels/hrefs to include `Career Profiles` between `Dashboard` and `New Interview` and href `/career-profiles`; add assertions `pageTitle("/career-profiles")` and `pageTitle("/career-profiles/ai-engineer")` return `Career Profiles`, `pageShortTitle("/career-profiles")` returns `Profiles`, and `isCurrent` returns true for the Career Profiles nav item on `/career-profiles` and nested `/career-profiles/ai-engineer`, and false on `/` and `/interviews/new`.
  - `redirects_unauthenticated_to_signin`: mock first required call throwing `UnauthorizedError`, assert rejection/redirect message `redirect:/signin?returnUrl=%2Fcareer-profiles` (use path header mock; pattern matches progress test).
  - `renders_connecting_shell_when_api_not_ready`: first required call throws `NotReadyError`; render result contains `Connecting` (ConnectingShell) and no `Career Profiles` heading.
  - `renders_empty_state_without_loading_details`: list returns `[]`; assert title/description and no `/competencies` or `/progress/skills` calls.
  - `selects_profile_from_query_default_or_first`: call page with `searchParams` variants: query profile selected; unknown query falls back to developer default; no default falls back to first; assert picker `aria-current` and selected profile name/fetch paths.
  - `selects_level_from_query_default_or_mid`: valid query level; invalid/`ai_assessed` query falls to valid developer default; missing default/invalid falls to `mid`; assert which expectation text renders and selected level link `aria-current`.
  - `tolerates_developer_profile_failure`: developer-profile call rejects, page still renders first profile with level `mid`.
  - `tolerates_progress_skills_failure`: progress skills call rejects, map still renders skills without proficiency labels.
  - `propagates_detail_or_competencies_errors`: e.g. detail throws non-coded error, assert page rejects with same error (or error received), and NotReady on detail/competencies renders connecting shell.
- [ ] **Step 1: Write failing tests** for page and nav per above.
- [ ] **Step 2: Implement** `page.tsx`, `nav.ts`, e2e route list updates.
- [ ] **Step 3: Run** page + explorer + app-shell tests (`npx vitest run "src/app/(app)/career-profiles/career-profiles-page.test.tsx" src/components/career-profiles/career-profile-explorer.test.tsx src/components/app-shell/app-shell.test.tsx` from `web/`).
- [ ] **Step 4: Commit:** `git add web/src web/e2e && git commit -m "feat(career-profiles): add explorer page and navigation"`.

---

### Task 3: Interview setup API descriptions, explorer link, docs and full gates

**Covers:** R4, R5

**Files:**
- Modify: `web/src/app/(app)/interviews/new/page.tsx`
- Modify: `web/src/components/interviews/new-interview-form.tsx`
- Modify: `web/src/components/interviews/new-interview-form.test.tsx`
- Modify: `docs/PRODUCT_SPEC.md`
- Modify: `docs/DECISION_LOG.md`

**Interfaces:** per Global Constraints R4. Remove unused constants/maps; keep `Layers` import used by the empty state. In fixtures, add `description` strings to each profile. The sidebar explorer link uses `encodeURIComponent`; `targetLevel` values accepted are exactly `junior`, `mid`, `senior`, `architect` (use local list/set or `isLearningLevel` from `@/lib/career-profiles/types`). Link visible text `Explore this Career Profile`.

- [ ] **Step 1: Write failing web tests** in `new-interview-form.test.tsx`:
  - Update `profiles` fixture entries to include distinct `description` values.
  - `renders_api_profile_descriptions_in_profile_cards`: both fixture descriptions visible; old hardcoded hint text (e.g. `LLM integration, RAG`) is not present.
  - `links_selected_profile_to_explorer_with_valid_level_only`: with default `dotnet-backend-engineer` and `targetLevel` `senior` (developer default in existing test), link `Explore this Career Profile` has href `/career-profiles?profile=dotnet-backend-engineer&level=senior`; with `initial={{ careerProfileKey: "ai-engineer", targetLevel: "ai_assessed" }}` href is `/career-profiles?profile=ai-engineer` (no `level`); changing selected profile updates link; no `Typical coverage` text renders.
- [ ] **Step 2: Implement** `new/page.tsx` type + form changes.
- [ ] **Step 3: Update docs** `docs/PRODUCT_SPEC.md` §7 add a short paragraph describing the Career Profile explorer/Learning Map (profile picker, competencies/weights/level expectations, linked skills with Proficiency, rubric dimensions, coding capability, links to start interview/progress/settings) and `docs/DECISION_LOG.md` append row D-081 after D-080 summarizing decision (frontend-only explorer using existing APIs, hides blueprint fields, `ai_assessed`/invalid level fallback to developer default then `mid`, best-effort skills overlay, hardcoded interview setup hints/coverage replaced by API descriptions + explorer link). Confirm `GLOSSARY.md` contains exactly one `Learning Map` entry.
- [ ] **Step 4: Run targeted tests** `npx vitest run src/components/interviews/new-interview-form.test.tsx` from `web/`.
- [ ] **Step 5: Run full gates** from `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; from repo root: `dotnet test`. All must pass (report skipped live-Gemini tests as existing skips).
- [ ] **Step 6: Commit:** `git add web/src/components/interviews web/src/app/'(app)'/interviews/new docs GLOSSARY.md && git commit -m "feat(interviews): use API career profile descriptions in setup"` (quote the Windows path correctly; include docs in same or separate docs commit `docs(career-profiles): document profile explorer` if preferred).
