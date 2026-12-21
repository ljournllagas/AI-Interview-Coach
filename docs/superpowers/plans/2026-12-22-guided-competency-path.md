# Guided Competency Learning Path ("Start here") Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Add a key-free session-local "Start here" guided path on the Competency Learning Hub with 10/20/30-minute step checklists, dynamic Next step status, shared encoded link helpers, competency-prefiltered glossary deep links and honest limited-mode copy, without server persistence/writes/AI/mastery changes.

**Architecture:** Extend `web/src/lib/career-profiles/links.ts` with pure URL helpers reused by the hub and new client `GuidedPath` component. `GuidedPath` stores duration/completed flags in React state only and renders 3/4/5 of five ordered steps with native checkboxes, rich/empty-step links, and a `role="status"` next-step line. `/glossary` reads validated `?profile=&competency=` query values to initialize existing `GlossaryBrowser` filter state. Hub cards gain stable anchor ids and use shared helpers; docs/decision log/roadmap/handoff updated.

**Tech Stack:** Next.js App Router server page + client component, React, TypeScript, Vitest + React Testing Library, existing design tokens/components. No backend/package/schema/AI change.

**Spec:** `docs/superpowers/specs/2026-12-22-guided-competency-path-design.md`
**Branch:** feat/learning-top-10-round-2 (from main) - final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(guided-competency-path): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with full "Rulings I made" list in commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- No AI attribution/tool names in commits/code/comments; no workflow/plan/spec/requirement references in code comments/test names; imperative commit subjects <=72 chars; never push/deploy/merge; one task per commit with tests in same commit; never weaken existing tests or suppress analyzer warnings; no new packages.
- Commands from `web/`: `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`. No .NET files change, so full `dotnet test -v:q` is not re-run for this feature; cite the existing green full-suite state/real tests and record accurately.
- No schema/migration/API contract/AI/consent/budget/persisted data/storage (no localStorage/sessionStorage/cookies)/server writes; GuidedPath performs no API/AI/fetch calls and never changes mastery, Proficiency, evidence, Prep Bank progress or workspaces. All links reuse existing destinations/query params.
- Existing hub URLs/content/copy/mastery/AI-blocked behavior must remain byte-identical except additive anchors/ids/guided card; existing glossary `?q=`/hash/filter/clear/history behavior remains unchanged.
- REQUIRES-HUMAN: none (session-local read-only UI + validated page query prefilter); review confirms no writes/persistence and honest limited-mode copy.

## Review Focus

- Link helpers: exact encoded URLs for Prep Bank (optional `question` omission/inclusion + `#prep-bank`), Interview Drill, Coding Lab `#challenge-key`, glossary `?profile=&competency=`, learning interview (level/mode/competency), study workspace form; hub existing hrefs byte-identical.
- Glossary prefilter: first array value trimmed/capped, valid profile/competency initialize selects and filtered entries; invalid/unknown falls back to `All`; `?q=`/hash/clear/typing behaviors unchanged; no history mutation on initial load.
- GuidedPath: default 10 min shows first 3 steps; 20 min adds Recall and practice; 30 min adds Prove it; checked state retained across duration switches; status `Next step: {title}` / `All steps in this session are checked.`; native checkbox/label/accessibility; exact anchors/deep links for each step; honest empty states for missing prep/drill/coding; AI available vs `aiBlocked` needsKey/needsConsent settings links and copy; no API/storage/fetch.
- Hub integration: guided card placement after PageHeader, anchor ids `hub-target-expectation`/`hub-resources` exist and links resolve; existing sections/links/mastery/blocked states unchanged; existing tests preserved.
- Docs/decision/roadmap/handoff accuracy with real commit/test counts and no placeholders; verification commands and scopes.

---

### Task 1: Shared Career Profile link helpers

**Covers:** R1, R5 (links tests)

**Files:**
- Modify: `web/src/lib/career-profiles/links.ts`
- Modify: `web/src/lib/career-profiles/links.test.ts`

