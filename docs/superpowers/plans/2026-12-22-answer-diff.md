# "What the stronger answer adds" Answer Diff Implementation Plan

**Aligned-to:** _pending_

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to work through this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first - it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Add a deterministic client-side sentence-level answer diff and shared component, render it beside the report per-question stronger answer and Practice Drill before/after or standalone stronger answer with visible `Added`/`Removed`/`Changed`/`Before:`/`After:` labels and a short `Added points` list, keep existing full answers and behavior unchanged, and leave backend/schema/AI/consent untouched.

**Architecture:** Pure `diffAnswer` in `web/src/lib/interviews/answer-diff.ts` normalizes whitespace/line endings, splits sentences/lines, runs a bounded LCS, pairs gap removals/additions into `changed` items, and derives up to 4 code-point-clipped additions. `AnswerDiffView` in `web/src/components/interviews/answer-diff.tsx` renders plain React text lists/sections (`del`/`ins` for changed pairs); report and Practice Drill mount it gated by their existing `hasSubstance` predicate so punctuation-only values keep current behavior.

**Tech Stack:** Next.js/React client components, TypeScript, Vitest + React Testing Library, existing Tailwind design tokens. No backend/package/schema/AI change.

**Spec:** `docs/superpowers/specs/2026-12-22-answer-diff-design.md`
**Branch:** feat/learning-top-10-round-2 (from main) - final review MERGE_BASE: `git merge-base main HEAD` (if `origin/main` exists and `main` is behind it, use `origin/main`).

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says - append or strike, confirmed with the user - and commit as `spec(answer-diff): rulings reconciled - <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with full "Rulings I made" list in commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- No AI attribution/tool names in commits/code/comments; no workflow/plan/spec/requirement references in code/comments/test names; imperative commit subjects <=72 chars; never push/deploy/merge.
- Commands from `web/`: `npx vitest run <paths>`, `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`. Root: `dotnet test -v:q` only if any .NET file changes (this feature changes none; the full suite was green on the branch backend at feature 1 with 1843 total / 1839 passed / 4 skipped / 0 failed, confirmed after the latest .NET code commit; record that note rather than re-running a 15-minute no-op suite). No new NuGet/npm package.
- No backend, API, schema, migration, persisted data, AI call, prompt, consent, budget, mastery, Proficiency, review scheduling or Prep Brief change. REQUIRES-HUMAN: none (client-side presentation only; render plain React text, no `dangerouslySetInnerHTML`, no interactive controls).
- Helper/component signatures and behavior exactly per spec R1/R2: exported names `diffAnswer`, `AnswerDiff`, `AnswerDiffPart`, constants `MAX_DIFF_INPUT_CHARS = 12000`, `MAX_DIFF_SEGMENTS = 160`, `MAX_DIFF_ADDITIONS = 4`, `MAX_DIFF_ADDITION_CHARS = 160`; `AnswerDiffView({ original, stronger, heading = "What the stronger answer adds" })`.
- Existing test assertions are preserved by retargeting only the now-ambiguous unscoped `getByText` queries to scoped queries (`{ selector: "p" }` or scoped `within`), never weakened or deleted.

## Review Focus

- `diffAnswer` normalization/null rules (blank, runtime non-string, CRLF/spacing-only, identical, >12000 chars, >160 segments) and deterministic LCS tie-break ordering.
- Sentence/line segmentation with punctuation/casing literal text; gap removal/addition pairing into `changed` plus removed-then-added leftovers and exact `counts`.
- `additions` part-order interleaving, max 4 items, 160-code-point clipping with `…` and no split surrogate pair; punctuation-only helper result stays content-agnostic while call sites gate with `hasSubstance`.
- Component accessibility/labels/markup safety/print classes: visible `Added`/`Removed`/`Changed`/`Before:`/`After:`, `del`/`ins`, `Added points`/`Answer changes` lists, removals-only renders heading + changes without Added points, no injected script/links/buttons, muted `/30` borders and `/5` tints.
- Report/Practice integration placement (`AnswerDiffView` sibling immediately after the existing `Stronger answer` `<section>` inside the `hasSubstance` conditional; practice comparison after the two-answer grid with `heading="What the new answer adds"`), punctuation-only/identical/missing suppression, and scoped retargeting of existing exact-text tests.

---

### Task 1: Deterministic answer diff helper and unit tests

**Covers:** R1, R5 (helper tests)

**Files:**
- Add: `web/src/lib/interviews/answer-diff.ts`
- Add: `web/src/lib/interviews/answer-diff.test.ts`

- [ ] **Step 1: Write failing tests** in `web/src/lib/interviews/answer-diff.test.ts` (`import { describe, expect, it } from "vitest"; import { diffAnswer } from "./answer-diff";`). Assertions:
  - null/missing/blank: `diffAnswer(null, "x")`, `diffAnswer("x", undefined)`, `diffAnswer("   ", "x")`, `diffAnswer("x", "")`, and runtime `diffAnswer(42 as never, "x")` all `null`.
  - normalized identical: `diffAnswer("Use   a cache. \r\n", "Use a cache.\n")` is `null`; `diffAnswer("Use a cache.", "Use a cache.")` is `null`.
  - single sentence change: `diffAnswer("Use a cache.", "Add a cache.")` equals `{ parts: [{ kind: "changed", before: "Use a cache.", after: "Add a cache." }], additions: ["Add a cache."], counts: { added: 0, removed: 0, changed: 1 } }`.
  - added sentence: `diffAnswer("Use a cache.", "Use a cache. It lowers latency.")` equals `{ parts: [{ kind: "same", text: "Use a cache." }, { kind: "added", text: "It lowers latency." }], additions: ["It lowers latency."], counts: { added: 1, removed: 0, changed: 0 } }`.
  - removed sentence: `diffAnswer("Use a cache. It lowers latency.", "Use a cache.")` equals `{ parts: [{ kind: "same", text: "Use a cache." }, { kind: "removed", text: "It lowers latency." }], additions: [], counts: { added: 0, removed: 1, changed: 0 } }`.
  - gap pairing + leftovers: `diffAnswer("A. B. End.", "C. End.")` equals `{ parts: [{ kind: "changed", before: "A.", after: "C." }, { kind: "removed", text: "B." }, { kind: "same", text: "End." }], additions: ["C."], counts: { added: 0, removed: 1, changed: 1 } }`; and `diffAnswer("Use a cache. Keep metrics.", "Add a cache. Keep metrics. Log misses.")` equals parts `[changed(Use a cache.->Add a cache.), same(Keep metrics.), added(Log misses.)]`, additions `["Add a cache.", "Log misses."]`, counts `{added:1, removed:0, changed:1}`.
  - part-order additions: `diffAnswer("A. O. B.", "A. X. B. Y.")` equals parts `[same A., changed(O.->X.), same B., added(Y.)]`, additions `["X.", "Y."]`, counts `{added:1, removed:0, changed:2}` (pin exact order changed-after before added).
  - additions cap/clip: `diffAnswer("Start.", "Start. One. Two. Three. Four. Five.")` additions equal `["One.", "Two.", "Three.", "Four."]`; with `const long = "😀".repeat(161) + "."`, `diffAnswer("Start.", "Start. " + long)` additions[0] equals `"😀".repeat(159) + "…"` (160 code points, no lone surrogate).
  - bounds: `diffAnswer("a".repeat(12001), "b")` is `null`; 161-sentence string `Array.from({ length: 161 }, (_, i) => "S" + (i + 1) + ".").join(" ")` vs `"Start."` is `null`.
  - segmentation/literal markup: multi-line input splits on lines and sentence punctuation after `.!?` followed by whitespace (preserve casing/punctuation); `diffAnswer("Use <script>alert(1)</script>.", "Avoid <b>raw</b> HTML.")` returns `changed` whose `before`/`after` retain the literal markup text.
  - LCS tie-break: `diffAnswer("A. B.", "B. A.")` equals `{ parts: [{ kind: "removed", text: "A." }, { kind: "same", text: "B." }, { kind: "added", text: "A." }], additions: ["A."], counts: { added: 1, removed: 1, changed: 0 } }`.
  - content-agnostic punctuation: `diffAnswer("Use a cache.", "…")` equals changed `before: "Use a cache."`, `after: "…"`, additions `["…"]`, counts `{added:0, removed:0, changed:1}`.
- [ ] **Step 2: Run failing test** from `web/`: `npx vitest run src/lib/interviews/answer-diff.test.ts` (module missing).
- [ ] **Step 3: Implement** `web/src/lib/interviews/answer-diff.ts`:
  - Export the types/constants and `diffAnswer` exactly as above.
  - `normalizeText(value)`: `value.replace(/\r\n?/g, "\n")`, split `"\n"`, per line `replace(/[ \t]+/g, " ").trim()`, filter non-empty, join `"\n"`, `.trim()`.
  - `splitSegments(normalized)`: for each `line` of `normalized.split(/\n+/)`, for each part of `line.split(/(?<=[.!?])\s+/)`, trim and push non-empty segments.
  - Validate `typeof original === "string" && typeof stronger === "string"`, normalize both, reject empty, lengths `> MAX_DIFF_INPUT_CHARS`, split each, reject either `length === 0 || length > MAX_DIFF_SEGMENTS`.
  - Compute suffix LCS DP (`dp[i][j] = keys equal ? dp[i+1][j+1] + 1 : max(dp[i+1][j], dp[i][j+1])`), walk from `(0,0)`: equal -> `{kind:"same", text: a[i]}` advance both; else `dp[i+1][j] >= dp[i][j+1]` -> `removed` (advance i) else `added` (advance j); append remaining removed/added. Group maximal non-`same` runs: gather run removed and added arrays in order, emit paired `changed {before: removed[k], after: added[k]}` for `k < min(lengths)`, then remaining removed, then remaining added. Keep `same` entries.
  - If counts of added/removed/changed are all zero return `null`. `additions`: one pass over `parts`, push `part.text` for `added` or `part.after` for `changed` until 4, mapping through code-point clip `Array.from(text)` -> if length > 160 then `points.slice(0, 159).join("") + "…"` else text. Note segments are already trimmed by splitter; still trim in clip.
- [ ] **Step 4: Run tests** `npx vitest run src/lib/interviews/answer-diff.test.ts` and `npx tsc --noEmit` from `web/`.
- [ ] **Step 5: Commit** `git add web/src/lib/interviews/answer-diff.ts web/src/lib/interviews/answer-diff.test.ts && git commit -m "feat(answers): add deterministic answer diff helper"`.

---

### Task 2: Answer diff component and component tests

**Covers:** R2, R5 (component tests)

**Files:**
- Add: `web/src/components/interviews/answer-diff.tsx`
- Add: `web/src/components/interviews/answer-diff.test.tsx`

- [ ] **Step 1: Write failing tests** in `web/src/components/interviews/answer-diff.test.tsx` (`// @vitest-environment jsdom`, `render`, `screen`, `cleanup`, `afterEach`, `diffAnswer` not needed). Assertions:
  - Default heading + changed: `render(<AnswerDiffView original="Keep. Old." stronger="Keep. New." />)` -> `section` with `aria-label="What the stronger answer adds"`, heading level 4 text same, `screen.getByRole("list", { name: "Added points" })` with item `"New."`, `screen.getByRole("list", { name: "Answer changes" })` items text include `"Changed"`, `"Before:"`, `"Old."`, `"After:"`, `"New."`; a `<del>` containing `"Old."` and an `<ins>` containing `"New."`; no `button` or `link`; the changed `<li>` (`screen.getByText("Changed").closest("li")`) `className` contains `border-warning/30` and `bg-warning/5`; root `section` `className` does not contain `print:hidden` and contains `bg-background/60`.
  - Custom heading: `heading="What the new answer adds"` renders `aria-label` and `h4` with that text.
  - Added item: `original="Keep."`, `stronger="Keep. Extra."` -> `Added` label visible, `Added points` item `"Extra."`; the added `<li>` (`screen.getByText("Added").closest("li")`) `className` contains `border-success/30` and `bg-success/5`.
  - Removed-only: `original="Keep. Drop."`, `stronger="Keep."` -> heading + `Answer changes` show visible `Removed` and `"Drop."`, the removed `<li>` (`screen.getByText("Removed").closest("li")`) `className` contains `border-danger/30` and `bg-danger/5`, and `screen.queryByRole("list", { name: "Added points" })` is null.
  - Null cases: identical strings, blank/missing strings, over-limit >12000 chars render nothing (`container.firstChild` null).
  - Literal markup: `original="<script>alert(1)</script>."`, `stronger="<img src=x onerror=alert(1)>."` renders text nodes, `container.querySelector("script")` and `container.querySelector("img")` are null.
