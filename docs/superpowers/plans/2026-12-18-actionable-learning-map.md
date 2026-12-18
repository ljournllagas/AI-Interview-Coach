# Actionable Learning Map and Practice Links Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Make the Career Profile Learning Map actionable: deterministic suggested learning order from coverage weight and current Proficiency, bounded skill evidence details, and profile-filtered verified Coding Lab practice links; replace the inaccurate `.NET roles`-only coding note in interview setup with profile-neutral copy.

**Architecture:** Frontend-only extension of the existing `CareerProfileExplorer` and `/career-profiles` page. Pure helpers derive priority order and labels; the page adds a best-effort `/api/v1/coding-challenges` fetch to its parallel batch. No backend/API/schema/migration/prompt/consent/content change.

**Tech Stack:** Next.js App Router, TypeScript, React, Tailwind/Stagecraft tokens, Vitest + React Testing Library.

**Spec:** `docs/superpowers/specs/2026-12-18-actionable-learning-map-design.md`
**Branch:** phase-6-career-profile-learning (from main) - final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(actionable-learning-map): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with full "Rulings I made" list in commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- No AI attribution/tool names in commits/code/comments; no workflow/plan/AC references in code/comments/test names; imperative commit subjects <=72 chars; never push/deploy. Commands from `web/`: `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; root: `dotnet test` (no `--nologo`).
- Frontend-only (R1-R5): no backend/API/schema/migration/seed-content/prompt/consent change. Existing list/developer-profile/detail/competencies/progress-skills behavior from D-081 stays intact. Hidden blueprint fields stay unrendered.
- Priority helpers (R1): export `proficiencyRank(value: string | null | undefined): number` mapping exact `beginner=1`, `basic=2`, `intermediate=3`, `advanced=4`, `expert=5`, every other value `0`. Export `LearningPriority = { competencyKey: string; displayName: string; category: string; coverageWeight: number; assessedCount: number; skillCount: number; priority: number }` and `learningPriorities(competencyViews: CompetencyView[], skillsProgress: SkillsProgressView | null): LearningPriority[]`. For each competency with `skills.length > 0`: `rank = progress entry for skill.key exists ? proficiencyRank(entry.proficiency) : 0`; count `assessedCount` when `rank > 0`; `totalGap += (5 - rank) / 5`; `averageGap = totalGap / skillCount`; `priority = Math.round(coverageWeight * averageGap * 1_000_000) / 1_000_000`. Exclude competencies with `skills.length === 0` or `priority <= 0`. Sort returned array by `priority` descending, then `coverageWeight` descending, then original array index ascending; caller renders `.slice(0, 3)`. When `skillsProgress === null`, every linked skill ranks 0 (`assessedCount 0`, gap 1, `priority = coverageWeight`).
- Suggested learning order UI (R1, R5): render a `Card` inside `<section aria-label="Competencies">` immediately after the `Learning Map` `<h2>` and before the category groups. Use `CardTitle` (`h2`) with text `Suggested learning order`; render items with non-heading elements (`<span>`/`<div>`/`<li>`) so existing `getAllByRole("heading", { level: 3 })` and `level: 4` assertions remain unchanged. Always render the card. Each of the top 3 items shows `displayName`, `category`, `formatWeight(coverageWeight)`, and `{assessedCount} of {skillCount} linked skills assessed`. When `learningPriorities(...).length === 0`, render `No learning priorities identified from the current skill profile.` No readiness/score wording.
- Skill evidence UI (R2): build a `Map<string, SkillProgressView>` by `skillKey` only when `skillsProgress` is non-null. When null, skill rows show only `displayName` (no proficiency/evidence/confidence/date). When present: if no entry for `skill.key`, show only `Not yet assessed`; if entry exists, show proficiency label from exact map `beginner→Beginner, basic→Basic, intermediate→Intermediate, advanced→Advanced, expert→Expert` falling back to `Not yet assessed`, plus `Evidence: {evidenceCount}`, plus `Confidence: {Low|Medium|High}` only when `entry.confidence` is exactly `low`, `medium` or `high` (omit for null/any other value), plus `Last assessed {formatManilaDate(entry.lastAssessedAt)}` when `entry.lastAssessedAt` is non-null. Existing skill name and layout stay; `formatManilaDate` imported from `@/lib/dates`.
- Coding Lab practice UI (R3, R5): `CareerProfileExplorer` prop gains required `codingChallenges: CodingChallenge[]` (`CodingChallenge` from `@/lib/coding/types`). Export `languageLabel(value: string): string` (`csharp`→`C#`, `python`→`Python`, else value) and `difficultyLabel(value: string): string` (`easy`→`Easy`, `medium`→`Medium`, else value). Filter `codingChallenges.filter(challenge => challenge.careerProfileKey === selectedProfile.key)` preserving API order. Render a `Hands-on practice` `Card` in the `Scoring and practice` aside after the coding-capability card, always present. Each filtered challenge shows `title`, `languageLabel(challenge.language)`, `difficultyLabel(challenge.difficulty)`, and `<Link>` with accessible name `Practice: {title}` and href `/coding?challenge=${encodeURIComponent(challenge.key)}#challenge-${challenge.key}`. When filtered list is empty render `No Coding Lab challenges are published for this profile yet.` Coding-capability card stays unchanged.
- Page fetch (R3, R5): in `web/src/app/(app)/career-profiles/page.tsx`, extend the existing `Promise.all` batch to four calls: required detail, required competencies, `serverApiJson<SkillsProgressView>(...).catch(() => null)`, and `serverApiJson<CodingChallenge[]>("/api/v1/coding-challenges").catch(() => [])`. Pass `codingChallenges` to `CareerProfileExplorer`. List/developer-profile empty-state and error conventions unchanged.
- Interview setup note (R4): in `web/src/components/interviews/new-interview-form.tsx` replace the paragraph starting `Text interviews for .NET roles can include a C# coding exercise with static review.` with exact text `Text interviews can include a code exercise with static review only where the Career Profile declares a coding capability. Voice interviews stay conversation-only.` No other setup change.
- Docs/glossary (R5): update explorer paragraph in `docs/PRODUCT_SPEC.md` §7 to mention suggested learning order, skill evidence details and profile-filtered Coding Lab practice links; update the single `Learning Map` definition in `GLOSSARY.md` to `The read-only study view of one Career Profile version: its competencies grouped by category with coverage weights and level expectations, linked skills with the user's Proficiency and evidence details, a suggested learning order, rubric dimensions, coding capability and profile-filtered Coding Lab practice links.` (single entry, no duplicate); append `D-082 | Actionable Learning Map and practice links | ...` after D-081 in `docs/DECISION_LOG.md`; `docs/API_SPEC.md` unchanged.