- [ ] **Step 1: Write failing tests** in `web/src/lib/career-profiles/links.test.ts` asserting exact outputs:
  - `prepBankQuestionHref("dotnet-backend-engineer", "dotnet.async-concurrency", "dotnet-backend-engineer:dotnet.async-concurrency:junior:1")` -> `/drills?profile=dotnet-backend-engineer&competency=dotnet.async-concurrency&question=dotnet-backend-engineer%3Adotnet.async-concurrency%3Ajunior%3A1#prep-bank`; without question -> `/drills?profile=dotnet-backend-engineer&competency=dotnet.async-concurrency#prep-bank`; null/undefined/blank? (helper `questionId?: string | null`: include only when truthy; if empty string treat omitted) — pin `""`/null/undefined omit.
  - `interviewDrillHref("ai-engineer", "ai-rag-retrieval-quality")` -> `/drills?profile=ai-engineer&drill=ai-rag-retrieval-quality`.
  - `codingChallengeHref("keyset-page-filter")` -> `/coding?challenge=keyset-page-filter#challenge-keyset-page-filter`.
  - `glossaryCompetencyHref("dotnet-backend-engineer", "dotnet.efcore-data-access")` -> `/glossary?profile=dotnet-backend-engineer&competency=dotnet.efcore-data-access`.
  - `learningInterviewHref("ai-engineer", "senior", "ai.rag")` -> `/interviews/new?profile=ai-engineer&level=senior&mode=learning&competency=ai.rag`.
  - `studyWorkspaceFormHref("ai-engineer", "ai.rag")` -> `/study?profile=ai-engineer&competency=ai.rag`.
  - Encoding test with values containing spaces/slashes/colons (`profileKey: "a/b c", competencyKey: "x:y", questionId: "p:q/r"`) asserts `encodeURIComponent` results for query params; `codingChallengeHref` keeps the raw key in the hash (`codingChallengeHref("a/b c")` -> `/coding?challenge=a%2Fb%20c#challenge-a/b c`; existing hub behavior). Existing `competencyHubHref` test unchanged.
- [ ] **Step 2: Run failing test** from `web/`: `npx vitest run src/lib/career-profiles/links.test.ts`.
- [ ] **Step 3: Implement** in `links.ts`:
  - Keep `competencyHubHref` unchanged; add exported pure functions with signatures from spec R1. Use `encodeURIComponent(profileKey)`, etc.; `questionId ? ... : ""`; `codingChallengeHref` returns `` `/coding?challenge=${encodeURIComponent(challengeKey)}#challenge-${challengeKey}` ``; `learningInterviewHref` uses `encodeURIComponent(profileKey)`, raw `learningLevel`, `encodeURIComponent(competencyKey)` and exact query `profile=...&level=...&mode=learning&competency=...`; `studyWorkspaceFormHref` exact order `profile` then `competency`.
- [ ] **Step 4: Run tests** `npx vitest run src/lib/career-profiles/links.test.ts` and `npx tsc --noEmit`.
- [ ] **Step 5: Commit** `git add web/src/lib/career-profiles/links.ts web/src/lib/career-profiles/links.test.ts && git commit -m "feat(career-profiles): add shared competency link helpers"`.

---

### Task 2: Glossary query prefilter

**Covers:** R2, R5 (glossary tests)

**Files:**
- Modify: `web/src/app/(app)/glossary/page.tsx`
- Modify: `web/src/components/glossary/glossary-browser.tsx`
- Modify: `web/src/app/(app)/glossary/glossary-page.test.tsx`
- Modify: `web/src/components/glossary/glossary-browser.test.tsx`

- [ ] **Step 1: Write failing tests**:
  - `glossary-page.test.tsx`: existing fixtures render. Add test: server entries contain profile/competency options (see `glossary-browser.test.tsx` fixtures for exact entry shape and resulting option values: browser competency select values are composite `${profileKey}:${competencyKey}`). Call `GlossaryPage({ searchParams: Promise.resolve({ profile: "dotnet-backend-engineer", competency: "dotnet.async-concurrency" }) })` with fixture entries covering those raw keys; assert the profile select initializes to `dotnet-backend-engineer`, the competency select initializes to the **composite value** `dotnet-backend-engineer:dotnet.async-concurrency` (mapped from the raw `competency` query), and only matching entries render. Add: profile-only query (valid profile, no/invalid competency) -> profile selected and competency `all`; invalid/missing profile with valid competency -> both `all` (competency ignored); array values use first element; blank/unknown values fall back to `all`. Existing unauthorized/connecting/error/q tests remain passing.
  - `glossary-browser.test.tsx`: add direct render tests with optional props `initialProfileKey` and composite `initialCompetencyKey` (e.g. `"dotnet-backend-engineer:dotnet.async-concurrency"`): selects initialize, matching terms visible, clear resets; existing `?q=`/clear/typing/hash tests unchanged (defaults still `all` when props omitted).
