export type CodeDiffLine = { kind: "same" | "added" | "removed"; text: string };
export type CodeDiff = {
  lines: CodeDiffLine[];
  counts: { added: number; removed: number; same: number };
};

const maxDiffLines = 400;

function normalizedLines(input: string): string[] {
  const lines = input
    .replace(/\r\n/g, "\n")
    .replace(/\r/g, "\n")
    .split("\n")
    .map((line) => line.replace(/[ \t]+$/, ""));
  let start = 0;
  let end = lines.length;
  while (start < end && lines[start].trim() === "") start += 1;
  while (end > start && lines[end - 1].trim() === "") end -= 1;
  return lines.slice(start, end);
}

export function diffCode(attempt: string, reference: string): CodeDiff | null {
  const a = normalizedLines(attempt);
  const b = normalizedLines(reference);
  if (a.length === 0 || b.length === 0) return null;
  if (a.length > maxDiffLines || b.length > maxDiffLines) return null;

  const n = a.length;
  const m = b.length;
  const dp = Array.from({ length: n + 1 }, () => new Int32Array(m + 1));
  for (let i = n - 1; i >= 0; i -= 1) {
    for (let j = m - 1; j >= 0; j -= 1) {
      dp[i][j] =
        a[i] === b[j] ? dp[i + 1][j + 1] + 1 : Math.max(dp[i + 1][j], dp[i][j + 1]);
    }
  }

  const lines: CodeDiffLine[] = [];
  const counts = { added: 0, removed: 0, same: 0 };
  const push = (kind: CodeDiffLine["kind"], text: string) => {
    lines.push({ kind, text });
    counts[kind] += 1;
  };

  let i = 0;
  let j = 0;
  while (i < n && j < m) {
    if (a[i] === b[j]) {
      push("same", a[i]);
      i += 1;
      j += 1;
    } else if (dp[i + 1][j] >= dp[i][j + 1]) {
      push("removed", a[i]);
      i += 1;
    } else {
      push("added", b[j]);
      j += 1;
    }
  }
  while (i < n) {
    push("removed", a[i]);
    i += 1;
  }
  while (j < m) {
    push("added", b[j]);
    j += 1;
  }

  return { lines, counts };
}