## Review Focus

1. Priority math, six-decimal rounding/tie-break, null progress and top-3 exclusion rules.
2. Skill evidence details: matched/absent entry, null progress, confidence only for exact low/medium/high, Manila date.
3. Hands-on practice filtering/order/labels/href fragment and empty copy in the aside.
4. Page parallel batch with coding-challenges failure → `[]`; existing page tests' `setupApi` route update.
5. Setup note copy, heading-level preservation of existing explorer assertions, docs + single glossary update.

---

### Task 1: Actionable explorer helpers, suggested order, skill evidence and practice card

**Covers:** R1, R2, R3, R5

**Files:**
- Modify: `web/src/components/career-profiles/career-profile-explorer.tsx`
- Test: `web/src/components/career-profiles/career-profile-explorer.test.tsx`

**Interfaces:** exact helpers/types/props/UI from Global Constraints. Keep existing imports and add `type CodingChallenge` from `@/lib/coding/types`. No separate client state.

- [ ] **Step 1: Write failing tests** in `career-profile-explorer.test.tsx`:
  - Update `renderExplorer` helper default props to include `codingChallenges: []` (existing renders keep working).
  - Add helper fixtures with multiple competencies designed for priority cases: e.g. `a` weight `0.08` skills `[s-beginner, s-unassessed]` (ranks 1,0 → avg gap `0.9`, priority `0.072`); `b` weight `0.06` skills `[s-expert]` (rank 5 → gap 0 → excluded); `c` weight `0.05` skills `[s-intermediate]` (rank 3 → gap 0.4 → priority `0.02`); `d` weight `0.05` skills `[s-expert, s-expert]` → priority 0; `e` no skills → excluded; `f`/`g` equal-priority tie: equal weights and rank multisets `[beginner, advanced]` (ranks 1,4 → gap `(0.8+0.2)/2 = 0.5`) vs `[basic, intermediate]` (ranks 2,3 → gap `(0.6+0.4)/2 = 0.5`) both yield equal priority; assert `coverageWeight` desc/API order tie-break is respected. Add a six-decimal rounding tie: equal weights, earlier competency `[beginner, intermediate]` (sum `0.8+0.4 = 1.2000000000000002`, average `0.6000000000000001`) vs later competency `[basic, basic]` (sum `0.6+0.6 = 1.2`, average `0.6`); both round to the same six-decimal `priority = weight * 0.6`, so earlier API order wins after the rounding tie-break.
  - `proficiencyRank` direct assertions: beginner..expert map 1..5, null/undefined/unknown `"certain"` map 0.
  - `learningPriorities` direct assertions: excludes zero-priority/no-skills entries; order by rounded priority desc, coverageWeight desc, API order; null `skillsProgress` gives priority=`coverageWeight`, assessedCount 0; top-3 slice behavior tested through rendered card.
  - `renders_suggested_learning_order_card_with_top_three`: card visible (h2 `Suggested learning order`) with top 3 items, each shows displayName/category/`formatWeight(coverageWeight)`/`{assessedCount} of {skillCount} linked skills assessed`; existing category h3/competency h4 headings unchanged.
  - `renders_no_priorities_message_when_all_skills_are_expert_or_missing`: all expert/no-skill fixture shows `No learning priorities identified from the current skill profile.`
  - `renders_skill_evidence_details`: matched entry with proficiency `advanced`, `evidenceCount 4`, `confidence "medium"`, `lastAssessedAt` shows `Advanced`, `Evidence: 4`, `Confidence: Medium`, `Last assessed {formatManilaDate(...)}`; unknown confidence `"certain"` shows no `Confidence:` text; null confidence/date show no `Confidence:`/`Last assessed`; unknown proficiency shows `Not yet assessed`; absent entry shows only `Not yet assessed`.
  - `filters_and_renders_coding_lab_practice`: fixture challenges .NET csharp easy (`key "distinct-in-order"`, title `Distinct in order`, language `csharp`, difficulty `easy`), .NET csharp medium (`key "paginate-window"`, title `Paginate window`, language `csharp`, difficulty `medium`), AI python easy (`key "top-k-tokens"`, title `Top K tokens`, language `python`, difficulty `easy`); all fields use the real `CodingChallenge` union types. Selected .NET shows only .NET challenges in API order with `Practice: Distinct in order`, `C#`, `Easy`, `href /coding?challenge=distinct-in-order#challenge-distinct-in-order`, and `Practice: Paginate window`, `#challenge-paginate-window`; AI challenge absent. Fallback labels are asserted directly via `languageLabel("kotlin") === "kotlin"` and `difficultyLabel("hard") === "hard"` (no invalid `CodingChallenge` fixtures); empty filtered list shows `No Coding Lab challenges are published for this profile yet.`; card is inside the `Scoring and practice` aside.