- [ ] **Step 2: Run failing tests** `npx vitest run "src/app/(app)/glossary/glossary-page.test.tsx" src/components/glossary/glossary-browser.test.tsx`.
- [ ] **Step 3: Implement page** in `web/src/app/(app)/glossary/page.tsx`:
  - Widen `searchParams` type to `Promise<{ q?: string | string[]; profile?: string | string[]; competency?: string | string[] }>`; helper `firstValue(value)` returning first array entry or value if string else undefined.
  - Normalize `rawProfile`/`rawCompetency`: first value, trim, `.slice(0, 100)`; empty when missing.
  - Import `glossaryAllOption`, `glossaryCompetencyOptions`, `glossaryProfileOptions` from `@/lib/glossary/filter`; after normalizing entries:
    - `const profileOptions = glossaryProfileOptions(entries);`
    - `const validProfile = rawProfile.length > 0 && profileOptions.some(o => o.profileKey === rawProfile);`
    - `const initialProfileKey = validProfile ? rawProfile : glossaryAllOption;`
    - `const competencyOptions = validProfile ? glossaryCompetencyOptions(entries, rawProfile) : [];`
    - `const matchedCompetency = validProfile && rawCompetency.length > 0 ? competencyOptions.find(o => o.profileKey === rawProfile && o.competencyKey === rawCompetency) : undefined;`
    - `const initialCompetencyKey = matchedCompetency?.value ?? glossaryAllOption;` (composite `${profileKey}:${competencyKey}` when matched; if profile invalid both all even if competency valid).
    - Pass `initialProfileKey={initialProfileKey} initialCompetencyKey={initialCompetencyKey}` to `<GlossaryBrowser ... />`.
- [ ] **Step 4: Implement browser** in `glossary-browser.tsx`:
  - Add optional props `initialProfileKey?: string; initialCompetencyKey?: string` (the latter is the composite select value `${profileKey}:${competencyKey}` or `all`) to `GlossaryBrowser`; initialize `const [profileKey, setProfileKey] = useState(initialProfileKey ?? glossaryAllOption);` and `const [competencyKey, setCompetencyKey] = useState(initialCompetencyKey ?? glossaryAllOption);`. Keep all other state/effects/hash/filter/clear logic unchanged; ensure initial query/hash effect still works with preselected filters (targeting hidden entry resets filters as existing `activateTarget` does). No history/location write on initial state.
- [ ] **Step 5: Run tests** `npx vitest run "src/app/(app)/glossary/glossary-page.test.tsx" src/components/glossary/glossary-browser.test.tsx` and `npx tsc --noEmit`.
- [ ] **Step 6: Commit** `git add "web/src/app/(app)/glossary/page.tsx" web/src/components/glossary/glossary-browser.tsx "web/src/app/(app)/glossary/glossary-page.test.tsx" web/src/components/glossary/glossary-browser.test.tsx && git commit -m "feat(glossary): prefilter glossary from competency query"`.

---

### Task 3: `GuidedPath` component and tests

**Covers:** R3, R5 (guided path tests)

**Files:**
- Add: `web/src/components/career-profiles/guided-path.tsx`
- Add: `web/src/components/career-profiles/guided-path.test.tsx`