- [ ] **Step 2: Run failing test** `npx vitest run src/components/interviews/answer-diff.test.tsx`.
- [ ] **Step 3: Implement** `web/src/components/interviews/answer-diff.tsx`:
  - Import `diffAnswer` from `@/lib/interviews/answer-diff`.
  - Export `AnswerDiffView` with props exactly as spec; compute `const diff = diffAnswer(original, stronger); if (diff === null) return null;`.
  - Return `<section aria-label={heading} className="flex min-w-0 flex-col gap-2 rounded-tile border border-border bg-background/60 px-3 py-2.5">` containing `<h4 className="font-heading text-sm font-semibold text-text-primary">{heading}</h4>`, then additions list when `diff.additions.length > 0`:
    `<ul aria-label="Added points" className="flex flex-col gap-1 text-sm text-text-secondary">` with `<li key={`${index}-${addition}`} className="flex gap-2"><span aria-hidden className="mt-1.5 size-1.5 shrink-0 rounded-full bg-primary" /><span className="break-words text-pretty">{addition}</span></li>`, then `<ul aria-label="Answer changes" className="flex flex-col gap-1 text-sm">` mapping `diff.parts`:
    - `same`: `<li key={...} className="break-words whitespace-pre-wrap text-text-secondary">{part.text}</li>`
    - `added`: `<li key={...} className="flex flex-wrap items-baseline gap-2 rounded-field border-l-2 border-success/30 bg-success/5 px-2 py-1"><span className="shrink-0 text-xs font-semibold tracking-[0.12em] text-success uppercase">Added</span><span className="min-w-0 break-words whitespace-pre-wrap text-text-primary">{part.text}</span></li>`
    - `removed`: same structure with `border-danger/30 bg-danger/5`, `text-danger`, `Removed`, text `text-text-secondary`.
    - `changed`: `<li key={...} className="flex flex-col gap-1 rounded-field border-l-2 border-warning/30 bg-warning/5 px-2 py-1"><span className="text-xs font-semibold tracking-[0.12em] text-warning uppercase">Changed</span><div className="flex flex-col gap-0.5"><p><span className="font-semibold text-text-primary">Before: </span><del className="break-words whitespace-pre-wrap text-text-secondary">{part.before}</del></p><p><span className="font-semibold text-text-primary">After: </span><ins className="break-words whitespace-pre-wrap text-text-primary no-underline">{part.after}</ins></p></div></li>`.
    Use stable index keys `part-${index}` (parts list is static per render).
