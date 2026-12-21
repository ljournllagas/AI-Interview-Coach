# "What the stronger answer adds" Answer Diff

**Aligned-to:** _pending_

**Tier:** Full · **Status:** draft · **Branch:** feat/learning-top-10-round-2 (from main)

**Goal:** Make stronger/new answers teach explicitly by rendering a deterministic, client-side sentence-level diff between the learner's original answer and the stronger/new answer in report per-question review and Practice Drill views, with clearly labelled Added/Removed/Changed changes (text labels, not colour-only), a short "What the stronger answer adds" summary of added points, safe plain-text rendering and print-friendly presentation, while keeping the full original and stronger answers unchanged and accessible.

Product and domain context: `docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md` §4 item 8; `GLOSSARY.md` (`Evaluation`, `Practice Drill`, `Report`, `Answer`); `docs/DECISION_LOG.md` (D-062 plain-language prompts, D-069 Practice Drills, D-108 rubric explainer); `docs/DESIGN_SYSTEM.md` Interview results/Practice Drills.

**Risk (REQUIRES-HUMAN):** None beyond existing review of report/practice presentation; client-side React text diff only. No backend, schema, migration, persisted data, API contract, AI call, prompt, consent, budget, mastery, Proficiency, review scheduling or Prep Brief change. Optional AI-generated change notes are explicitly out of scope.

## 1. Requirements

**R1 - Deterministic diff helper.** Add `web/src/lib/interviews/answer-diff.ts` exporting:
- `export type AnswerDiffPart = { kind: "same"; text: string } | { kind: "added"; text: string } | { kind: "removed"; text: string } | { kind: "changed"; before: string; after: string };`
- `export type AnswerDiff = { parts: AnswerDiffPart[]; additions: string[]; counts: { added: number; removed: number; changed: number } };`
- `export const MAX_DIFF_INPUT_CHARS = 12000;` and `export const MAX_DIFF_SEGMENTS = 160;` and `export const MAX_DIFF_ADDITIONS = 4;` and `export const MAX_DIFF_ADDITION_CHARS = 160;`.
- `export function diffAnswer(original: string | null | undefined, stronger: string | null | undefined): AnswerDiff | null`.

Behavior:
- Missing/non-string (at runtime), blank-only, or normalized-identical inputs -> `null`. Normalize by replacing CRLF/CR with LF, replacing tabs with a space, collapsing runs of spaces/tabs on each line to one space, trimming each line, dropping empty lines, joining with `\n`, trimming. Line-ending/extra-space/trailing-whitespace-only differences therefore yield `null`.
- If either normalized input length > `MAX_DIFF_INPUT_CHARS` (12000 UTF-16 units) -> `null`. If either segmented list length > `MAX_DIFF_SEGMENTS` -> `null` (cost bound; full answers remain shown by callers).
- Segment by splitting normalized text on `\n+`, then each line on `(?<=[.!?])\s+`, trimming/dropping empties; keep punctuation and original casing; code fences and inline Markdown stay literal text. Empty result -> `null`.
- Compute a longest-common-subsequence diff over segment equality (exact string after normalization). Walk from the start: equal -> `same`; else if `lcs[i+1][j] >= lcs[i][j+1]` -> `removed`; else -> `added` (deterministic tie-break). Within each maximal non-`same` gap, collect the gap's removed and added segments and pair them by index (`min(removed.length, added.length)`) into `changed { before: removed[k], after: added[k] }`, then emit any remaining removed or added segments in order (remaining removed first, then remaining added). If the result has no added/removed/changed items (all same), return `null`.
- `counts`: number of `added`, `removed` and `changed` parts (paired changed counts as one changed, zero added/removed).
- `additions`: ordered texts from `added` parts and `changed.after` parts, at most `MAX_DIFF_ADDITIONS` (4), each trimmed and clipped to `MAX_DIFF_ADDITION_CHARS` (160) code units: if longer, take the first 159 units + `"…"`. Deterministic, no AI.
- Pure and side-effect free; handles any string content including `<script>`/HTML as literal text.

