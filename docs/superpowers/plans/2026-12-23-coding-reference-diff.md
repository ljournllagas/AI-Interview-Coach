# Coding Lab Reference-Solution Diff and Guided Debugging Implementation Plan

**Status:** reviewed

**Spec:** `docs/superpowers/specs/2026-12-23-coding-reference-diff-design.md`

> To execute or resume this plan, invoke /planning.

**Goal:** Let a learner compare their latest Coding Lab attempt with the unlocked reference solution line by line, and show a static debugging checklist for each failure status.

**Architecture:** A pure helper `diffCode` in `web/src/lib/coding/code-diff.ts` computes a line LCS diff. A pure helper `codingDebugChecklist` in `status.ts` returns static lists. `coding-lab.tsx` renders the checklist under the existing failure sentence, and a small `CodeCompare` component (same file) under `SolutionContent`. Frontend only; no API call.

## Global Constraints

- Frontend only. No backend, API, request field, stored data, AI or consent change (R6).
- The checklist and the diff must never show hidden tests, expected outputs, harness source, or the reference solution before unlock.
- Copy must match the spec exactly. Copy the strings from the spec's R2–R5; do not paraphrase.
- Do not edit `docs/DECISION_LOG.md`, `GLOSSARY.md` or `docs/HANDOFF_LEARNING_FEATURES_ROUND_3.md` (R7).
- One task, one commit, with its tests in the same commit. Commit subject: `task N: <summary>`.
- Gates before the last commit: from `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`; from repo root: `dotnet test -v:q`.
- Never weaken or delete an existing test.

## Choices

- `CodeCompare` is a function component in `coding-lab.tsx`, not a new file. Reason: the spec puts it in the same file; it is used once.
- Open state lives in `CodingLab` as `const [compareOpen, setCompareOpen] = useState<Record<string, boolean>>({})`, keyed by `challenge.key`. Reason: R2 requires per-challenge state that survives switching challenges.
- The diff region id is `code-compare-${challenge.key}`. Reason: `aria-controls` needs a stable unique id.
- `diffCode` is called during render with `useMemo` keyed on the latest attempt code and the reference solution. Reason: R2 requires that a new run shows the new latest attempt without extra state.

## Review Focus

- A reference solution ending in `\n` against the same trimmed attempt must give zero `added` and zero `removed` lines (Task 1).
- The button must not render while the server locks the solution or before `solutionViews[key]` exists (Task 4).
- The checklist list must contain no test name or test message from the result (Task 3).
- Using the button must make no `apiFetch` call (Task 4).
- An indentation-only change in Python must show as `removed` plus `added` (Task 1).

### Task 1: Line-diff helper

**Covers:** R1

**Files:**
- Create: `web/src/lib/coding/code-diff.ts`
- Test: `web/src/lib/coding/code-diff.test.ts`

**Interfaces:**
- Produces:
  ```ts
  export type CodeDiffLine = { kind: "same" | "added" | "removed"; text: string };
  export type CodeDiff = { lines: CodeDiffLine[]; counts: { added: number; removed: number; same: number } };
  export function diffCode(attempt: string, reference: string): CodeDiff | null;
  ```

- [ ] **Step 1: Write the failing tests** in `code-diff.test.ts` (Vitest, `describe("diffCode")`):

```ts
expect(diffCode("a\nb", "a\nb")).toEqual({
  lines: [{ kind: "same", text: "a" }, { kind: "same", text: "b" }],
  counts: { added: 0, removed: 0, same: 2 },
});
// reference ends in \n, attempt trimmed: no stray line
expect(diffCode("def f():\n    return 1", "def f():\n    return 1\n")!.counts).toEqual({ added: 0, removed: 0, same: 2 });
// leading/trailing whitespace-only lines are trimmed
expect(diffCode("\n  \na\n\t\n", "a")!.counts).toEqual({ added: 0, removed: 0, same: 1 });
// added and removed; removed listed before added at the same position
expect(diffCode("a\nx\nc", "a\ny\nc")!.lines).toEqual([
  { kind: "same", text: "a" },
  { kind: "removed", text: "x" },
  { kind: "added", text: "y" },
  { kind: "same", text: "c" },
]);
// CRLF and CR
expect(diffCode("a\r\nb", "a\rb")!.counts).toEqual({ added: 0, removed: 0, same: 2 });
// trailing whitespace ignored; text has it stripped
expect(diffCode("a  \t\nb", "a\nb")!.lines[0]).toEqual({ kind: "same", text: "a" });
// indentation is significant
expect(diffCode("if x:\n  y", "if x:\n    y")!.lines).toEqual([
  { kind: "same", text: "if x:" },
  { kind: "removed", text: "  y" },
  { kind: "added", text: "    y" },
]);
// leftover tail
expect(diffCode("a", "a\nb")!.counts).toEqual({ added: 1, removed: 0, same: 1 });
expect(diffCode("a\nb", "a")!.counts).toEqual({ added: 0, removed: 1, same: 1 });
// blank
expect(diffCode("", "a")).toBeNull();
expect(diffCode("a", "  \n\t")).toBeNull();
// cap: 400 ok, 401 null (counted after trim)
const lines = (n: number) => Array.from({ length: n }, (_, i) => `l${i}`).join("\n");
expect(diffCode(lines(400), lines(400))).not.toBeNull();
expect(diffCode(lines(401), "a")).toBeNull();
expect(diffCode("a", lines(401))).toBeNull();
expect(diffCode(`\n\n${lines(400)}\n\n`, "a")).not.toBeNull();
```

