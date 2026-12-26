import type { ReactNode } from "react";

import { MermaidDiagram } from "@/components/markdown/mermaid-diagram";
import { boardToMermaid, nodeKindLabels, type DesignBoard } from "@/lib/interviews/design-board";

/** The components and links of a board as text; the editor adds its buttons to each row. */
export function BoardList({
  board,
  nodeActions,
  linkActions,
}: {
  board: DesignBoard;
  nodeActions?: (index: number) => ReactNode;
  linkActions?: (index: number) => ReactNode;
}) {
  const name = (id: string) => board.nodes.find((node) => node.id === id)?.label ?? id;
  const row = "flex flex-wrap items-center justify-between gap-2";
  const text = "min-w-0 break-words";

  return (
    <div className="flex flex-col gap-3 text-sm text-text-secondary">
      <ul aria-label="Components" className="flex flex-col gap-1">
        {board.nodes.map((node, index) => (
          <li key={node.id} className={row}>
            <span className={text}>
              {`${node.label} (${nodeKindLabels[node.kind] ?? node.kind})${node.note ? ` · ${node.note}` : ""}`}
            </span>
            {nodeActions?.(index)}
          </li>
        ))}
      </ul>
      {board.links.length > 0 && (
        <ul aria-label="Links" className="flex flex-col gap-1">
          {board.links.map((link, index) => (
            <li key={index} className={row}>
              <span className={text}>
                {`${name(link.from)} → ${name(link.to)} · ${link.mode}${link.label ? ` · ${link.label}` : ""}`}
              </span>
              {linkActions?.(index)}
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

/** A saved board, read-only: the drawing with its components and links under it. */
export function DesignBoardView({ board }: { board: DesignBoard }) {
  return (
    <div className="flex min-w-0 flex-col gap-2">
      <p className="text-xs font-medium tracking-[0.12em] text-text-muted uppercase">Design board</p>
      <MermaidDiagram code={boardToMermaid(board)} />
      <BoardList board={board} />
    </div>
  );
}