- [ ] **Step 4: Run tests** `npx vitest run src/components/interviews/answer-diff.test.tsx src/lib/interviews/answer-diff.test.ts` and `npx tsc --noEmit`.
- [ ] **Step 5: Commit** `git add web/src/components/interviews/answer-diff.tsx web/src/components/interviews/answer-diff.test.tsx && git commit -m "feat(answers): add answer diff component"`.

---

### Task 3: Report integration and scoped existing test queries

**Covers:** R3, R5 (report tests)

**Files:**
- Modify: `web/src/components/interviews/report-view.tsx`
- Modify: `web/src/components/interviews/report-view.test.tsx`

- [ ] **Step 1: Write failing assertions** in `report-view.test.tsx`:
  - Add `it("renders_stronger_answer_diff_when_original_answer_differs", ...)`: render `report()` with `turns: [turn({ answer: "I chose a read replica for reporting reads." })]` (evaluation default answer differs from improved `"Mention the read replica lag."`). Assert `screen.getByRole("region", { name: "What the stronger answer adds" })` exists, `screen.getByRole("list", { name: "Added points" })` exists, `screen.getByRole("list", { name: "Answer changes" })` contains `"Changed"` label, `del` with original, `ins` with improved; existing other sections still present.
  - Add `it("omits_answer_diff_for_punctuation_only_missing_or_identical_improved_answers", ...)`: (a) evaluation `improvedAnswer: "…"` with real turn answer renders no `What the stronger answer adds` heading/region and no `Added points`; (b) default evaluation with turn answer equal to improved `"Mention the read replica lag."` renders no diff region; (c) missing improved (empty) renders no diff; existing `hides_a_punctuation_only_improved_answer` test stays.
  - Retarget the existing `shows_the_user_answer_as_its_own_block` assertion: `screen.getByText("I chose a read replica for reporting reads.", { selector: "p" })` (the original blockquote text; diff now also renders the same string in `<del>`), keep `.closest("blockquote")` and existing assertions.
