export type AnswerDiffPart =
  | { kind: "same"; text: string }
  | { kind: "added"; text: string }
  | { kind: "removed"; text: string }
  | { kind: "changed"; before: string; after: string };

export type AnswerDiff = {
  parts: AnswerDiffPart[];
  additions: string[];
  counts: { added: number; removed: number; changed: number };
};

export const MAX_DIFF_INPUT_CHARS = 12000;
export const MAX_DIFF_SEGMENTS = 160;
export const MAX_DIFF_ADDITIONS = 4;
export const MAX_DIFF_ADDITION_CHARS = 160;

function normalizeText(value: string): string {
  return value
    .replace(/\r\n?/g, "\n")
    .split("\n")
    .map((line) => line.replace(/[ \t]+/g, " ").trim())
    .filter((line) => line.length > 0)
    .join("\n")
    .trim();
}

function splitSegments(normalized: string): string[] {
  const segments: string[] = [];
  for (const line of normalized.split(/\n+/)) {
    for (const part of line.split(/(?<=[.!?])\s+/)) {
      const segment = part.trim();
      if (segment.length > 0) segments.push(segment);
    }
  }
  return segments;
}

function clipAddition(text: string): string {
  const trimmed = text.trim();
  const points = Array.from(trimmed);
  if (points.length <= MAX_DIFF_ADDITION_CHARS) return trimmed;
  return points.slice(0, MAX_DIFF_ADDITION_CHARS - 1).join("") + "…";
}

function collapseWhitespace(value: string): string {
  return value.replace(/\s+/g, " ").trim();
}

/** True when the displayed added points already cover the whole stronger answer. */
export function additionsRepeatStrongerAnswer(
  stronger: string | null | undefined,
  additions: readonly string[],
): boolean {
  if (typeof stronger !== "string" || additions.length === 0) return false;
  const strongerText = collapseWhitespace(stronger);
  if (strongerText.length === 0) return false;
  return collapseWhitespace(additions.join(" ")) === strongerText;
}

export function diffAnswer(
  original: string | null | undefined,
  stronger: string | null | undefined,
): AnswerDiff | null {
  if (typeof original !== "string" || typeof stronger !== "string") return null;

  const before = normalizeText(original);
  const after = normalizeText(stronger);
  if (before.length === 0 || after.length === 0) return null;
  if (before.length > MAX_DIFF_INPUT_CHARS || after.length > MAX_DIFF_INPUT_CHARS) return null;

  const left = splitSegments(before);
  const right = splitSegments(after);
  if (
    left.length === 0 ||
    right.length === 0 ||
    left.length > MAX_DIFF_SEGMENTS ||
    right.length > MAX_DIFF_SEGMENTS
  ) {
    return null;
  }

  const rows = left.length + 1;
  const cols = right.length + 1;
  const lcs: number[][] = Array.from({ length: rows }, () => new Array<number>(cols).fill(0));
  for (let i = left.length - 1; i >= 0; i -= 1) {
    for (let j = right.length - 1; j >= 0; j -= 1) {
      lcs[i][j] =
        left[i] === right[j]
          ? lcs[i + 1][j + 1] + 1
          : Math.max(lcs[i + 1][j], lcs[i][j + 1]);
    }
  }

  const raw: AnswerDiffPart[] = [];
  let i = 0;
  let j = 0;
  while (i < left.length && j < right.length) {
    if (left[i] === right[j]) {
      raw.push({ kind: "same", text: left[i] });
      i += 1;
      j += 1;
    } else if (lcs[i + 1][j] >= lcs[i][j + 1]) {
      raw.push({ kind: "removed", text: left[i] });
      i += 1;
    } else {
      raw.push({ kind: "added", text: right[j] });
      j += 1;
    }
  }
  while (i < left.length) {
    raw.push({ kind: "removed", text: left[i] });
    i += 1;
  }
  while (j < right.length) {
    raw.push({ kind: "added", text: right[j] });
    j += 1;
  }

  const parts: AnswerDiffPart[] = [];
  let cursor = 0;
  while (cursor < raw.length) {
    const current = raw[cursor];
    if (current.kind === "same") {
      parts.push(current);
      cursor += 1;
      continue;
    }
    const removed: string[] = [];
    const added: string[] = [];
    while (cursor < raw.length) {
      const gapPart = raw[cursor];
      if (gapPart.kind === "same") break;
      if (gapPart.kind === "removed") removed.push(gapPart.text);
      else if (gapPart.kind === "added") added.push(gapPart.text);
      cursor += 1;
    }
    const paired = Math.min(removed.length, added.length);
    for (let k = 0; k < paired; k += 1) {
      parts.push({ kind: "changed", before: removed[k], after: added[k] });
    }
    for (let k = paired; k < removed.length; k += 1) {
      parts.push({ kind: "removed", text: removed[k] });
    }
    for (let k = paired; k < added.length; k += 1) {
      parts.push({ kind: "added", text: added[k] });
    }
  }

  const counts = { added: 0, removed: 0, changed: 0 };
  for (const part of parts) {
    if (part.kind === "added") counts.added += 1;
    else if (part.kind === "removed") counts.removed += 1;
    else if (part.kind === "changed") counts.changed += 1;
  }
  if (counts.added === 0 && counts.removed === 0 && counts.changed === 0) return null;

  const additions: string[] = [];
  for (const part of parts) {
    if (additions.length >= MAX_DIFF_ADDITIONS) break;
    if (part.kind === "added") additions.push(clipAddition(part.text));
    else if (part.kind === "changed") additions.push(clipAddition(part.after));
  }

  return { parts, additions, counts };
}
