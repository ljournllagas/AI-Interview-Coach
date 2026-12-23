# Coding Lab Reference-Solution Diff and Guided Debugging (R3-4)

**Tier:** Full · **Status:** approved · **Branch:** feat/r3-coding-diff (from feat/learning-round-3)

**Goal:** After a learner runs a Coding Lab challenge and unlocks the reference solution, they can compare their latest attempt with the reference solution line by line. When a run fails, they get a short debugging checklist for that failure status, not only one sentence. The change is frontend only. It must never reveal hidden tests, expected outputs, harness source, or the reference solution before it is unlocked.

Product and domain context: `docs/HANDOFF_LEARNING_FEATURES_ROUND_3.md` §3 R3-4 and §4; `GLOSSARY.md` (`Coding Lab`); `docs/PRODUCT_SPEC.md` Coding Lab; `web/src/components/coding/coding-lab.tsx`; `web/src/lib/coding/status.ts`, `learning.ts`, `types.ts`.

**Risk (REQUIRES-HUMAN):** hidden-test and solution non-leakage review only. No backend, API, schema, AI, consent or persistence change.

**Autonomy note:** The owner ran this work autonomously and pre-approved recommended answers. The orchestrator made every Decision below, so each one is tagged `(default)`.

## Terms

- **Latest attempt:** the first row of the challenge's attempt history in `CodingLab` state (`history[challenge.key][0]`). A new run prepends its attempt, so this row is always the newest.
- **Code diff:** a line-by-line comparison between the latest attempt code and `CodingSolutionView.referenceSolution`.

## Requirements

**R1 — Pure line-diff helper.**
- A new file `web/src/lib/coding/code-diff.ts` must export `diffCode(attempt: string, reference: string): CodeDiff | null`.
- `CodeDiff` must be `{ lines: CodeDiffLine[]; counts: { added: number; removed: number; same: number } }`.
- `CodeDiffLine` must be `{ kind: "same" | "added" | "removed"; text: string }`. `added` means the line is only in the reference solution. `removed` means the line is only in the attempt.
- The helper must convert `\r\n` and `\r` to `\n`, then remove all leading and trailing lines that are empty or contain only whitespace from each input, then split into lines. Reason: every catalog reference solution ends with `\n`, and the server trims attempt code. Without this rule an identical solution would show one stray `added` line.
- The 400-line cap in this requirement counts lines after this trim.
- The helper must compare lines with trailing spaces and tabs removed. Leading indentation must stay significant, because Python depends on it.
- The helper must keep the attempt's text for `same` and `removed` lines, and the reference's text for `added` lines, with trailing whitespace removed.
- The helper must use a longest-common-subsequence match on lines. Among equal-length matches, it must list a `removed` line before an `added` line at the same position.
- If either input is blank after trimming, the helper must return `null`.
- If either input has more than 400 lines, the helper must return `null`.

**R2 — Compare with reference control.**
- In `coding-lab.tsx`, the Reference solution section must show a `Compare with reference` button only when all these conditions hold:
  - the server has not locked the solution (`solutionLockedByServer[key]` is not `true`);
  - `solutionViews[key]` exists;
  - the latest attempt exists and its `code` is non-blank after trimming.
- The button must use `aria-expanded` and `aria-controls` that point at the diff region.
- The button must toggle the diff open and closed. The diff must start closed.
- `CodingLab` must keep the open state per challenge, keyed by `challenge.key`. Opening the diff for one challenge must not open it for another.
- The open diff must always compare `history[challenge.key][0]`. If a new run prepends an attempt while the diff is open, the diff must show the new latest attempt.
- The button must render below `SolutionContent`, inside the Reference solution section.
- The button must never call an API. It must use only data already in state.

**R3 — Diff rendering is accessible and overflow-safe.**
- The diff region must be a `<section>` with an `h4` heading `Your latest attempt compared with the reference solution`.
- If `diffCode` returns a result, the region must show a summary line under the heading: `Lines only in the reference: {added}. Lines only in your attempt: {removed}. Lines the same: {same}.` This wording needs no singular form.
- All diff lines must render in monospace inside one shared scroll container with `overflow-x-auto`, so long lines do not widen the page.
- The scroll container must be keyboard-focusable, like the existing `SolutionContent` `<pre role="region" tabIndex={0}>`, with the accessible name `Code comparison`.
- Each line must show a visible text marker: `+` for `added`, `-` for `removed`, and a space for `same`.
- Each `added` and `removed` line must also have a screen-reader label: `Only in the reference:` or `Only in your attempt:`. Meaning must not depend on colour only.
- The visible `+` and `-` markers must be `aria-hidden`, so a screen reader reads only the label and the code.
- If `diffCode` returns `null`, the region must show `This code is too long or empty to compare here.` and must show no summary line and no scroll container.

