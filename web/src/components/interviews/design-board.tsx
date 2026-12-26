"use client";

import { useRef, useState, type FormEvent } from "react";

import { MermaidDiagram } from "@/components/markdown/mermaid-diagram";
import { Button } from "@/components/ui/button";
import {
  boardLimits,
  boardToMermaid,
  nextNodeId,
  nodeKindLabels,
  type BoardDraft,
  type DesignBoard,
  type DesignLink,
  type NodeKind,
} from "@/lib/interviews/design-board";

import { BoardList } from "./design-board-view";

const emptyBoard: DesignBoard = { version: 1, nodes: [], links: [] };
const noNode = { label: "", kind: "service" as NodeKind, note: "" };
const noLink = { from: "", to: "", label: "", mode: "sync" as DesignLink["mode"] };

/** The List tab: add, edit and remove the components and links of a design board. */
export function DesignBoardEditor({
  value,
  onChange,
  disabled = false,
}: {
  value: BoardDraft;
  onChange: (next: BoardDraft) => void;
  disabled?: boolean;
}) {
  const board = value.board ?? emptyBoard;
  const [node, setNode] = useState(noNode);
  const [link, setLink] = useState(noLink);
  const [editingNode, setEditingNode] = useState<string | null>(null);
  const [editingLink, setEditingLink] = useState<number | null>(null);
  const nameRef = useRef<HTMLInputElement>(null);
  const fromRef = useRef<HTMLSelectElement>(null);
  const editButtons = useRef(new Map<string, HTMLButtonElement>());

  const label = (id: string) => board.nodes.find((item) => item.id === id)?.label ?? id;
  const linkName = (item: DesignLink) => `${label(item.from)} to ${label(item.to)}`;
  // A select keeps the chosen component while it exists, else starts from the first and the second.
  const pick = (id: string, fallback: number) =>
    board.nodes.some((item) => item.id === id)
      ? id
      : (board.nodes[fallback] ?? board.nodes[0])?.id ?? "";
  const from = pick(link.from, 0);
  const to = pick(link.to, 1);

  const change = (nodes: DesignBoard["nodes"], links: DesignBoard["links"]) =>
    onChange({ ...value, board: nodes.length === 0 ? null : { ...board, source: "list", nodes, links } });

  const focusEdit = (key: string) => editButtons.current.get(key)?.focus();

  const closeNode = () => {
    setNode(noNode);
    setEditingNode(null);
  };

  const closeLink = () => {
    setLink(noLink);
    setEditingLink(null);
  };

  const full = editingNode === null && board.nodes.length >= boardLimits.nodes;
  const linksFull = editingLink === null && board.links.length >= boardLimits.links;

  const saveNode = (event: FormEvent) => {
    event.preventDefault();
    const name = node.label.trim();
    if (name === "" || full || disabled) return;

    const saved = {
      id: editingNode ?? nextNodeId(board),
      label: name,
      kind: node.kind,
      ...(node.note.trim() && { note: node.note.trim() }),
    };
    change(
      editingNode === null
        ? [...board.nodes, saved]
        : board.nodes.map((item) => (item.id === saved.id ? saved : item)),
      board.links,
    );
    if (editingNode === null) nameRef.current?.focus();
    else focusEdit(saved.id);
    closeNode();
  };

  const saveLink = (event: FormEvent) => {
    event.preventDefault();
    if (from === "" || linksFull || disabled) return;

    const saved = {
      from,
      to,
      ...(link.label.trim() && { label: link.label.trim() }),
      mode: link.mode,
    };
    change(
      board.nodes,
      editingLink === null
        ? [...board.links, saved]
        : board.links.map((item, index) => (index === editingLink ? saved : item)),
    );
    if (editingLink === null) fromRef.current?.focus();
    else focusEdit(`link-${editingLink}`);
    closeLink();
  };

  const rowButtons = (key: string, name: string, edit: () => void, remove: () => void) => (
    <span className="flex gap-1">
      <Button
        ref={(element: HTMLButtonElement | null) => {
          if (element) editButtons.current.set(key, element);
          else editButtons.current.delete(key);
        }}
        type="button"
        variant="ghost"
        size="sm"
        disabled={disabled}
        aria-label={`Edit ${name}`}
        onClick={edit}
      >
        Edit
      </Button>
      <Button
        type="button"
        variant="ghost"
        size="sm"
        disabled={disabled}
        aria-label={`Remove ${name}`}
        onClick={remove}
      >
        Remove
      </Button>
    </span>
  );

  return (
    <section aria-labelledby="design-board-heading" className="flex min-w-0 flex-col gap-4">
      <div className="flex flex-wrap items-baseline justify-between gap-2">
        <h2 id="design-board-heading" className="font-heading text-base font-semibold text-text-primary">
          Design board
        </h2>
        <p className="flex gap-3 text-xs text-text-muted">
          <span>{`${board.nodes.length} of ${boardLimits.nodes} components`}</span>
          <span>{`${board.links.length} of ${boardLimits.links} links`}</span>
        </p>
      </div>

      <form onSubmit={saveNode}>
        <fieldset disabled={disabled} className="grid min-w-0 gap-3 sm:grid-cols-3">
          <label className="flex flex-col gap-1">
            <span className="field-label">Component name</span>
            <input
              ref={nameRef}
              className="field-input"
              maxLength={boardLimits.label}
              value={node.label}
              onChange={(event) => setNode({ ...node, label: event.target.value })}
            />
          </label>
          <label className="flex flex-col gap-1">
            <span className="field-label">Component type</span>
            <select
              className="field-input"
              value={node.kind}
              onChange={(event) => setNode({ ...node, kind: event.target.value as NodeKind })}
            >
              {Object.entries(nodeKindLabels).map(([kind, text]) => (
                <option key={kind} value={kind}>
                  {text}
                </option>
              ))}
            </select>
          </label>
          <label className="flex flex-col gap-1">
            <span className="field-label">Note (optional)</span>
            <input
              className="field-input"
              maxLength={boardLimits.note}
              value={node.note}
              onChange={(event) => setNode({ ...node, note: event.target.value })}
            />
          </label>
          <div className="flex flex-wrap gap-2 sm:col-span-3">
            <Button type="submit" variant="secondary" disabled={full || node.label.trim() === ""}>
              {editingNode === null ? "Add component" : "Save component"}
            </Button>
            {editingNode !== null && (
              <Button
                type="button"
                variant="ghost"
                onClick={() => {
                  focusEdit(editingNode);
                  closeNode();
                }}
              >
                Cancel
              </Button>
            )}
          </div>
        </fieldset>
      </form>

      <form onSubmit={saveLink}>
        <fieldset disabled={disabled} className="grid min-w-0 gap-3 sm:grid-cols-4">
          {(["from", "to"] as const).map((end) => (
            <label key={end} className="flex min-w-0 flex-col gap-1">
              <span className="field-label">{end === "from" ? "From" : "To"}</span>
              <select
                ref={end === "from" ? fromRef : undefined}
                className="field-input"
                value={end === "from" ? from : to}
                onChange={(event) => setLink({ ...link, [end]: event.target.value })}
              >
                {board.nodes.map((item) => (
                  <option key={item.id} value={item.id}>
                    {item.label}
                  </option>
                ))}
              </select>
            </label>
          ))}
          <label className="flex flex-col gap-1">
            <span className="field-label">Link label (optional)</span>
            <input
              className="field-input"
              maxLength={boardLimits.label}
              value={link.label}
              onChange={(event) => setLink({ ...link, label: event.target.value })}
            />
          </label>
          <label className="flex flex-col gap-1">
            <span className="field-label">Call type</span>
            <select
              className="field-input"
              value={link.mode}
              onChange={(event) => setLink({ ...link, mode: event.target.value as DesignLink["mode"] })}
            >
              <option value="sync">Sync</option>
              <option value="async">Async</option>
            </select>
          </label>
          <div className="flex flex-wrap gap-2 sm:col-span-4">
            <Button type="submit" variant="secondary" disabled={linksFull || board.nodes.length === 0}>
              {editingLink === null ? "Add link" : "Save link"}
            </Button>
            {editingLink !== null && (
              <Button
                type="button"
                variant="ghost"
                onClick={() => {
                  focusEdit(`link-${editingLink}`);
                  closeLink();
                }}
              >
                Cancel
              </Button>
            )}
          </div>
        </fieldset>
      </form>

      {board.nodes.length > 0 && (
        <>
          <MermaidDiagram code={boardToMermaid(board)} />
          <BoardList
            board={board}
            nodeActions={(index) => {
              const item = board.nodes[index];
              return rowButtons(
                item.id,
                `component ${item.label}`,
                () => {
                  setNode({ label: item.label, kind: item.kind, note: item.note ?? "" });
                  setEditingNode(item.id);
                  nameRef.current?.focus();
                },
                () => {
                  change(
                    board.nodes.filter((other) => other.id !== item.id),
                    board.links.filter((other) => other.from !== item.id && other.to !== item.id),
                  );
                  closeNode();
                  closeLink();
                  nameRef.current?.focus();
                },
              );
            }}
            linkActions={(index) => {
              const item = board.links[index];
              return rowButtons(
                `link-${index}`,
                `link ${linkName(item)}`,
                () => {
                  setLink({ from: item.from, to: item.to, label: item.label ?? "", mode: item.mode });
                  setEditingLink(index);
                  fromRef.current?.focus();
                },
                () => {
                  change(board.nodes, board.links.filter((_, other) => other !== index));
                  closeLink();
                  fromRef.current?.focus();
                },
              );
            }}
          />
        </>
      )}
    </section>
  );
}
