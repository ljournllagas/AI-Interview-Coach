import { segmentGlossaryText } from "./match";
import type { GlossaryEntryView } from "./types";

type MdastNode = {
  type?: string;
  value?: string;
  children?: MdastNode[];
  data?: Record<string, unknown>;
};

const skippedNodeTypes = new Set([
  "code",
  "inlineCode",
  "link",
  "linkReference",
  "definition",
  "image",
  "imageReference",
  "html",
  "heading",
  "table",
  "tableRow",
  "tableCell",
  "footnoteReference",
  "footnoteDefinition",
]);

function processNode(
  node: MdastNode,
  entries: readonly GlossaryEntryView[],
  seen: Set<string>,
): MdastNode | MdastNode[] {
  if (typeof node.type === "string" && skippedNodeTypes.has(node.type)) {
    return node;
  }

  if (node.type === "text" && typeof node.value === "string") {
    const segments = segmentGlossaryText(node.value, entries, seen);
    if (!segments.some((segment) => segment.entryId !== null)) {
      return node;
    }

    return segments.map((segment) =>
      segment.entryId === null
        ? { type: "text", value: segment.text }
        : {
            type: "glossaryTerm",
            data: {
              hName: "span",
              hProperties: { "data-glossary-term": segment.entryId },
            },
            children: [{ type: "text", value: segment.text }],
          },
    );
  }

  if (!Array.isArray(node.children)) {
    return node;
  }

  const nextChildren: MdastNode[] = [];
  for (const child of node.children) {
    const result = processNode(child, entries, seen);
    if (Array.isArray(result)) {
      nextChildren.push(...result);
    } else {
      nextChildren.push(result);
    }
  }
  node.children = nextChildren;
  return node;
}

/** Replaces matching prose text nodes with glossary term nodes for inline explainers. */
export function remarkGlossaryTerms(entries: readonly GlossaryEntryView[]) {
  return () => (tree: unknown) => {
    if (entries.length === 0) return;
    processNode(tree as MdastNode, entries, new Set<string>());
  };
}
