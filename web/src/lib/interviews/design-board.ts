export const nodeKindLabels = {
  client: "Client",
  gateway: "Gateway",
  service: "Service",
  function: "Function",
  database: "Database",
  cache: "Cache",
  queue: "Queue",
  stream: "Stream",
  storage: "Storage",
  search: "Search",
  external: "External system",
  ai_model: "AI model",
  other: "Other",
} as const;

export type NodeKind = keyof typeof nodeKindLabels;
export type DesignNode = { id: string; label: string; kind: NodeKind; note?: string | null };
export type DesignLink = { from: string; to: string; label?: string | null; mode: "sync" | "async" };
export type DesignBoard = {
  version: 1;
  nodes: DesignNode[];
  links: DesignLink[];
  source?: "list" | "mermaid" | null;
  mermaidText?: string | null;
};

export const boardLimits = { nodes: 30, links: 60, label: 60, note: 200, mermaidText: 4000 };

// Entity codes keep a label plain text: no Mermaid syntax, HTML or `unsafeSource` match survives.
const entities: Record<string, string> = {
  '"': "#quot;",
  "<": "#lt;",
  ">": "#gt;",
  "=": "#61;",
  ":": "#58;",
  "%": "#37;",
  "#": "#35;",
  "`": "#96;",
  "|": "#124;",
};

const quoted = (label: string) => `"${label.replace(/["<>=:%#`|]/g, (char) => entities[char])}"`;

/** The kind a node gets from the shape `boardToMermaid` writes for it. */
export const shapeKind = (kind: NodeKind): NodeKind => (kind === "database" ? "database" : "other");

export function boardToMermaid(board: DesignBoard): string {
  return [
    "flowchart LR",
    ...board.nodes.map((node) =>
      node.kind === "database"
        ? `  ${node.id}[(${quoted(node.label)})]`
        : `  ${node.id}[${quoted(node.label)}]`,
    ),
    ...board.links.map((link) => {
      const arrow = link.mode === "async" ? "-.->" : "-->";
      return `  ${link.from} ${arrow}${link.label ? `|${quoted(link.label)}|` : ""} ${link.to}`;
    }),
  ].join("\n");
}

export function nextNodeId(board: DesignBoard): string {
  return `n${Math.max(0, ...board.nodes.map((node) => Number(node.id.slice(1)) || 0)) + 1}`;
}

/** Board drafts are kept as `interview-board:{interviewId}:{turnId}` in local storage. */
export const boardDraftPrefix = "interview-board:";

/** Removes the board drafts of one Interview, or of every Interview. */
export function clearBoardDrafts(interviewId?: string): void {
  try {
    const prefix = interviewId ? `${boardDraftPrefix}${interviewId}:` : boardDraftPrefix;
    for (const key of Object.keys(window.localStorage)) {
      if (key.startsWith(prefix)) window.localStorage.removeItem(key);
    }
  } catch {
    // Storage unavailable: nothing can be cleared.
  }
}