- [ ] **Step 1: Write failing tests** in `guided-path.test.tsx` (`// @vitest-environment jsdom`; import `GuidedPath`, `CompetencyHubView` fixture copied/adapted from `competency-hub.test.tsx` with resources/prep/drills/coding; render with props `learningLevel="mid"`, `aiBlocked=false`, `blockers={needsKey:false,needsConsent:false}`):
  - Initial default `10 min` pressed (`aria-pressed=true` on button `10 min`, others false); ordered list `Guided competency path steps` shows listitems `Know the target`, `Learn`, `Check terms` in order; no `Recall and practice`/`Prove it` listitems; `role="status"` text `Next step: Know the target`; intro text includes `stays in this tab only`, `not saved`, `not mastery`, `Proficiency`, `review evidence` (exact copy per spec).
  - Check checkbox `Know the target` -> status `Next step: Learn`; check `Learn` -> `Next step: Check terms`; check `Check terms` -> `All steps in this session are checked.`; uncheck `Learn` -> `Next step: Learn`; accessible checkbox via `getByRole("checkbox", { name: "Know the target" })` with accompanying label.
  - Click `20 min`: shows steps 1–4 including `Recall and practice`, hides `Prove it`; earlier checked flags preserved (e.g. checked `Know the target` still checked); status updates to next unchecked visible step. Click `30 min`: shows all 5 including `Prove it`; check/uncheck flags persist when toggling back to `10 min` (hidden checked steps restored when shown again).
  - Exact hrefs (helpers receive raw `hub.profileKey`/`hub.competency.key`, never pre-encoded locals): with the default hub fixture at default `10 min`, assert `Read target expectation` `#hub-target-expectation`, `Curated resources` `#hub-resources`, `Open Prep Bank question` `/drills?profile=dotnet-backend-engineer&competency=dotnet.efcore-data-access&question=dotnet-backend-engineer%3Adotnet.efcore-data-access%3Ajunior%3A1#prep-bank`, `Open glossary for this competency` `/glossary?profile=dotnet-backend-engineer&competency=dotnet.efcore-data-access`. Then click `30 min` and assert `Practice Prep Bank question` same Prep Bank URL above, `Open Interview Drill: Diagnosing an N+1 query` `/drills?profile=dotnet-backend-engineer&drill=dotnet-ef-n-plus-one`, `Practice Coding Lab: Keyset page filter` `/coding?challenge=keyset-page-filter#challenge-keyset-page-filter` (accessible name is visible text, no extra `aria-label`), `Start learning interview` `/interviews/new?profile=dotnet-backend-engineer&level=mid&mode=learning&competency=dotnet.efcore-data-access`, `Open Study` `/study?profile=dotnet-backend-engineer&competency=dotnet.efcore-data-access`.
  - Missing optional hub content (`prepQuestions: []`, `drills: []`, `codingChallenges: []`): click `20 min` (or `30 min`) first because step 4 is hidden at default 10 min; assert step 4 shows `No Prep Bank question is available for this competency yet.` + `Open curated resources` `#hub-resources`, `No Interview Drill is linked to this competency yet.`, `No Coding Lab challenge is linked to this competency yet.`; no crashing; other steps still render.
  - AI blocked: with `aiBlocked=true, blockers={needsKey:true, needsConsent:false}` click `30 min` first, then assert link accessible name `Add Gemini API key for guided practice` (href `/settings#gemini-key`) and copy `Guided practice stays locked until you add a Gemini API key.`; no `Start learning interview`; in a fresh render with `needsConsent:true` and `30 min`, assert `Review AI consent for guided practice` (href `/settings#privacy`) and `Guided practice stays locked until you review AI consent.`; `aiBlocked=false` with `30 min` shows `Start learning interview`; `Open Study` and study note always present in both AI-available and AI-blocked renders at `30 min`.
  - No API/storage writes: component module imports no api client/fetch; test can spy on `window.localStorage.setItem`/`sessionStorage.setItem`/`history.pushState/replaceState` and assert not called during toggles/checkboxes; render does not throw without providers.
