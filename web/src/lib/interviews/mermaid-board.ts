import { loadMermaid } from "@/components/markdown/mermaid-diagram";
import { cleanLabel } from "@/components/markdown/mermaid-text";

import {
  boardLimits,
  shapeKind,
  type DesignBoard,
  type DesignLink,
  type DesignNode,
  type NodeKind,
} from "./design-board";

/** Mermaid id -> board id. */
export type MermaidIds = Record<string, string>;
/** `setKinds`: board ids whose kind the learner chose in the List tab. */
export type MermaidState = { ids: MermaidIds; setKinds: string[]; textIsOld: boolean };
/** The editor's local state for one Turn; the server takes `board`. */
export type BoardDraft = MermaidState & { board: DesignBoard | null; mermaidText: string | null };

export const emptyDraft: BoardDraft = { board: null, mermaidText: null, ids: {}, setKinds: [], textIsOld: false };

type ParseError = { line: number; message: string };
type Previous = { board: DesignBoard | null; ids: MermaidIds; setKinds: string[] };

const unsupported = "this Mermaid feature is not supported on the design board yet.";
const unread = "this line could not be read.";

const otherDiagram =
  /^(sequenceDiagram|classDiagram|stateDiagram|erDiagram|C4\w*|gantt|pie|journey|mindmap|timeline|gitGraph|quadrantChart|requirementDiagram|sankey|xychart|block|packet|architecture|kanban|zenuml)\b/;
const unsupportedStatement = /^(subgraph|classDef|class|style|linkStyle|click|direction|accTitle:?|accDescr:?)(\s|$)|^end$|:::/;
const nodeId = /^[\p{L}\p{N}_]+(?:-[\p{L}\p{N}_]+)*/u;
const shapes = [
  ["([", "])"],
  ["[[", "]]"],
  ["[(", ")]"],
  ["((", "))"],
  ["[", "]"],
  ["(", ")"],
  ["{", "}"],
  [">", "]"],
] as const;
const arrowLink = /^(-->|---|==>|-\.->)(?![-.>=])(?:\s*\|([^|]*)\|)?/;
const textLink = /^--(?![-.>])\s*("[^"]*"|[^"|]+?)\s*(?:-->|---)(?![-.>=])/;

type Shaped = { id: string; label: string | null; kind: NodeKind | null };
type Statement = { nodes: Shaped[]; links: { mode: DesignLink["mode"]; label: string }[] };

/** A label as plain text, or the reason it cannot be one. */
function readLabel(raw: string): { label: string } | { reason: string } {
  const trimmed = raw.trim();
  const inner = trimmed.startsWith('"') && trimmed.endsWith('"') ? trimmed.slice(1, -1) : trimmed;
  if (/<\/?[a-z!]/i.test(inner)) return { reason: unsupported };
  const label = cleanLabel(inner);
  return label === "" ? { reason: unread } : { label };
}

