/**
 * A text version of a Mermaid diagram, so a screen reader hears the flow and not just "Diagram".
 *
 * Content diagrams are flowcharts and sequence diagrams. This reads both from the source, which
 * keeps it synchronous and independent of Mermaid's internal parser. Anything it can't read in
 * full comes back as `kind: "source"`, and the caller shows the raw source instead.
 */

export type DiagramEdge = { from: string; to: string; label: string | null };

export type DiagramMessage = { from: string; to: string; text: string };

export type DiagramText =
  | {
      kind: "flowchart";
      title: string | null;
      description: string | null;
      nodes: string[];
      edges: DiagramEdge[];
    }
  | {
      kind: "sequence";
      title: string | null;
      description: string | null;
      participants: string[];
      messages: DiagramMessage[];
    }
  | { kind: "source"; title: string | null; description: string | null };

/** The longest list of labels that goes into the accessible name before "and n more". */
const NAME_LABEL_BUDGET = 140;

export function cleanLabel(raw: string): string {
  return raw
    .replace(/<br\s*\/?>/gi, " ")
    .replace(/`/g, "")
    // Entity codes come last and in one pass, so a decoded character is never read again.
    .replace(/#(quot|amp|lt|gt|\d+);/g, (code, name: string) =>
      /^\d/.test(name)
        ? Number(name) <= 0x10ffff
          ? String.fromCodePoint(Number(name))
          : code
        : { quot: '"', amp: "&", lt: "<", gt: ">" }[name as "quot" | "amp" | "lt" | "gt"],
    )
    .replace(/\s+/g, " ")
    .trim();
}

function unquote(raw: string): string {
  const trimmed = raw.trim();
  if (trimmed.length >= 2 && trimmed.startsWith('"') && trimmed.endsWith('"')) {
    return trimmed.slice(1, -1);
  }
  return trimmed;
}

type Accessibility = { title: string | null; description: string | null; rest: string[] };

/** Pulls `accTitle:` and `accDescr:` (one line or `{ … }` block) out of the body lines. */
function readAccessibility(lines: string[]): Accessibility {
  let title: string | null = null;
  let description: string | null = null;
  const rest: string[] = [];
  for (let index = 0; index < lines.length; index += 1) {
    const line = lines[index].trim();
    const titleMatch = /^accTitle\s*:\s*(.*)$/.exec(line);
    if (titleMatch) {
      title = cleanLabel(titleMatch[1]) || null;
      continue;
    }
    const blockMatch = /^accDescr\s*\{(.*)$/.exec(line);
    if (blockMatch) {
      const parts: string[] = [];
      let tail = blockMatch[1];
      while (true) {
        const close = tail.indexOf("}");
        if (close >= 0) {
          parts.push(tail.slice(0, close));
          break;
        }
        parts.push(tail);
        index += 1;
        if (index >= lines.length) break;
        tail = lines[index];
      }
      description = cleanLabel(parts.join(" ")) || null;
      continue;
    }
    const descriptionMatch = /^accDescr\s*:\s*(.*)$/.exec(line);
    if (descriptionMatch) {
      description = cleanLabel(descriptionMatch[1]) || null;
      continue;
    }
    rest.push(lines[index]);
  }
  return { title, description, rest };
}

const shapeClosers: [open: string, close: string][] = [
  ["(((", ")))"],
  ["([", "])"],
  ["[[", "]]"],
  ["[(", ")]"],
  ["((", "))"],
  ["{{", "}}"],
  ["[/", "/]"],
  ["[\\", "\\]"],
  ["[/", "\\]"],
  ["[\\", "/]"],
  [">", "]"],
  ["[", "]"],
  ["(", ")"],
  ["{", "}"],
];

type Cursor = { text: string; at: number };

function skipSpaces(cursor: Cursor) {
  while (cursor.at < cursor.text.length && /\s/.test(cursor.text[cursor.at])) cursor.at += 1;
}

/** Reads `id`, `id["label"]`, `id(label)` and the other node shapes; null when none is there. */
function readNode(cursor: Cursor): { id: string; label: string | null } | null {
  skipSpaces(cursor);
  // Single hyphens join words ("my-node"); "--", "-." and "->" start a link ("A-->B", "E---F").
  const idMatch = /^\w+(?:-\w+)*/.exec(cursor.text.slice(cursor.at));
  if (!idMatch) return null;
  const id = idMatch[0];
  cursor.at += id.length;
  let label: string | null = null;
  const rest = cursor.text.slice(cursor.at);
  for (const [open, close] of shapeClosers) {
    if (!rest.startsWith(open)) continue;
    const bodyStart = cursor.at + open.length;
    let end: number;
    if (cursor.text[bodyStart] === '"') {
      const quoteEnd = cursor.text.indexOf('"', bodyStart + 1);
      end = quoteEnd < 0 ? -1 : cursor.text.indexOf(close, quoteEnd + 1);
    } else {
      end = cursor.text.indexOf(close, bodyStart);
    }
    if (end < 0) continue;
    label = cleanLabel(unquote(cursor.text.slice(bodyStart, end)));
    cursor.at = end + close.length;
    break;
  }
  // A shape that never closes is a diagram this reader doesn't understand.
  if (label === null && /^[[({>]/.test(rest)) return null;
  const classMatch = /^:::[\w-]+/.exec(cursor.text.slice(cursor.at));
  if (classMatch) cursor.at += classMatch[0].length;
  return { id, label };
}

/** Reads a group of nodes joined by "&". */
function readNodeGroup(cursor: Cursor): { id: string; label: string | null }[] | null {
  const group: { id: string; label: string | null }[] = [];
  while (true) {
    const node = readNode(cursor);
    if (!node) return null;
    group.push(node);
    skipSpaces(cursor);
    if (cursor.text[cursor.at] !== "&") return group;
    cursor.at += 1;
  }
}

const linkPattern = /^\s*(<?(?:-{2,}|={2,}|-\.+-|~{3,})[->ox]?)\s*(?:\|([^|]*)\|)?/;
const textLinkPattern = /^\s*(?:--|==|-\.)\s*(?!-|>)("[^"]*"|[^-=.>|]+?)\s*(-->|==>|-\.->|---|===|-\.-)/;

/** Reads a link and its optional label; undefined when no link is there. */
function readLink(cursor: Cursor): { label: string | null } | undefined {
  const rest = cursor.text.slice(cursor.at);
  const textLink = textLinkPattern.exec(rest);
  if (textLink) {
    cursor.at += textLink[0].length;
    return { label: cleanLabel(unquote(textLink[1])) || null };
  }
  const link = linkPattern.exec(rest);
  if (!link) return undefined;
  cursor.at += link[0].length;
  return { label: link[2] !== undefined ? cleanLabel(unquote(link[2])) || null : null };
}

/** Splits a line on ";" outside quoted labels. */
function splitStatements(line: string): string[] {
  const statements: string[] = [];
  let current = "";
  let quoted = false;
  for (const char of line) {
    if (char === '"') quoted = !quoted;
    if (char === ";" && !quoted) {
      statements.push(current);
      current = "";
    } else {
      current += char;
    }
  }
  statements.push(current);
  return statements;
}

const flowchartSkip = /^(subgraph\b|end\b|direction\b|classDef\b|class\b|style\b|linkStyle\b|click\b)/;

function readFlowchart(lines: string[]): { nodes: string[]; edges: DiagramEdge[] } | null {
  const order: string[] = [];
  const labels = new Map<string, string>();
  const edgesById: { from: string; to: string; label: string | null }[] = [];

  const remember = (node: { id: string; label: string | null }) => {
    if (!labels.has(node.id)) order.push(node.id);
    if (node.label && (!labels.has(node.id) || labels.get(node.id) === node.id)) {
      labels.set(node.id, node.label);
    } else if (!labels.has(node.id)) {
      labels.set(node.id, node.id);
    }
  };

  for (const raw of lines) {
    for (const statement of splitStatements(raw)) {
      const line = statement.trim();
      if (line === "" || line.startsWith("%%") || flowchartSkip.test(line)) continue;
      const cursor: Cursor = { text: line, at: 0 };
      let left = readNodeGroup(cursor);
      if (!left) return null;
      left.forEach(remember);
      while (true) {
        skipSpaces(cursor);
        if (cursor.at >= line.length) break;
        const link = readLink(cursor);
        if (!link) return null;
        const right = readNodeGroup(cursor);
        if (!right) return null;
        right.forEach(remember);
        for (const from of left) {
          for (const to of right) edgesById.push({ from: from.id, to: to.id, label: link.label });
        }
        left = right;
      }
    }
  }
  if (order.length === 0) return null;
  const name = (id: string) => labels.get(id) ?? id;
  return {
    nodes: order.map(name),
    edges: edgesById.map((edge) => ({ from: name(edge.from), to: name(edge.to), label: edge.label })),
  };
}

const sequenceSkip =
  /^(autonumber\b|activate\b|deactivate\b|loop\b|alt\b|else\b|opt\b|par\b|and\b|critical\b|break\b|rect\b|end\b|box\b|create\b|destroy\b|links?\b)/;

function readSequence(lines: string[]): { participants: string[]; messages: DiagramMessage[] } | null {
  const order: string[] = [];
  const labels = new Map<string, string>();
  const messages: { from: string; to: string; text: string }[] = [];
  const remember = (id: string, label?: string) => {
    if (!labels.has(id)) {
      order.push(id);
      labels.set(id, label ?? id);
    } else if (label) {
      labels.set(id, label);
    }
  };

  for (const raw of lines) {
    const line = raw.trim();
    if (line === "" || line.startsWith("%%") || sequenceSkip.test(line)) continue;
    const participant = /^(?:participant|actor)\s+(.+?)(?:\s+as\s+(.+))?$/.exec(line);
    if (participant) {
      remember(participant[1].trim(), participant[2] ? cleanLabel(participant[2]) : undefined);
      continue;
    }
    const note = /^note\s+(?:left of|right of|over)\s+([^:]+):\s*(.*)$/i.exec(line);
    if (note) {
      const subjects = note[1].split(",").map((subject) => subject.trim());
      subjects.forEach((subject) => remember(subject));
      messages.push({ from: subjects[0], to: subjects.at(-1)!, text: `Note: ${cleanLabel(note[2])}` });
      continue;
    }
    const message = /^(.+?)\s*(-->>|->>|-->|->|--x|-x|--\)|-\))\s*[+-]?\s*(.+?)\s*:\s*(.*)$/.exec(line);
    if (message) {
      const from = message[1].trim();
      const to = message[3].trim();
      remember(from);
      remember(to);
      messages.push({ from, to, text: cleanLabel(message[4]) });
      continue;
    }
    return null;
  }
  if (order.length === 0) return null;
  const name = (id: string) => labels.get(id) ?? id;
  return {
    participants: order.map(name),
    messages: messages.map((message) => ({ ...message, from: name(message.from), to: name(message.to) })),
  };
}

export function describeMermaid(source: string): DiagramText {
  let lines = source.replace(/\r\n?/g, "\n").split("\n");
  let frontTitle: string | null = null;
  // Optional front matter: "---", "title: …", "---".
  const firstLine = lines.findIndex((line) => line.trim() !== "");
  if (firstLine >= 0 && lines[firstLine].trim() === "---") {
    const closing = lines.findIndex((line, index) => index > firstLine && line.trim() === "---");
    if (closing > firstLine) {
      for (const line of lines.slice(firstLine + 1, closing)) {
        const match = /^title\s*:\s*(.+)$/.exec(line.trim());
        if (match) frontTitle = cleanLabel(unquote(match[1])) || null;
      }
      lines = lines.slice(closing + 1);
    }
  }
  const headerIndex = lines.findIndex((line) => line.trim() !== "" && !line.trim().startsWith("%%"));
  const header = headerIndex >= 0 ? lines[headerIndex].trim() : "";
  const accessibility = readAccessibility(lines.slice(headerIndex + 1));
  const { description, rest } = accessibility;
  const title = accessibility.title ?? frontTitle;

  if (/^(flowchart|graph)\b/.test(header)) {
    // "flowchart LR; A-->B" puts statements on the header line.
    const inline = header.replace(/^(flowchart|graph)(\s+(TB|TD|BT|RL|LR))?\s*;?/, "");
    const flow = readFlowchart(inline.trim() ? [inline, ...rest] : rest);
    if (flow) return { kind: "flowchart", title, description, ...flow };
  } else if (/^sequenceDiagram\b/.test(header)) {
    const sequence = readSequence(rest);
    if (sequence) return { kind: "sequence", title, description, ...sequence };
  }
  return { kind: "source", title, description };
}

/** Joins labels into a short list: "A, B, C and 4 more". */
function shortList(labels: string[]): string {
  const kept: string[] = [];
  let length = 0;
  for (const label of labels) {
    const added = (kept.length > 0 ? 2 : 0) + label.length;
    if (kept.length > 0 && length + added > NAME_LABEL_BUDGET) break;
    kept.push(label);
    length += added;
  }
  if (kept.length === 1 && kept[0].length > NAME_LABEL_BUDGET) {
    kept[0] = `${kept[0].slice(0, NAME_LABEL_BUDGET).replace(/\s+\S*$/, "")}…`;
  }
  const more = labels.length - kept.length;
  return more > 0 ? `${kept.join(", ")} and ${more} more` : kept.join(", ");
}

/** The accessible name for a rendered diagram, from accTitle or else its labels in order. */
export function diagramAccessibleName(text: DiagramText): string {
  if (text.title) return `Diagram: ${text.title}`;
  if (text.kind === "flowchart") return `Diagram: ${shortList(text.nodes)}`;
  if (text.kind === "sequence") return `Sequence diagram: ${shortList(text.participants)}`;
  return "Diagram";
}
