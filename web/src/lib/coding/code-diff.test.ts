import { describe, expect, it } from "vitest";

import { diffCode } from "./code-diff";

describe("diffCode", () => {
  it("returns the same lines for identical input", () => {
    expect(diffCode("a\nb", "a\nb")).toEqual({
      lines: [
        { kind: "same", text: "a" },
        { kind: "same", text: "b" },
      ],
      counts: { added: 0, removed: 0, same: 2 },
    });
  });

  it("ignores a trailing newline on the reference", () => {
    expect(diffCode("def f():\n    return 1", "def f():\n    return 1\n")!.counts).toEqual({
      added: 0,
      removed: 0,
      same: 2,
    });
  });

  it("trims leading and trailing whitespace-only lines", () => {
    expect(diffCode("\n  \na\n\t\n", "a")!.counts).toEqual({ added: 0, removed: 0, same: 1 });
  });

  it("lists removed before added at the same position", () => {
    expect(diffCode("a\nx\nc", "a\ny\nc")!.lines).toEqual([
      { kind: "same", text: "a" },
      { kind: "removed", text: "x" },
      { kind: "added", text: "y" },
      { kind: "same", text: "c" },
    ]);
  });

  it("normalizes CRLF and CR line endings", () => {
    expect(diffCode("a\r\nb", "a\rb")!.counts).toEqual({ added: 0, removed: 0, same: 2 });
  });

  it("ignores trailing whitespace and strips it from the text", () => {
    expect(diffCode("a  \t\nb", "a\nb")!.lines[0]).toEqual({ kind: "same", text: "a" });
  });

  it("treats indentation as significant", () => {
    expect(diffCode("if x:\n  y", "if x:\n    y")!.lines).toEqual([
      { kind: "same", text: "if x:" },
      { kind: "removed", text: "  y" },
      { kind: "added", text: "    y" },
    ]);
  });

  it("emits leftover tail lines", () => {
    expect(diffCode("a", "a\nb")!.counts).toEqual({ added: 1, removed: 0, same: 1 });
    expect(diffCode("a\nb", "a")!.counts).toEqual({ added: 0, removed: 1, same: 1 });
  });

  it("returns null for blank input", () => {
    expect(diffCode("", "a")).toBeNull();
    expect(diffCode("a", "  \n\t")).toBeNull();
  });

  it("enforces the 400-line cap after trimming", () => {
    const lines = (n: number) => Array.from({ length: n }, (_, i) => `l${i}`).join("\n");
    expect(diffCode(lines(400), lines(400))).not.toBeNull();
    expect(diffCode(lines(401), "a")).toBeNull();
    expect(diffCode("a", lines(401))).toBeNull();
    expect(diffCode(`\n\n${lines(400)}\n\n`, "a")).not.toBeNull();
  });
});