**R4 — Debugging checklist.**
- `web/src/lib/coding/status.ts` must export `codingDebugChecklist(status: string): string[]`.
- The function must return these exact lists:
  - `compile_error`: `Read the first compiler error and fix that line first.`, `Check brackets, semicolons and indentation near the error.`, `Check that the entry point name and signature match the starter code.`
  - `runtime_error`: `Check empty inputs, single-item inputs and null values.`, `Check index bounds in loops and slices.`, `Run the visible examples in your head and find where the code stops.`
  - `timeout`: `Check that every loop and recursion reaches its stop condition.`, `Look for nested loops over the same input and a faster approach.`, `Count how many times the code visits each input item.`
  - `failed`: `Compare your output with each visible example.`, `Test edge cases: empty input, one item, duplicates and the largest values.`, `Check the return type and output format.`
  - any other status: an empty array.
- The checklist must contain only these static strings. It must not insert test names, test messages, expected outputs, compiler output or solution text.

**R5 — Checklist rendering.**
- If the shown result has a non-empty checklist, `coding-lab.tsx` must render it under the existing failure guidance sentence as a list with the heading `Debugging checklist`.
- If the checklist is empty, `coding-lab.tsx` must render no checklist heading or list.
- The existing `codingFailureGuidance` sentence must stay.

**R6 — No other behaviour changes.**
- Solution reveal gating, the reveal confirmation, hints, examples, run tests, history restore (`loadAttempt`), AI feedback and limited mode must work as before.
- The change must add no API call, no request field and no stored data.

**R7 — Docs.**
- `docs/PRODUCT_SPEC.md` must describe Compare with reference and the debugging checklist in the Coding Lab section.
- `docs/DESIGN_SYSTEM.md` must describe the code diff pattern: text markers, screen-reader labels and horizontal scroll.
- The worker must not edit `docs/DECISION_LOG.md`, `GLOSSARY.md` or the handoff. The integrator adds those entries.

## Decisions

- Compare only the latest attempt, not a selected history attempt. Reason: the smallest useful change; `Load` on a history row already lets the learner revisit older code. (default)
- Write a new line-based helper instead of reusing `diffAnswer`. Reason: `diffAnswer` splits prose into sentences and collapses whitespace, which breaks code and Python indentation. (default)
- Ignore trailing whitespace but keep leading indentation. Reason: trailing spaces are noise; indentation carries meaning in Python. (default)
- 400-line cap. Reason: the LCS table stays at about 160,800 cells or fewer, which is fast on mobile; challenge solutions are far shorter. (default)
- Show a unified diff with text markers, not two columns. Reason: it fits narrow screens and screen readers read it in order. (default)
- Keep the existing failure sentence and add the checklist below it. Reason: existing tests and copy stay valid. (default)
- No structural notes beyond the existing explanation and complexity. Reason: `SolutionContent` already shows them next to the diff. (default)

## Out of scope

- Choosing a history attempt to compare.
- Word-level or character-level highlights inside a line.
- Any backend or API change, AI call or new persistence.
- Changes to the solution unlock rules.

## Implementation notes

Tasks in order (each a commit with its tests):

1. **Diff helper (R1).** `web/src/lib/coding/code-diff.ts` and `code-diff.test.ts`: same input; a reference ending in `\n` against the same trimmed attempt gives only `same` lines; added and removed lines; CRLF input; trailing-whitespace-only change is `same`; indentation change is `removed` plus `added`; blank input gives `null`; 401 lines gives `null`; removed is listed before added.
2. **Checklist helper (R4).** `status.ts` and `status.test.ts`: each status returns its exact list; unknown and `passed` return `[]`.
3. **Checklist rendering (R5).** `coding-lab.tsx` and `coding-lab.test.tsx`: failed result shows the heading and items; passed result shows none; the `Debugging checklist` list contains no test name or test message from the result (the result panel above it already shows them, so check the list only).
4. **Compare control and diff view (R2, R3, R6).** `coding-lab.tsx` (a small `CodeCompare` component in the same file) and `coding-lab.test.tsx`: no button before an attempt; no button when locked; no button before the solution loads; button toggles the region; summary counts; markers and screen-reader labels; fallback message for `null`; no extra `fetch` call when the button is used; opening one challenge's diff leaves another challenge closed; a new run while the diff is open shows the new latest attempt.
5. **Docs (R7)** and the full gates.