- [ ] **Step 2: See it fail.** From `web/`: `npx vitest run src/lib/coding/code-diff.test.ts`. Expected: FAIL (module not found).
- [ ] **Step 3: Implement** `diffCode` in `web/src/lib/coding/code-diff.ts`:
  - normalize `\r\n` then `\r` to `\n`; split on `\n`; strip trailing spaces and tabs from each line (`/[ \t]+$/`); drop leading and trailing lines that are empty after `trim()`;
  - return `null` if either list is empty or longer than 400;
  - build a suffix LCS table: `dp[i][j]` is the LCS length of `attempt[i..]` and `reference[j..]` (one `Int32Array` per row, size `(n+1) x (m+1)`); walk forward from `i = 0, j = 0`: equal lines emit `same`; otherwise, if `dp[i+1][j] >= dp[i][j+1]`, emit `removed` (advance `i`), else emit `added` (advance `j`); when one list runs out, emit the remaining attempt lines as `removed` and the remaining reference lines as `added`; so that when the attempt line and reference line differ and both directions tie, emit `removed` (advance the attempt index) before `added`;
  - `same` and `removed` take the attempt text; `added` takes the reference text;
  - count each kind.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS.

### Task 2: Debugging checklist helper

**Covers:** R4

**Files:**
- Modify: `web/src/lib/coding/status.ts`
- Test: `web/src/lib/coding/status.test.ts`

**Interfaces:**
- Produces: `export function codingDebugChecklist(status: string): string[]`

- [ ] **Step 1: Write the failing test** `describe("codingDebugChecklist")` with `it.each` over:

```ts
["compile_error", ["Read the first compiler error and fix that line first.", "Check brackets, semicolons and indentation near the error.", "Check that the entry point name and signature match the starter code."]],
["runtime_error", ["Check empty inputs, single-item inputs and null values.", "Check index bounds in loops and slices.", "Run the visible examples in your head and find where the code stops."]],
["timeout", ["Check that every loop and recursion reaches its stop condition.", "Look for nested loops over the same input and a faster approach.", "Count how many times the code visits each input item."]],
["failed", ["Compare your output with each visible example.", "Test edge cases: empty input, one item, duplicates and the largest values.", "Check the return type and output format."]],
["passed", []],
["unexpected", []],
// expect(codingDebugChecklist(status)).toEqual(expected)
```

  Also assert that two calls return arrays that are not the same object, so a caller cannot mutate the shared list (`expect(codingDebugChecklist("failed")).not.toBe(codingDebugChecklist("failed"))`).
- [ ] **Step 2: See it fail.** `npx vitest run src/lib/coding/status.test.ts`. Expected: FAIL (`codingDebugChecklist` is not exported).
- [ ] **Step 3: Implement** `codingDebugChecklist` with a `switch` that returns a new array literal for each case and `[]` by default.
- [ ] **Step 4: See it pass.** Same command. Expected: PASS.

### Task 3: Checklist rendering

**Covers:** R5

**Files:**
- Modify: `web/src/components/coding/coding-lab.tsx` (where `codingFailureGuidance` renders, about lines 887–888)
- Test: `web/src/components/coding/coding-lab.test.tsx`

**Interfaces:**
- Consumes: `codingDebugChecklist(status: string): string[]` from Task 2.