- [ ] **Step 2: Run failing test** `npx vitest run src/components/career-profiles/guided-path.test.tsx`.
- [ ] **Step 3: Implement** `web/src/components/career-profiles/guided-path.tsx`:
  - `"use client";` imports `Link` from `next/link`, `useId`, `useState` from `react`, `Button`, `Card`, `CardContent`, `CardHeader`, `CardTitle`, `type CompetencyHubView`, `type LearningLevel`, link helpers from `@/lib/career-profiles/links`.
  - Types `GuidedDuration = 10 | 20 | 30`; `type GuidedStep = { id: "know-target" | "learn" | "check-terms" | "recall-practice" | "prove-it"; title: string; description: string; visibleFrom: GuidedDuration }`; constant ordered `GUIDED_STEPS`: steps 1–5 with `visibleFrom` 10 for first 3, 20 for step 4, 30 for step 5 and exact titles/descriptions per spec; `const levelLabels: Record<LearningLevel, string> = { junior: "Junior", mid: "Mid-level", senior: "Senior", architect: "Architect" };` for step 1 description `Read the ${levelLabels[learningLevel] ?? learningLevel} expectation for this competency.`.
  - State `const [duration, setDuration] = useState<GuidedDuration>(10); const [completed, setCompleted] = useState<Record<string, boolean>>({}); const instanceId = useId();` `visibleSteps = GUIDED_STEPS.filter(step => duration >= step.visibleFrom)`; `nextStep = visibleSteps.find(step => !completed[step.id]) ?? null`.
  - Render `<section aria-label="Guided learning path">` `<Card>` Header with `<CardTitle>Start here</CardTitle>` and copy `Follow this short path at your own pace. Your checklist stays in this tab only: it is not saved and is not mastery, Proficiency, Prep Bank progress or review evidence.`; Content: session group `<div role="group" aria-label="Session length" className="flex flex-wrap items-center gap-2">` with three `<Button type="button" variant="outline" size="sm" className="min-h-11">` labels `10 min`/`20 min`/`30 min`, `aria-pressed={duration === minutes}`, onClick `setDuration(minutes)`; `<p role="status" className="text-sm font-medium text-text-primary">{nextStep ? `Next step: ${nextStep.title}` : "All steps in this session are checked."}</p>`; `<ol aria-label="Guided competency path steps" className="flex flex-col gap-3">` visible steps map:
    - `<li key={step.id} className="flex flex-col gap-1.5 border-t border-border pt-3 first:border-t-0 first:pt-0">`
    - `<div className="flex items-start gap-2"><input type="checkbox" id={`${instanceId}-${step.id}`} checked={Boolean(completed[step.id])} onChange={(event) => setCompleted(prev => ({ ...prev, [step.id]: event.target.checked }))} className="mt-1 size-4 shrink-0 accent-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary" /><label htmlFor={`${instanceId}-${step.id}`} className="inline-flex min-h-11 cursor-pointer items-center font-heading text-sm font-semibold text-text-primary">{step.title}</label></div>`
    - `<p className="text-sm leading-relaxed text-text-secondary">{step.description}</p>`
    - step-specific links block (`<div className="flex flex-wrap items-center gap-x-4 gap-y-1">` with `const linkClass = "tap-link inline-flex min-h-11 items-center text-sm font-medium text-primary hover:underline"`):
      - know-target: `<a href="#hub-target-expectation" className={linkClass}>Read target expectation</a>`.
      - learn: `<a href="#hub-resources" className={linkClass}>Curated resources</a>`, `<Link href={prepBankQuestionHref(hub.profileKey, hub.competency.key, hub.prepQuestions[0]?.id)} className={linkClass}>Open Prep Bank question</Link>`.
      - check-terms: `<Link href={glossaryCompetencyHref(hub.profileKey, hub.competency.key)} className={linkClass}>Open glossary for this competency</Link>`.
      - recall-practice: `const firstPrep = hub.prepQuestions[0]; const firstDrill = hub.drills[0]; const firstCoding = hub.codingChallenges[0];` If `firstPrep`: `<Link href={prepBankQuestionHref(hub.profileKey, hub.competency.key, firstPrep.id)} className={linkClass}>Practice Prep Bank question</Link>`; else `<a href="#hub-resources" className={linkClass}>Open curated resources</a>` and `<p className="text-xs text-text-muted">No Prep Bank question is available for this competency yet.</p>`. If `firstDrill`: `<Link href={interviewDrillHref(hub.profileKey, firstDrill.id)} className={linkClass}>{`Open Interview Drill: ${firstDrill.title}`}</Link>`; else `<p>No Interview Drill is linked to this competency yet.</p>`. If `firstCoding`: `<Link href={codingChallengeHref(firstCoding.key)} className={linkClass}>{`Practice Coding Lab: ${firstCoding.title}`}</Link>` (no aria-label); else `<p>No Coding Lab challenge is linked to this competency yet.</p>`.
      - prove-it: if `aiBlocked`: `<Link href={blockers.needsKey ? "/settings#gemini-key" : "/settings#privacy"} className={linkClass} aria-label={`${blockers.needsKey ? "Add Gemini API key" : "Review AI consent"} for guided practice`}>{blockers.needsKey ? "Add Gemini API key" : "Review AI consent"}</Link>` and `<p className="text-xs text-text-secondary">{blockers.needsKey ? "Guided practice stays locked until you add a Gemini API key." : "Guided practice stays locked until you review AI consent."}</p>`; else `<Link href={learningInterviewHref(hub.profileKey, learningLevel, hub.competency.key)} className={linkClass}>Start learning interview</Link>`. Always `<Link href={studyWorkspaceFormHref(hub.profileKey, hub.competency.key)} className={linkClass}>Open Study</Link>` and `<p className="text-xs leading-relaxed text-text-muted">Study opens a prefilled workspace form; nothing is created until you submit. Interview practice needs a Gemini API key and current AI consent.</p>`.
  - No imports from API/client/markdown etc; no useEffect/storage.