- [ ] **Step 2: Run failing tests** `npx vitest run src/components/interviews/report-view.test.tsx`.
- [ ] **Step 3: Implement** in `report-view.tsx`:
  - Import `AnswerDiffView` from `./answer-diff`.
  - Replace the existing right-column `{hasSubstance(evaluation.improvedAnswer) && (<section ...>Stronger answer...</section>)}` block with `{hasSubstance(evaluation.improvedAnswer) && (<><section ...>Stronger answer...</section>{hasSubstance(answer) && (<AnswerDiffView original={answer} stronger={evaluation.improvedAnswer} />)}</>)}` (verify `answer` variable is in scope inside the `report.evaluations.map` callback; it is defined at the top of the callback as `turns.find(...)?.answer`). Keep the existing section markup/text/classes unchanged.
  - If any other existing unscoped `getByText` in `report-view.test.tsx` fails because both the existing answer block and the new diff match the same literal, retarget only that query with `{ selector: "p" }`/`within` while preserving its original assertions (do not weaken or remove predicates).
- [ ] **Step 4: Run tests** `npx vitest run src/components/interviews/report-view.test.tsx` and `npx tsc --noEmit`.
- [ ] **Step 5: Commit** `git add web/src/components/interviews/report-view.tsx web/src/components/interviews/report-view.test.tsx && git commit -m "feat(report): show stronger answer diff per question"`.

