import { describe, expect, it } from "vitest";

import { unsafeSource } from "@/components/markdown/mermaid-diagram";
import { describeMermaid } from "@/components/markdown/mermaid-text";

import { boardToMermaid, nextNodeId, type DesignBoard } from "./design-board";

const board: DesignBoard = {
  version: 1,
  nodes: [
    { id: "n1", label: "Web app", kind: "client" },
    { id: "n3", label: "API: v2 #1", kind: "service" },
  ],
  links: [
    { from: "n1", to: "n3", label: "a|b", mode: "sync" },
    { from: "n3", to: "n1", mode: "async" },
  ],
};

describe("boardToMermaid", () => {
  it("writes_a_left_to_right_flowchart_with_board_ids_and_quoted_labels", () => {
    expect(boardToMermaid(board)).toBe(
      [
        "flowchart LR",
        '  n1["Web app"]',
        '  n3["API#58; v2 #35;1"]',
        '  n1 -->|"a#124;b"| n3',
        "  n3 -.-> n1",
      ].join("\n"),
    );
  });

  it("keeps_every_label_readable_and_outside_the_unsafe_source_check", () => {
    const label = '<script>x</script> onerror=1 javascript:a "q" `b` %%{';
    const code = boardToMermaid({ version: 1, nodes: [{ id: "n1", label, kind: "other" }], links: [] });

    expect(unsafeSource.test(code)).toBe(false);
    const text = describeMermaid(code);
    expect(text.kind).toBe("flowchart");
    // The diagram text drops backticks, as for every other diagram; the List keeps the raw label.
    expect(text.kind === "flowchart" && text.nodes).toEqual([label]);
  });
});

describe("nextNodeId", () => {
  it("is_one_above_the_highest_id", () => {
    expect(nextNodeId({ version: 1, nodes: [], links: [] })).toBe("n1");
    expect(nextNodeId(board)).toBe("n4");
  });
});