- [ ] **Step 2: Implement** helpers and UI per Global Constraints; keep rubric/coding-capability/competency rendering and empty-state copy unchanged.
- [ ] **Step 3: Run** `npx vitest run src/components/career-profiles/career-profile-explorer.test.tsx` from `web/`; fix until green.
- [ ] **Step 4: Commit:** `git add web/src/components/career-profiles && git commit -m "feat(career-profiles): make learning map actionable"`.

---

### Task 2: Page coding-challenges fetch and interview setup coding note

**Covers:** R3, R4, R5

**Files:**
- Modify: `web/src/app/(app)/career-profiles/page.tsx`
- Test: `web/src/app/(app)/career-profiles/career-profiles-page.test.tsx`
- Modify: `web/src/components/interviews/new-interview-form.tsx`
- Test: `web/src/components/interviews/new-interview-form.test.tsx`

**Interfaces:** page passes `codingChallenges` from `Promise.all` best-effort fetch per Global Constraints; setup note exact copy per Global Constraints.

- [ ] **Step 1: Write failing tests**:
  - Page tests: extend `ApiOptions`/`setupApi` to route `/api/v1/coding-challenges` returning fixture list `[challenge for dotnet, challenge for ai]` by default, and add `failCodingChallenges?: boolean`; assert existing page tests pass with route present. Add `renders_profile_filtered_coding_practice` (dotnet selected shows .NET challenge link, not AI; query param `profile=ai-engineer` shows AI challenge only) and `tolerates_coding_challenges_failure` (`failCodingChallenges: true` renders map with `No Coding Lab challenges are published for this profile yet.` and still shows competencies). Assert requested paths include `/api/v1/coding-challenges` on page load.
  - Form test: `renders_profile_neutral_coding_note` asserts exact new copy `Text interviews can include a code exercise with static review only where the Career Profile declares a coding capability. Voice interviews stay conversation-only.` and absence of `Text interviews for .NET roles`.
- [ ] **Step 2: Implement** page fourth parallel call + pass prop; setup note copy per Global Constraints.
- [ ] **Step 3: Run** `npx vitest run "src/app/(app)/career-profiles/career-profiles-page.test.tsx" src/components/career-profiles/career-profile-explorer.test.tsx src/components/interviews/new-interview-form.test.tsx` from `web/`.
- [ ] **Step 4: Commit:** `git add web/src && git commit -m "feat(career-profiles): wire practice challenges and setup note"` (Task 3 owns the docs commit and full gates).

---

### Task 3: Documentation and full gates

**Covers:** R5

**Files:**
- Modify: `docs/PRODUCT_SPEC.md`
- Modify: `GLOSSARY.md`
- Modify: `docs/DECISION_LOG.md`

- [ ] **Step 1: Update docs** per Global Constraints: extend `PRODUCT_SPEC.md` §7 Career Profile explorer paragraph with suggested learning order, skill evidence details and profile-filtered Coding Lab practice links; replace the single `Learning Map` glossary definition with the exact sentence in Global Constraints (confirm `rg -n "^\*\*Learning Map\*\*:" GLOSSARY.md` returns one line); append D-082 row after D-081 summarizing frontend-only helpers/priority rule (six-decimal rounding, rank map), evidence details, coding-challenges best-effort filter/link fragment, setup note copy, no backend/API change, see spec path.
- [ ] **Step 2: Run full gates** from `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; from repo root: `dotnet test`. All must pass (report existing 4 skipped live/fixture tests as skips).
- [ ] **Step 3: Commit:** `git add docs GLOSSARY.md && git commit -m "docs(career-profiles): document actionable learning map"`.