- [ ] **Step 1: Write the failing tests** in the `CodingLab` describe, using the file's existing `installApiMock`, `attempt` and `challenges` helpers:
  - `"shows a debugging checklist under failure guidance for a failed run"`: mock a run returning `attempt({ status: "failed", passedTests: 1, totalTests: 2, tests: [{ name: "hidden-ish name", passed: false, message: "expected 3 got 4" }] })`. Click `Run tests for Distinct values in order`. Expect `await screen.findByRole("heading", { name: "Debugging checklist" })`. Get the list that follows the heading (give the `<ul>` `aria-labelledby` pointing at the heading id, and query `screen.getByRole("list", { name: "Debugging checklist" })`). Expect its `listitem` texts to equal the 3 `failed` strings. Expect `within(list).queryByText(/hidden-ish name|expected 3 got 4/)` to be `null`. Expect the existing guidance sentence still to render.
  - `"does not show a debugging checklist for a passed run"`: run returning `attempt()` (passed); after `await screen.findByText("Time complexity")`, expect `screen.queryByRole("heading", { name: "Debugging checklist" })` to be `null`.
- [ ] **Step 2: See it fail.** `npx vitest run src/components/coding/coding-lab.test.tsx -t "debugging checklist"`. Expected: FAIL (heading not found).
- [ ] **Step 3: Implement.** Under the existing guidance `<p>`, when `codingDebugChecklist(result.status)` is non-empty, render an `h4` with `id={`debug-checklist-${challenge.key}`}` and text `Debugging checklist` (do not call `useId()` or any hook there: that code runs inside an inline render function after an early return, so a hook breaks the rules of hooks), then `<ul aria-labelledby={id}>` with one `<li>` per string. Follow the file's existing list and heading classes. Render nothing when the list is empty.
- [ ] **Step 4: See it pass.** Same command, then the whole file. Expected: PASS.

### Task 4: Compare control and diff view

**Covers:** R2, R3, R6

**Files:**
- Modify: `web/src/components/coding/coding-lab.tsx`
- Test: `web/src/components/coding/coding-lab.test.tsx`

**Interfaces:**
- Consumes: `diffCode`, `CodeDiff` from Task 1.
- Produces (file-local): `function CodeCompare({ id, attemptCode, referenceSolution }: { id: string; attemptCode: string; referenceSolution: string })`.

- [ ] **Step 1: Write the failing tests** (`describe("Compare with reference")` inside the `CodingLab` describe; use `initialHistory` with `historyItem({ status: "passed", code: ... })` so the solution auto-loads through `installApiMock`, as the existing "auto-loads the reference solution" test does). Take the reference text from the file's `solutionView(key)` helper.
  1. No button before an attempt: render without history; expect `queryByRole("button", { name: "Compare with reference" })` to be `null`.
  2. No button when the server locks the solution: reuse the 403 setup from `"shows loading, error, retry and maps a locked 403 response"`; expect no button.
  3. No button before the solution loads: with passed history and a solution mock that never resolves (`new Promise(() => {})`), expect no button.
  4. No button when the latest attempt code is blank after trim: `initialHistory={{ "distinct-in-order": [historyItem({ status: "passed", code: "  " })] }}`; first `await screen.findByRole("region", { name: "Reference solution code" })`, then expect no `Compare with reference` button.
  5. Toggle: button starts with `aria-expanded="false"`, its `aria-controls` equals the region id, the region is absent; click → `aria-expanded="true"` and `getByRole("region", { name: "Your latest attempt compared with the reference solution" })` exists (give the `<section>` `aria-labelledby` its `h4`); click again → closed.
  6. Summary and lines: `installApiMock(() => attempt(), (key) => ({ ...solutionView(key), referenceSolution: "a\nb" }))` and `initialHistory={{ "distinct-in-order": [historyItem({ status: "passed", code: "a\nc" })] }}`; open the diff; expect the exact text `Lines only in the reference: 1. Lines only in your attempt: 1. Lines the same: 1.`; expect `getByRole("region", { name: "Code comparison" })` to have `tabIndex` 0 and class `overflow-x-auto`; expect the text `Only in the reference:` and `Only in your attempt:` to be present; expect each `+`/`-` marker element to have `aria-hidden="true"`.
  7. Fallback: attempt code of 401 lines; expect `This code is too long or empty to compare here.` and no `Code comparison` region and no `Lines only in the reference` text.
  8. No API call: record `apiFetchMock.mock.calls.length` after the solution loads; click the button twice; expect the count unchanged.
  9. Per-challenge state: give both challenges passed history: `initialHistory={{ "distinct-in-order": [historyItem({ status: "passed" })], "top-k-tokens": [historyItem({ id: "attempt-b", challengeKey: "top-k-tokens", status: "passed" })] }}`. Open the diff for `distinct-in-order`. Switch to `top-k-tokens` (same switch mechanism as the first test in the file). Wait for its `Compare with reference` button and expect `aria-expanded="false"` and no comparison region. Switch back; expect the `distinct-in-order` button to have `aria-expanded="true"` and its region present.
  10. Recompute after a run: `initialHistory={{ "distinct-in-order": [historyItem({ status: "passed" })] }}` (code `history code`); open the diff; expect `Lines only in the reference: 1. Lines only in your attempt: 1. Lines the same: 0.`. Change the editor text to `reference code for distinct-in-order` (same editor mechanism as the "shows the new attempt in history immediately" test). Run tests with the mock returning `attempt({ id: "fresh-1" })` (`CodingAttemptView` has no `code` field; `run` stores the trimmed editor draft as the history code). Expect `Lines only in the reference: 0. Lines only in your attempt: 0. Lines the same: 1.` while the diff stays open.