---

### Task 4: Practice Drill integration and scoped existing test queries

**Covers:** R4, R5 (Practice Drill tests)

**Files:**
- Modify: `web/src/components/practice/practice-drill-room.tsx`
- Modify: `web/src/components/practice/practice-drill-room.test.tsx`

- [ ] **Step 1: Write failing assertions** in `practice-drill-room.test.tsx`:
  - Add `it("before_and_after_shows_new_answer_diff", ...)`: render `comparedDrill()`; assert region `What the new answer adds` exists with `Changed`/`Before:`/`After:`/`Added points`, `del` `"Old answer."`, `ins` `"New answer."`; existing original/new answer sections still present.
  - Add `it("standalone_evaluated_drill_shows_stronger_answer_diff", ...)`: render `evaluatedDrill({ original: null })` with default no original and answer `"New answer."` vs improved `"New improved answer."`; assert region `What the stronger answer adds` exists, appears in DOM after the existing `Stronger answer` section heading (`compareDocumentPosition`), contains `Changed`/`del`/`ins`, and existing score list still present.
  - Add `it("omits_answer_diff_for_empty_identical_or_punctuation_only_answers", ...)`: before/after with new answer punctuation-only `"…"` or equal to original `"Old answer."` renders no diff region; standalone with improved `"…"` or answer equal to improved renders no diff region.
  - Retarget existing now-ambiguous queries with preserved assertions: `screen.getByText("Old answer.", { selector: "p" })` and `screen.getByText("New answer.", { selector: "p" })` in the Before-and-after test (around line 315-316), and `screen.getByText("New answer.", { selector: "p" })` in the standalone test (around line 689). Keep the existing punctuation-only-hidden assertions `queryByText("Old answer.")` null (not in diff since diff omitted when original absent/punctuation). If any other unscoped query fails, scope it to the existing answer `<p>`/section without weakening.
- [ ] **Step 2: Run failing tests** `npx vitest run src/components/practice/practice-drill-room.test.tsx`.
- [ ] **Step 3: Implement** in `practice-drill-room.tsx`:
  - Import `AnswerDiffView` from `@/components/interviews/answer-diff`.
  - In the `drill.original !== null` Before-and-after branch, after the `<div className="grid gap-4 md:grid-cols-2">` original/new answer grid and before closing `</CardContent>`, add:
    `{hasSubstance(drill.original?.answer) && hasSubstance(drill.answer) && (<AnswerDiffView original={drill.original?.answer} stronger={drill.answer} heading="What the new answer adds" />)}`
  - In the standalone evaluated branch (`drill.original === null`), replace the existing `{hasSubstance(evaluation.improvedAnswer) && (<section ...>Stronger answer...</section>)}` block with a fragment containing the unchanged section followed by `{hasSubstance(drill.answer) && (<AnswerDiffView original={drill.answer} stronger={evaluation.improvedAnswer} />)}` inside the same `hasSubstance(evaluation.improvedAnswer)` conditional (sibling, never nested).