function readNode(line: string, at: number): { node: Shaped; end: number } | { reason: string } {
  const id = nodeId.exec(line.slice(at))?.[0];
  if (!id) return { reason: unread };
  const start = at + id.length;
  const rest = line.slice(start);
  const shape = shapes.find(([open]) => rest.startsWith(open));
  if (!shape) return { node: { id, label: null, kind: null }, end: start };

  const [open, close] = shape;
  const body = rest.slice(open.length);
  const quoted = /^\s*"[^"]*"\s*/.exec(body)?.[0];
  const length = quoted ? quoted.length : body.indexOf(close);
  if (length < 0 || !body.startsWith(close, length)) return { reason: unread };
  const inner = body.slice(0, length).trim();
  if (!quoted && open === "[" && /^[/\\]/.test(inner)) return { reason: unsupported };
  if (!quoted && /[[\](){}|"]/.test(inner)) return { reason: unread };
  const read = readLabel(inner);
  if ("reason" in read) return read;
  return {
    node: { id, label: read.label, kind: open === "[(" ? "database" : "other" },
    end: start + open.length + length + close.length,
  };
}

function readStatement(line: string): Statement | { reason: string } {
  const statement: Statement = { nodes: [], links: [] };
  let at = 0;
  for (;;) {
    const read = readNode(line, at);
    if ("reason" in read) return read;
    statement.nodes.push(read.node);
    at = read.end + /^\s*/.exec(line.slice(read.end))![0].length;
    if (at === line.length) return statement;

    const rest = line.slice(at);
    const link = arrowLink.exec(rest) ?? textLink.exec(rest);
    if (!link) return { reason: unread };
    const isText = link[0].startsWith("--") && !rest.startsWith("-->") && !rest.startsWith("---");
    const raw = isText ? link[1] : link[2];
    let label = "";
    if (raw !== undefined) {
      const text = readLabel(raw);
      if ("reason" in text) return text;
      label = text.label;
    }
    statement.links.push({ mode: !isText && link[1] === "-.->" ? "async" : "sync", label });
    at += link[0].length;
    at += /^\s*/.exec(line.slice(at))![0].length;
  }
}

/** Reads the supported flowchart subset. Nodes keep the order of their first use in the text. */
export function parseMermaidBoard(
  text: string,
  previous: Previous,
): ({ ok: true; board: DesignBoard } & Pick<MermaidState, "ids" | "setKinds">) | ({ ok: false } & ParseError) {
  const fail = (line: number, reason: string) => ({ ok: false as const, line, message: `Line ${line}: ${reason}` });
  const nodes = new Map<string, { label: string | null; kind: NodeKind }>();
  const links: { from: string; to: string; mode: DesignLink["mode"]; label: string }[] = [];
  let headerSeen = false;

  const lines = text.split(/\r\n?|\n/);
  for (const [index, raw] of lines.entries()) {
    const number = index + 1;
    let line = raw.trim();
    if (line === "" || line.startsWith("%%")) continue;
    line = line.replace(/[\s;]+$/, "");

    if (!headerSeen) {
      if (!/^(flowchart|graph)(\s+(LR|RL|TB|TD|BT))?$/.test(line)) {
        return fail(number, otherDiagram.test(line) ? unsupported : unread);
      }
      headerSeen = true;
      continue;
    }
    if (line === "") continue;
    if (unsupportedStatement.test(line.replace(/"[^"]*"/g, '""'))) return fail(number, unsupported);

    const statement = readStatement(line);
    if ("reason" in statement) return fail(number, statement.reason);
    for (const node of statement.nodes) {
      const known = nodes.get(node.id);
      if (!known && nodes.size === boardLimits.nodes) {
        return fail(number, `the board can have at most ${boardLimits.nodes} components.`);
      }
      if (!known || node.kind) nodes.set(node.id, { label: node.label, kind: node.kind ?? "other" });
    }
    for (const [at, link] of statement.links.entries()) {
      if (links.length === boardLimits.links) {
        return fail(number, `the board can have at most ${boardLimits.links} links.`);
      }
      links.push({ from: statement.nodes[at].id, to: statement.nodes[at + 1].id, ...link });
    }
  }
  if (!headerSeen) return fail(1, unread);

  // Ids that stay keep their board id; a new one takes the next number.
  const kept = new Map(
    [...nodes.keys()].filter((id) => Object.hasOwn(previous.ids, id)).map((id) => [id, previous.ids[id]]),
  );
  let highest = Math.max(0, ...[...kept.values()].map((id) => Number(id.slice(1)) || 0));
  const boardIds = new Map([...nodes.keys()].map((id) => [id, kept.get(id) ?? `n${++highest}`]));
  const before = new Map(previous.board?.nodes.map((node) => [node.id, node]));
  const setKinds: string[] = [];

  const board: DesignBoard = {
    version: 1,
    source: "mermaid",
    nodes: [...nodes].map(([id, node]): DesignNode => {
      const boardId = boardIds.get(id)!;
      const old = kept.has(id) ? before.get(boardId) : undefined;
      const set = old !== undefined && previous.setKinds.includes(boardId);
      if (set) setKinds.push(boardId);
      return {
        id: boardId,
        label: node.label ?? id,
        kind: set ? old.kind : node.kind,
        ...(old?.note && { note: old.note }),
      };
    }),
    links: links.map((link) => ({
      from: boardIds.get(link.from)!,
      to: boardIds.get(link.to)!,
      ...(link.label && { label: link.label }),
      mode: link.mode,
    })),
  };
  return { ok: true, board, ids: Object.fromEntries(boardIds), setKinds };
}

/** The editor state of a saved board that has no local draft. */
export function rebuildMermaidState(board: DesignBoard): MermaidState {
  const text = board.mermaidText;
  const parsed = text == null ? null : parseMermaidBoard(text, { board: null, ids: {}, setKinds: [] });
  if (parsed?.ok && parsed.board.nodes.length === board.nodes.length) {
    // The k-th node by first use in the text is the k-th board node.
    const mermaidIds = new Map(Object.entries(parsed.ids).map(([mermaidId, boardId]) => [boardId, mermaidId]));
    return {
      ids: Object.fromEntries(
        board.nodes.map((node, k) => [mermaidIds.get(parsed.board.nodes[k].id)!, node.id]),
      ),
      setKinds: board.nodes.filter((node, k) => node.kind !== parsed.board.nodes[k].kind).map((node) => node.id),
      textIsOld: false,
    };
  }

  return {
    ids: Object.fromEntries(board.nodes.map((node) => [node.id, node.id])),
    setKinds: board.nodes.filter((node) => node.kind !== shapeKind(node.kind)).map((node) => node.id),
    textIsOld: true,
  };
}

/** The draft a Turn starts with when it has none of its own. */
export function draftFromBoard(board: DesignBoard | null): BoardDraft {
  if (!board) return emptyDraft;
  const { mermaidText = null, ...rest } = board;
  return { board: rest, mermaidText, ...rebuildMermaidState(board) };
}

/** `mermaid.parse`, then `parseMermaidBoard`. A bad text keeps the last good board. */
export async function applyMermaidText(draft: BoardDraft): Promise<{ draft: BoardDraft; error: ParseError | null }> {
  const text = draft.mermaidText;
  if (draft.textIsOld || text === null) return { draft, error: null };

  // A diagram library that does not load leaves the check to the subset parser.
  const mermaid = await loadMermaid().catch(() => null);
  let refused: number | null = null;
  try {
    await mermaid?.parse(text);
  } catch (caught) {
    // Mermaid 13 parsers put the line on the error; its older grammars put it in `hash`.
    const { line, hash } = caught as { line?: number; hash?: { loc?: { first_line?: number } } };
    refused = line ?? hash?.loc?.first_line ?? 1;
  }

  const parsed = parseMermaidBoard(text, draft);
  if (!parsed.ok) return { draft, error: { line: parsed.line, message: parsed.message } };
  if (refused !== null) return { draft, error: { line: refused, message: `Line ${refused}: ${unread}` } };

  const { board, ids, setKinds } = parsed;
  return { draft: { ...draft, board: board.nodes.length === 0 ? null : board, ids, setKinds }, error: null };
}