- [ ] **Step 4: Run tests** `npx vitest run src/components/career-profiles/guided-path.test.tsx`, `npx tsc --noEmit`, `npm run lint` (check no lint issue from unescaped apostrophes/quotes in JSX; use template/strings or `&apos;` as existing style; copy has no apostrophes except `No Interview Drill is linked...` none).
- [ ] **Step 5: Commit** `git add web/src/components/career-profiles/guided-path.tsx web/src/components/career-profiles/guided-path.test.tsx && git commit -m "feat(career-profiles): add guided competency path"`.

---

### Task 4: Competency Hub integration and anchors

**Covers:** R4, R5 (hub tests)

**Files:**
- Modify: `web/src/components/career-profiles/competency-hub.tsx`
- Modify: `web/src/components/career-profiles/competency-hub.test.tsx`

- [ ] **Step 1: Write failing assertions** in `competency-hub.test.tsx`:
  - Existing tests should keep passing because GuidedPath settings links use distinct accessible names (`... for guided practice`) and copy (`Guided practice stays locked ...`), the coding link uses visible `Practice Coding Lab: {title}` not `Practice: {title}`, and duplicate empty-state copy sits in step 4 hidden at default 10 min; scope only if a new heading/text causes an actual duplicate match, preserving assertions.
  - Add assertions in the basic render test (or new test) that `section[aria-label="Guided learning path"]` and heading `Start here` exist, anchor ids `hub-target-expectation` and `hub-resources` exist, and existing hub links remain identical; add guided path presence with `aiBlocked` true in blocked test (no duplicate link-name breakage).
- [ ] **Step 2: Run failing test** `npx vitest run src/components/career-profiles/competency-hub.test.tsx`.
- [ ] **Step 3: Implement** in `competency-hub.tsx`:
  - Import `GuidedPath` from `./guided-path` and shared helpers `prepBankQuestionHref`, `interviewDrillHref`, `codingChallengeHref`, `learningInterviewHref`, `studyWorkspaceFormHref` from `@/lib/career-profiles/links`.
  - Replace inline href constructions using raw values (`hub.profileKey`, `hub.competency.key`): `practiceHref = learningInterviewHref(hub.profileKey, learningLevel, hub.competency.key)`; `studyHref = studyWorkspaceFormHref(hub.profileKey, hub.competency.key)`; `reviewQuestionsHref = prepBankQuestionHref(hub.profileKey, hub.competency.key, firstPrepQuestion?.id)`; drill link `interviewDrillHref(hub.profileKey, drill.id)`; coding link `codingChallengeHref(challenge.key)` (keep visible text/labels unchanged). `profileKey` remains used by the existing `Back to Learning Map` link (`/career-profiles?profile=${profileKey}`); remove only the now-unused `competencyKey` encoded local. Output URLs must match existing tests exactly.
  - Add `<GuidedPath key={`${hub.profileKey}:${hub.competency.key}`} hub={hub} learningLevel={learningLevel} aiBlocked={aiBlocked} blockers={blockers} />` after `<PageHeader ... />` and before the target/mastery `<div className="grid ...">`.
  - Add ids/classes only on the two linked cards: Target-level expectation `<Card id="hub-target-expectation" className="scroll-mt-32 xl:scroll-mt-24">`; Curated study resources `<Card id="hub-resources" className="scroll-mt-32 xl:scroll-mt-24">`. Do not add unused anchors.
- [ ] **Step 4: Run tests** `npx vitest run src/components/career-profiles/competency-hub.test.tsx src/components/career-profiles/guided-path.test.tsx "src/app/(app)/career-profiles/[profileKey]/competencies/[competencyKey]/competency-hub-page.test.tsx"`, `npx tsc --noEmit`.
- [ ] **Step 5: Commit** `git add web/src/components/career-profiles/competency-hub.tsx web/src/components/career-profiles/competency-hub.test.tsx && git commit -m "feat(career-profiles): add Start here path to competency hub"`.