- [ ] **Step 4: Run tests** `npx vitest run src/components/practice/practice-drill-room.test.tsx` and `npx tsc --noEmit`.
- [ ] **Step 5: Commit** `git add web/src/components/practice/practice-drill-room.tsx web/src/components/practice/practice-drill-room.test.tsx && git commit -m "feat(practice): show answer diff on drill results"`.

---

### Task 5: Documentation, decision log, handoff row and full web gates

**Covers:** R6, R1–R5 verification

**Files:**
- Modify: `docs/DESIGN_SYSTEM.md`
- Modify: `docs/DECISION_LOG.md`
- Modify: `docs/ROADMAP.md`
- Modify: `docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md`

- [ ] **Step 1: Update docs**:
  - `docs/DESIGN_SYSTEM.md`: add to Interview results and Practice Drills bullets: answer diff headings (`What the stronger answer adds`/`What the new answer adds`), lists `Added points` (`aria-label`) with up to 4 blurred clipped points and `Answer changes` (`aria-label`), visible labels `Added`/`Removed`/`Changed`/`Before:`/`After:` with `del`/`ins` for changed pairs, muted tints (`border-success/30 bg-success/5`, `border-danger/30 bg-danger/5`, `border-warning/30 bg-warning/5`), plain React text only, print-visible, omitted for missing/blank/identical/punctuation-only (`hasSubstance`) or over 12,000 chars/160 segments, report diff after `Stronger answer`; existing original/stronger blocks unchanged.
  - `docs/DECISION_LOG.md`: append `| D-109 | "What the stronger answer adds" answer diff | ... |` after D-108 summarizing `diffAnswer` (normalization, LCS tie-break, gap pairing, counts, part-order additions, max 4 clipped 160 code points, bounds 12000 chars/160 segments), `AnswerDiffView` markup/labels/tints, report and Practice Drill call sites with `hasSubstance` gating and sibling placement, no backend/schema/API/AI/consent/persistence/package change, REQUIRES-HUMAN none; bump header to `**Version:** 2.19.0 | **Date:** 22 December 2026`.
  - `docs/ROADMAP.md`: add `## Phase 21 - "What the stronger answer adds" diff (Done)` after Phase 20 before `## Later (not MVP)` with checked bullets for helper/component, report + practice integration, tests and docs.
  - `docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md`: add row `| 2 | 8 | "What the stronger answer adds" diff | Done | <spec path> (<actual spec review rounds from git log or the round markers, blockers/0>) · <plan path> (<actual plan review rounds, blockers/0>) | <actual Task 1-4 commit short hashes> | Code review <actual result>; gates: `npm test`: <actual files/tests passed>; `npx tsc --noEmit`, `npm run lint`, `npm run build` pass; .NET backend unchanged since the green full-suite run (1843 total / 1839 passed / 4 skipped / 0 failed); no schema/API/AI/consent change; REQUIRES-HUMAN: none (client-side presentation); risks: diff is sentence-level and over-cap/identical answers show no diff. |`. Read actual spec review rounds (spec log: draft + 3 review commits, cleared round 3 with 0 blockers; plan review rounds from `git log --oneline -- docs/superpowers/plans/2026-12-22-answer-diff.md`) and real commit hashes/counts from the run; never copy literal placeholder numbers.
- [ ] **Step 2: Run full gates** from `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`. Confirm both committed and pending working-tree changes (`git status --short` and `git diff --name-only $(git merge-base main HEAD)..HEAD`) are limited to `web/src/lib/interviews/answer-diff.ts`, `web/src/components/interviews/answer-diff.tsx`, their tests, `web/src/components/interviews/report-view.tsx` + test, `web/src/components/practice/practice-drill-room.tsx` + test, and the four docs in Task 5 (no `.cs`, migrations, package files, API schema, GLOSSARY, privacy/consent changes); confirm `rg -n "dangerouslySetInnerHTML" web/src/components/interviews/answer-diff.tsx` returns nothing. Root full `dotnet test -v:q` is not required again because no backend file changed since the green full suite (record that evidence); if any backend file was touched unexpectedly, run it and record the real summary.
- [ ] **Step 3: Commit** `git add docs/DESIGN_SYSTEM.md docs/DECISION_LOG.md docs/ROADMAP.md docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md && git commit -m "docs(answer-diff): document stronger answer diff"`; if needed, follow up with `docs(answer-diff): record answer diff commits` for the real hashes/counts.