**R2 - Shared presentational component.** Add `web/src/components/interviews/answer-diff.tsx` exporting `AnswerDiffView({ original, stronger, heading = "What the stronger answer adds" }: { original: string | null | undefined; stronger: string | null | undefined; heading?: string })`. Behavior:
- Call `diffAnswer`; render `null` when helper returns `null`.
- Root `<section aria-label={heading} className="flex min-w-0 flex-col gap-2 rounded-tile border border-border bg-background/60 px-3 py-2.5">` with a visible `<h4 className="font-heading text-sm font-semibold text-text-primary">{heading}</h4>`.
- When `additions.length > 0`, render `<ul aria-label="Added points" className="flex flex-col gap-1 text-sm text-text-secondary">` with each addition as `<li>` containing a decorative non-colour-only bullet (`aria-hidden`) and the clipped text (`text-pretty`).
- Render `<ul aria-label="Answer changes" className="flex flex-col gap-1 text-sm">` with one `<li>` per part:
  - `same`: `<li className="break-words whitespace-pre-wrap text-text-secondary">{text}</li>` (no label).
  - `added`: text label `Added` (visible uppercase small badge) plus `whitespace-pre-wrap break-words` text.
  - `removed`: text label `Removed` plus `whitespace-pre-wrap break-words` text.
  - `changed`: text label `Changed`, then visible `Before:` and `After:` labelled lines: before text inside `<del className="break-words whitespace-pre-wrap text-text-secondary">`, after text inside `<ins className="break-words whitespace-pre-wrap text-text-primary no-underline">`; no colour-only meaning (labels always present, `del`/`ins` semantics).
- Styling uses existing tokens: added `border-l-2 border-success bg-success/10 px-2 py-1`, removed `border-l-2 border-danger bg-danger/10 px-2 py-1`, changed `border-l-2 border-warning bg-warning/10 px-2 py-1`. Plain React text only (no `dangerouslySetInnerHTML`, no links/buttons/new state/hooks); print-visible (no `print:hidden`), wraps long text without horizontal overflow (`min-w-0`, `break-words`, `whitespace-pre-wrap`).

**R3 - Report per-question integration.** In `web/src/components/interviews/report-view.tsx`, inside each per-question evaluation's right-hand feedback column (`What worked` / `What to improve` / `Stronger answer` container), after the existing `Stronger answer` section, render `<AnswerDiffView original={answer} stronger={evaluation.improvedAnswer} />` where `answer` is the existing `turns.find(turn => turn.id === evaluation.turnId)?.answer` value (using the existing `hasSubstance` only for the existing stronger-answer block; the diff helper itself suppresses empty/identical/too-long cases). This adds the diff only when both texts exist and differ; it never replaces or alters `Your answer`, `Stronger answer`, `What worked`, `What to improve`, score rows, hints, `Study this gap`, `Re-answer this question`, disclosures, print expansion or copy behavior. Missing turns/missing improved answers/identical answers/punctuation-only stronger answers continue rendering the existing report unchanged (no diff section, no crash).

