import { beforeEach, describe, expect, it, vi } from "vitest";

import { boardToMermaid, type DesignBoard } from "./design-board";
import { applyMermaidText, emptyDraft, parseMermaidBoard, rebuildMermaidState } from "./mermaid-board";

const mermaidMock = vi.hoisted(() => ({ initialize: vi.fn(), render: vi.fn(), parse: vi.fn() }));
vi.mock("mermaid", () => ({ default: mermaidMock }));

// Braces: a function returned by a hook runs as its teardown.
beforeEach(() => {
  mermaidMock.parse.mockReset();
});

const nothing = { board: null, ids: {}, setKinds: [] };

function parsed(text: string, previous: Parameters<typeof parseMermaidBoard>[1] = nothing) {
  const result = parseMermaidBoard(text, previous);
  if (!result.ok) throw new Error(result.message);
  return result;
}

const labels = (board: DesignBoard) => board.nodes.map((node) => node.label);

describe("parseMermaidBoard", () => {
  it.each([
    ["A[My box]", "My box", "other"],
    ["A(My box)", "My box", "other"],
    ["A([My box])", "My box", "other"],
    ["A[[My box]]", "My box", "other"],
    ["A[(My box)]", "My box", "database"],
    ["A((My box))", "My box", "other"],
    ["A{My box}", "My box", "other"],
    ["A>My box]", "My box", "other"],
    ['A["My (box) #58; #35;1"]', "My (box) : #1", "other"],
    ['A[( "My box" )]', "My box", "database"],
    ["A", "A", "other"],
    ["api-gateway", "api-gateway", "other"],
  ])("reads_the_shape_%s", (statement, label, kind) => {
    const { board } = parsed(`flowchart LR\n  ${statement}`);

    expect(board).toEqual({ version: 1, source: "mermaid", nodes: [{ id: "n1", label, kind }], links: [] });
  });

  it.each([
    ["A --> B", "sync", undefined],
    ["A-->B", "sync", undefined],
    ["A --- B", "sync", undefined],
    ["A ==> B", "sync", undefined],
    ["A -.-> B", "async", undefined],
    ["A -->|calls| B", "sync", "calls"],
    ['A -.->|"a#124;b"| B', "async", "a|b"],
    ["A -- calls --> B", "sync", "calls"],
    ['A -- "calls" --- B', "sync", "calls"],
  ])("reads_the_link_%s", (statement, mode, label) => {
    const { board } = parsed(`graph TD\n  ${statement};`);

    expect(labels(board)).toEqual(["A", "B"]);
    expect(board.links).toEqual([{ from: "n1", to: "n2", mode, ...(label && { label }) }]);
  });

  it("reads_chains_comments_blank_lines_and_keeps_the_order_of_first_use", () => {
    const { board, ids } = parsed("%% mine\n\nflowchart;\n  %% again\n  web --> api --> db[(Orders)];\n  api[Orders API]\n");

    expect(labels(board)).toEqual(["web", "Orders API", "Orders"]);
    expect(board.links.map((link) => `${link.from}>${link.to}`)).toEqual(["n1>n2", "n2>n3"]);
    expect(ids).toEqual({ web: "n1", api: "n2", db: "n3" });
  });

  const unsupported = "this Mermaid feature is not supported on the design board yet.";
  const unread = "this line could not be read.";

  it.each([
    ["flowchart LR\n  subgraph Edge", 2, unsupported],
    ["flowchart LR\n  A\n  classDef hot fill:#f00", 3, unsupported],
    ["flowchart LR\n  style A fill:#f00", 2, unsupported],
    ["flowchart LR\n  click A callback", 2, unsupported],
    ["flowchart LR\n  linkStyle 0 stroke:red", 2, unsupported],
    ["flowchart LR\n  A:::hot --> B", 2, unsupported],
    ["sequenceDiagram\n  A->>B: hi", 1, unsupported],
    ["erDiagram", 1, unsupported],
    ["flowchart LR\n  A[<b>x</b>]", 2, unsupported],
    ['flowchart LR\n  A -->|"<br>"| B', 2, unsupported],
    ["flowchart LR\n  A[/x/]", 2, unsupported],
    ["flowchart LR\n  A{{x}}", 2, unread],
    ["flowchart LR\n  A(((x)))", 2, unread],
    ["flowchart LR\n  A --> ", 2, unread],
    ["flowchart LR\n  A ---> B", 2, unread],
    ["flowchart LR\n  A <--> B", 2, unread],
    ["flowchart LR\n  A & B --> C", 2, unread],
    ["A --> B", 1, unread],
    ["", 1, unread],
  ])("refuses_%j", (text, line, reason) => {
    expect(parseMermaidBoard(text, nothing)).toEqual({ ok: false, line, message: `Line ${line}: ${reason}` });
  });

  it("refuses_the_31st_component_and_the_61st_link_on_their_line", () => {
    const nodes = Array.from({ length: 31 }, (_, index) => `  a${index}`).join("\n");
    expect(parseMermaidBoard(`flowchart LR\n${nodes}`, nothing)).toEqual({
      ok: false,
      line: 32,
      message: "Line 32: the board can have at most 30 components.",
    });

    const links = Array.from({ length: 61 }, () => "  a --> b").join("\n");
    expect(parseMermaidBoard(`flowchart LR\n${links}`, nothing)).toEqual({
      ok: false,
      line: 62,
      message: "Line 62: the board can have at most 60 links.",
    });
  });

  it("reads_back_what_boardToMermaid_writes", () => {
    const board: DesignBoard = {
      version: 1,
      nodes: [
        { id: "n1", label: 'API: v2 #1 <x> "q" `b` 50% a=b', kind: "service" },
        { id: "n3", label: "Orders", kind: "database" },
      ],
      links: [{ from: "n1", to: "n3", label: "a|b", mode: "async" }],
    };

    const code = boardToMermaid(board);
    const result = parsed(code, { board, ids: { n1: "n1", n3: "n3" }, setKinds: ["n1"] });

    expect(code).toContain('n3[("Orders")]');
    expect(result.board.nodes).toEqual(board.nodes);
    expect(result.board.links).toEqual(board.links);
  });

  it("gives_the_same_board_as_the_list_for_the_same_diagram", () => {
    const fromList = {
      version: 1,
      nodes: [
        { id: "n1", label: "Web app", kind: "other" },
        { id: "n2", label: "Orders API", kind: "other" },
        { id: "n3", label: "Orders", kind: "database" },
      ],
      links: [
        { from: "n1", to: "n2", label: "POST /orders", mode: "sync" },
        { from: "n2", to: "n3", mode: "async" },
      ],
    };

    const { board } = parsed(
      "flowchart LR\n  web[Web app] -->|POST /orders| api[Orders API]\n  api -.-> db[(Orders)]",
    );

    expect({ version: board.version, nodes: board.nodes, links: board.links }).toEqual(fromList);
  });
});

