// @vitest-environment jsdom
import { describe, expect, it } from "vitest";

import { emptyDraft, applyMermaidText } from "./mermaid-board";

// Mermaid is not mocked: the line number comes from the shape of its real parse errors.
describe("applyMermaidText with the real Mermaid parser", () => {
  it.each([
    ["flowchart LR\n  A --> end", 2],
    ["flowchart LR\n  a --> b\n  subgraph x", 3],
    ["flowchart LR\n  a --> b\n  c[unclosed", 3],
  ])("names_the_line_it_could_not_read_%j", async (text, line) => {
    const result = await applyMermaidText({ ...emptyDraft, mermaidText: text });

    expect(result.error?.line).toBe(line);
  });
});