**R4 - Practice Drill integration.** In `web/src/components/practice/practice-drill-room.tsx`:
- In the evaluated Before-and-after view (`drill.original !== null`), after the existing two-answer grid inside the Before-and-after card, render `<AnswerDiffView original={drill.original?.answer} stronger={drill.answer} heading="What the new answer adds" />` (compares original answer to the learner's new answer; suppresses when identical/missing).
- In the standalone evaluated view (no original), after the existing `Stronger answer` section, render `<AnswerDiffView original={drill.answer} stronger={evaluation.improvedAnswer} />` (compares submitted answer to the improved answer; suppresses when identical/missing).
- Existing original/new answer blocks, dimension comparison, evidence, `Stronger answer`, strengths/weaknesses, buttons and navigation stay unchanged.

**R5 - Tests.**
- Add `web/src/lib/interviews/answer-diff.test.ts` covering: identical -> null; blank/null/undefined/non-string runtime -> null; CRLF vs LF and extra/trailing spaces normalize to identical -> null; single sentence replacement -> `[{kind:"changed", before, after}]`, additions `[after]`, counts `{added:0, removed:0, changed:1}`; added sentence trailing -> same + added, counts added 1, additions includes added text; removed sentence -> removed, counts removed 1, additions empty; same-gap removed+added pair + extra addition -> changed + added pairing order and counts; additions capped at 4 and each clipped to 160 with trailing `…`; normalized input `> 12000` chars -> null; `> 160` segments -> null; multi-line/code-fence and `<script>alert(1)</script>` literal text preserved; deterministic LCS tie-break (`A. B.` vs `A. C. B.` etc. pinned); punctuation-preserving sentence splitting.
- Add `web/src/components/interviews/answer-diff.test.tsx`: renders default/custom heading in `section[aria-label]`, `h4`, `Added points` list, `Answer changes` items with visible `Added`/`Removed`/`Changed`/`Before:`/`After:` labels and `del`/`ins` elements, no button/link, literal `<script>` text renders as text with no injected script element, returns empty for null input/identical/over-cap, no `print:hidden` class on the section.
- Update `web/src/components/interviews/report-view.test.tsx`: add test with turns answer + evaluation improvedAnswer showing the diff section heading, `Changed`/label and summary; identical/missing improved throws no diff; existing full-report/user-answer/stronger-answer/print tests keep passing unchanged (additive assertions only).
- Update `web/src/components/practice/practice-drill-room.test.tsx`: before/after view (`Old answer.` -> `New answer.`) shows `What the new answer adds`, `Changed` labels, `Before:`/`After:`, and `Added points`; standalone evaluated view shows default `What the stronger answer adds` between `New answer.` and `New improved answer.`; identical/missing/over-cap renders no diff; existing tests keep passing unchanged (additive assertions only).

**R6 - Docs and decisions.** Update `docs/DESIGN_SYSTEM.md`: Interview results and Practice Drills sections describe the answer diff (`What the stronger answer adds`/`What the new answer adds`, `Added points` and `Answer changes` lists, visible `Added`/`Removed`/`Changed`/`Before:`/`After:` labels plus `del`/`ins`, muted token tints, plain text no HTML, print-visible, suppressed when empty/identical/over caps). Append `docs/DECISION_LOG.md` D-109 and bump header (`2.18.0 | 22 December 2026` -> `2.19.0 | 22 December 2026`) recording the deterministic client-side sentence-level diff, bounds, integration surfaces and no backend/schema/AI/consent change. Add `docs/ROADMAP.md` `## Phase 21 - "What the stronger answer adds" diff (Done)` after Phase 20 before `## Later (not MVP)` with checked bullets. Add the Order 2 / #8 `Delivery status (Round 2)` row in `docs/HANDOFF_TOP_10_LEARNING_FEATURES_ROUND_2.md` with actual spec/plan rounds, commits, review result, real test counts and risks. No `docs/API_SPEC.md`, `GLOSSARY.md`, schema/migration or privacy change.

## 2. Design

- **Client-only deterministic diff.** A pure LCS over normalized sentence segments in `answer-diff.ts` gives stable additions/removals and paired changes without AI or server work; all input is bounded (12,000 chars, 160 segments) so DP memory/time stay small and very long answers simply keep their existing full-text display.
- **Plain text safety.** The component outputs React text nodes inside semantic lists and `del`/`ins` elements; Markdown/HTML in answers is shown literally (never injected), preserving code fences/whitespace via `whitespace-pre-wrap`.
- **Additive teaching layer.** Report and Practice Drill already show full original and stronger/new answers side by side or stacked; the diff is inserted adjacent to those blocks with visible text labels and light token tints, so colour is never the only cue and printing remains legible. No toggles/hooks are required; both existing full answers stay visible, readable and copyable.
- **Honest summary.** `additions` lists only newly added/changed-to text clipped from the diff; no heuristic weakness mapping or AI annotations are introduced in the MVP.

## 3. Decisions

- Diff granularity is sentence/line segments (with whitespace normalization), not word-level inline markup; paired removed/added segments inside one gap render as one `changed` item with `Before:`/`After:` labelled `del`/`ins` text. (default; matches handoff sentence/paragraph-level suggestion and keeps DOM/screen-reader output simple)
- Bounds: normalize CRLF/spacing, return `null` (render nothing) when either text is blank, normalizes identical, exceeds 12,000 normalized chars or 160 segments; summary lists at most 4 added/changed-after points clipped to 160 chars with ellipsis. Full answers stay rendered by existing views. (default)
- Summary "What the stronger answer adds" derives only from diff added/changed-after segments; no weakness-to-diff matching heuristic or AI-generated change notes. Existing `What to improve` weaknesses remain beside it. (default)
- Diff renders expanded inline whenever available (no toggle/hook state); existing full original and stronger answers remain in their original blocks, satisfying accessibility/print while keeping the change small. (default)
- Heading defaults to `What the stronger answer adds` for report/standalone Practice Drill and is overridden to `What the new answer adds` for the Practice Drill Before-and-after comparison. (default)
- No backend/schema/API/AI/consent/persistence change; no REQUIRES-HUMAN risk beyond presentation review; no new package. (default)

## 4. Out of scope

- Word-level inline token highlighting, side-by-side synchronized scrolling, copy/download of the diff, or diff collapse/expand toggles.
- AI-generated change annotations, weakness mapping/classification heuristics, evaluation prompt/schema/version changes or report regeneration.
- Backend diff endpoints, persistence of viewed state, analytics/logging, or changing stored report/evaluation/answer content.
- Markdown rendering/HTML injection inside diff text, or syntax highlighting of code fences.
- Other surfaces (interview transcript, Prep Brief, Coding Lab) and diffing Prep Bank model answers.

## 5. Verification approach

- Targeted Vitest runs for `answer-diff.test.ts`, `answer-diff.test.tsx`, `report-view.test.tsx`, `practice-drill-room.test.tsx`, then full `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build` from `web/`.
- Root `dotnet test -v:q` confirms unchanged .NET behavior (no backend files changed); Playwright existing report/practice/accessibility flows remain green if the local stack is available (pre-existing 600/min fallback limiter caveat noted in handoff; rerun with `RateLimiting__Fallback__PermitLimit=100000` for full runs).
- Verify no backend/schema/AI/package changes in `git diff --stat main...HEAD`, no `dangerouslySetInnerHTML`, and no new todo/placeholders.