describe("kind and note", () => {
  const first = parsed("flowchart LR\n  A --> B");

  it("takes_the_kind_of_a_later_shape", () => {
    expect(parsed("flowchart LR\n  A --> B\n  A[(Orders)]", first).board.nodes[0]).toEqual({
      id: "n1",
      label: "Orders",
      kind: "database",
    });
  });

  it("keeps_a_set_kind_and_a_note_while_the_mermaid_id_stays", () => {
    const board: DesignBoard = {
      ...first.board,
      nodes: [{ ...first.board.nodes[0], kind: "cache", note: "hot keys" }, first.board.nodes[1]],
    };

    const next = parsed("flowchart LR\n  B --> A[(Orders)]", { board, ids: first.ids, setKinds: ["n1"] });

    expect(next.board.nodes).toEqual([
      { id: "n2", label: "B", kind: "other" },
      { id: "n1", label: "Orders", kind: "cache", note: "hot keys" },
    ]);
    expect(next.setKinds).toEqual(["n1"]);
  });

  it("gives_a_new_node_that_reuses_a_board_id_nothing_of_the_removed_one", () => {
    const board: DesignBoard = {
      ...first.board,
      nodes: [first.board.nodes[0], { ...first.board.nodes[1], kind: "cache", note: "old" }],
    };
    const removed = parsed("flowchart LR\n  A", { board, ids: first.ids, setKinds: ["n2"] });
    expect(removed.ids).toEqual({ A: "n1" });
    expect(removed.setKinds).toEqual([]);

    const added = parsed("flowchart LR\n  A --> C[(x)]", removed);

    expect(added.board.nodes[1]).toEqual({ id: "n2", label: "x", kind: "database" });
  });
});