- [ ] **Step 2: See it fail.** `npx vitest run src/components/coding/coding-lab.test.tsx -t "Compare with reference"`. Expected: FAIL (button not found).
- [ ] **Step 3: Implement.**
  - Add `compareOpen` state (see Choices). In the challenge render, compute `latest = history[challenge.key]?.[0]`, `open = compareOpen[challenge.key] === true`, `compareId = `code-compare-${challenge.key}``, and toggle with `setCompareOpen((prev) => ({ ...prev, [challenge.key]: !prev[challenge.key] }))`.
  - Render the button and diff once, at the end of the Reference solution section after its existing ternary chain (not at both `SolutionContent` sites), when `solutionLockedByServer[challenge.key] !== true && solutionViews[challenge.key] && latest?.code?.trim()`: `<Button type="button" variant="outline" size="sm" className="min-h-11 w-fit" aria-expanded={open} aria-controls={compareId} onClick={toggle}>Compare with reference</Button>` (as the Retry button does); when open, render `<CodeCompare id={compareId} attemptCode={latest.code} referenceSolution={solutionViews[challenge.key].referenceSolution} />`.
  - `CodeCompare` is a top-level component, so hooks are allowed in it: `const headingId = useId();` and `useMemo(() => diffCode(attemptCode, referenceSolution), [attemptCode, referenceSolution])`; render `<section id={id} aria-labelledby={headingId}>` with `h4` `Your latest attempt compared with the reference solution`; if `null`, one `<p>` with the fallback text only; else the summary `<p>` and `<div role="region" aria-label="Code comparison" tabIndex={0} className="min-w-0 overflow-x-auto rounded-field border border-border bg-background p-3 font-mono text-xs text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">` with one row per line: `<span aria-hidden="true">{"+" | "-" | " "}</span>`, for added/removed a `<span className="sr-only">Only in the reference: </span>` or `Only in your attempt: `, then the text in a `whitespace-pre` span. Give `added` rows `bg-success/10` and `removed` rows `bg-danger/10`, in addition to the markers.
- [ ] **Step 4: See it pass.** Same command, then `npx vitest run src/components/coding`. Expected: PASS, including all pre-existing tests.

### Task 5: Docs and gates

**Covers:** R7

**Files:**
- Modify: `docs/PRODUCT_SPEC.md` (Coding Lab section), `docs/DESIGN_SYSTEM.md`

- [ ] **Step 1:** In `docs/PRODUCT_SPEC.md` Coding Lab, add one paragraph: after the reference solution is unlocked and an attempt exists, `Compare with reference` shows a line diff of the latest attempt against the reference solution (trailing whitespace ignored, indentation significant, 400-line cap); a failed, compile-error, runtime-error or timeout run shows a static `Debugging checklist` under the failure sentence. No API call, no hidden test data.
- [ ] **Step 2:** In `docs/DESIGN_SYSTEM.md`, under `### Coding Lab`, add a "Code diff" entry: unified diff, visible `+`/`-` markers that are `aria-hidden`, screen-reader labels `Only in the reference:` and `Only in your attempt:`, colour never the only signal, one keyboard-focusable `overflow-x-auto` monospace region named `Code comparison`.
- [ ] **Step 3: Run the gates.** From `web/`: `npm test`, `npx tsc --noEmit`, `npm run lint`, `npm run build`. From repo root: `dotnet test -v:q`. Expected: all pass. Commit `task 5: document code diff and debugging checklist`.