---

### Task 5: Documentation, decision log, handoff row and full web gates

**Covers:** R6, R1–R5 verification

**Files:**
- Modify: `docs/DESIGN_SYSTEM.md`
- Modify: `docs/PRODUCT_SPEC.md`
- Modify: `GLOSSARY.md`
- Modify: `docs/DECISION_LOG.md`
- Modify: `docs/ROADMAP.md`
- Modify: `docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md`

- [ ] **Step 1: Update docs**:
  - `docs/DESIGN_SYSTEM.md`: Competency Learning Hub section add `Start here` guided path card details: placement after PageHeader, `aria-label="Guided learning path"`, intro honesty copy (stays in this tab only; not saved/not mastery/Proficiency/Prep Bank progress/review evidence), `Session length` group `10 min`/`20 min`/`30 min` default 10 with aria-pressed, ordered steps `Know the target`/`Learn`/`Check terms`/`Recall and practice`/`Prove it` (10/20/30 mins show 3/4/5), native checkboxes with 44px label targets, `role="status"` `Next step: {title}` or `All steps in this session are checked.`, anchor links (`#hub-target-expectation`, `#hub-resources`), Prep Bank/glossary/drill/coding links, honest empty copy for missing prep/drill/coding (visible in 20/30-min sessions), AI blocked settings links with accessible names `... for guided practice` and locked copy (`Guided practice stays locked ...`), Study note, component-memory only no storage/API, hub anchor ids only `hub-target-expectation`/`hub-resources`, coding guided link accessible name visible `Practice Coding Lab: {title}`, glossary prefilter mapping raw query keys to composite select value (`profile` required for competency filter).
  - `docs/PRODUCT_SPEC.md`: Competency Hub section describe the key-free Start here path and that checklist state is session-local/not evidence/persistence; no API changes; glossary page deep-link filter from competency path.
  - `GLOSSARY.md`: update `Competency Learning Hub` definition to include the session-local key-free `Start here` guided path (10/20/30-minute checklist in component memory only; not saved; not mastery, Proficiency or review evidence); keep other terms unchanged.
  - `docs/DECISION_LOG.md`: append `| D-111 | Guided competency learning path ("Start here") | ... |` after D-110 summarizing shared `links.ts` helpers, glossary `?profile=&competency=` raw-key-to-composite validated prefilter, session-local `GuidedPath` component (no storage/API/writes), hub anchor ids `hub-target-expectation`/`hub-resources`, unique guided settings/coding labels, no schema/API/AI/consent/mastery change; bump header to `**Version:** 2.21.0 | **Date:** 22 December 2026`.
  - `docs/ROADMAP.md`: add `## Phase 23 - Guided competency path ("Start here") (Done)` after Phase 22 before `## Later (not MVP)` with checked bullets for links/glossary prefilter/GuidedPath/hub integration/tests/docs.
  - `docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md`: add Order 4 / #7 row with the actual spec review/plan review round counts and results read from `git log --oneline -- <spec/plan path>` (do not copy a guessed number), actual task commit hashes (follow-up docs commit if needed for its own hash), real gate counts (`npm test` files/tests, tsc/lint/build; no .NET change since green full-suite run), REQUIRES-HUMAN none, risks (session-local checklist resets; no persistence). Do not invent numbers; leave code-review status pending for lead follow-up if not yet reviewed.
- [ ] **Step 2: Run full web gates** from `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`. Verify changed files are only `web/src/lib/career-profiles/links.ts` + tests, glossary page/browser + tests, new guided-path component/test, hub component/test, docs (no `.cs`, package, schema/migration/API/AI/consent/privacy changes; `rg -n "localStorage|sessionStorage|apiFetch|fetch\\(" web/src/components/career-profiles/guided-path.tsx` returns nothing; `rg -n "includeQuestion"` n/a). Optionally run Playwright accessibility/glossary/hub specs if stack is available (pre-existing limiter caveat).
- [ ] **Step 3: Commit** `git add docs/DESIGN_SYSTEM.md docs/PRODUCT_SPEC.md GLOSSARY.md docs/DECISION_LOG.md docs/ROADMAP.md docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md && git commit -m "docs(career-profiles): document guided competency path"`; add a small `docs:` follow-up if the handoff row needs the docs commit hash.