describe("rebuildMermaidState", () => {
  const board: DesignBoard = {
    version: 1,
    nodes: [
      { id: "n1", label: "Web", kind: "client", note: "browser" },
      { id: "n3", label: "Orders", kind: "database" },
    ],
    links: [{ from: "n1", to: "n3", mode: "sync" }],
  };

  it("maps_the_mermaid_ids_of_the_saved_text_by_first_use", () => {
    const state = rebuildMermaidState({ ...board, mermaidText: "flowchart LR\n  web[Web] --> db[(Orders)]" });
    expect(state).toEqual({ ids: { web: "n1", db: "n3" }, setKinds: ["n1"], textIsOld: false });

    const next = parsed("flowchart LR\n  web[Web app] --> db[(Orders)]", { board, ...state });
    expect(next.board.nodes[0]).toEqual({ id: "n1", label: "Web app", kind: "client", note: "browser" });
  });

  it.each([null, "flowchart LR\n  web", "flowchart LR\n  subgraph x"])(
    "marks_the_text_%j_as_old_and_maps_each_id_to_itself",
    (mermaidText) => {
      expect(rebuildMermaidState({ ...board, mermaidText })).toEqual({
        ids: { n1: "n1", n3: "n3" },
        setKinds: ["n1"],
        textIsOld: true,
      });
    },
  );
});

describe("applyMermaidText", () => {
  const draft = { ...emptyDraft, mermaidText: "flowchart LR\n  A --> B" };

  it("checks_the_syntax_with_mermaid_and_then_reads_the_board", async () => {
    const result = await applyMermaidText(draft);

    expect(mermaidMock.parse).toHaveBeenCalledWith(draft.mermaidText);
    expect(result.error).toBeNull();
    expect(result.draft.board!.nodes).toHaveLength(2);
    expect(result.draft.ids).toEqual({ A: "n1", B: "n2" });
  });

  it.each([{ textIsOld: true }, { mermaidText: null }])("leaves_the_draft_as_it_is_for_%j", async (change) => {
    const unread = { ...draft, ...change };

    expect(await applyMermaidText(unread)).toEqual({ draft: unread, error: null });
    expect(mermaidMock.parse).not.toHaveBeenCalled();
  });

  it("keeps_the_last_good_board_on_a_bad_line", async () => {
    const good = (await applyMermaidText(draft)).draft;

    const bad = await applyMermaidText({ ...good, mermaidText: "flowchart LR\n  A --> " });

    expect(bad.error).toEqual({ line: 2, message: "Line 2: this line could not be read." });
    expect(bad.draft.board).toEqual(good.board);
  });

  it("reports_the_line_that_mermaid_refuses", async () => {
    mermaidMock.parse.mockImplementation(async () => {
      throw Object.assign(new Error("Parse error"), { hash: { loc: { first_line: 2 } } });
    });

    const result = await applyMermaidText(draft);

    expect(result.error).toEqual({ line: 2, message: "Line 2: this line could not be read." });
    expect(result.draft.board).toBeNull();
  });
});
