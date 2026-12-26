"use client";

import { useEffect, useRef, useState, type FormEvent, type KeyboardEvent } from "react";

import { MermaidDiagram } from "@/components/markdown/mermaid-diagram";
import { Button } from "@/components/ui/button";
import {
  boardLimits,
  boardToMermaid,
  nextNodeId,
  nodeKindLabels,
  type DesignBoard,
  type DesignLink,
  type NodeKind,
} from "@/lib/interviews/design-board";
import { applyMermaidText, type BoardDraft } from "@/lib/interviews/mermaid-board";

import { BoardList } from "./design-board-view";

const emptyBoard: DesignBoard = { version: 1, nodes: [], links: [] };
const noNode = { label: "", kind: "service" as NodeKind, note: "" };
const noLink = { from: "", to: "", label: "", mode: "sync" as DesignLink["mode"] };
const tabs = [
  ["list", "List"],
  ["mermaid", "Mermaid"],
] as const;
type Tab = (typeof tabs)[number][0];
const mermaidExample = `flowchart LR
  web[Web app] --> api[Orders API]
  api -.->|events| db[(Orders)]`;

/** One design board, edited as a list or as Mermaid text. */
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
  const [tab, setTab] = useState<Tab>("list");
  const [declined, setDeclined] = useState(false);
  const [failure, setFailure] = useState<{ text: string; message: string } | null>(null);
  const tabButtons = useRef(new Map<Tab, HTMLButtonElement>());
  const textRef = useRef<HTMLTextAreaElement>(null);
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

  /** A List change: the Mermaid text is now old, and a removed component leaves its id and kind. */
  const change = (nodes: DesignBoard["nodes"], links: DesignBoard["links"], setKinds = value.setKinds) => {
    const kept = new Set(nodes.map((item) => item.id));
    onChange({
      ...value,
      board: nodes.length === 0 ? null : { ...board, source: "list", nodes, links },
      ids: Object.fromEntries(Object.entries(value.ids).filter(([, id]) => kept.has(id))),
      setKinds: setKinds.filter((id) => kept.has(id)),
      textIsOld: true,
    });
  };

  const hasComments = (value.mermaidText ?? "").split("\n").some((line) => line.trim().startsWith("%%"));
  const asking = value.textIsOld && hasComments && !declined;
  const error =
    failure && !value.textIsOld && failure.text === value.mermaidText ? failure.message : null;

  const writeBoard = () =>
    onChange({
      ...value,
      mermaidText: boardToMermaid(board),
      ids: Object.fromEntries(board.nodes.map((item) => [item.id, item.id])),
      textIsOld: false,
    });

  const openTab = (next: Tab) => {
    if (next === tab) return;
    setTab(next);
    if (next !== "mermaid") return;
    setDeclined(false);
    const stale = value.textIsOld || value.mermaidText === null;
    const something = value.board !== null || value.mermaidText !== null;
    if (stale && something && !hasComments && !disabled) writeBoard();
  };

  const moveTab = (event: KeyboardEvent) => {
    if (event.key !== "ArrowLeft" && event.key !== "ArrowRight") return;
    event.preventDefault();
    const next = tab === "list" ? "mermaid" : "list";
    openTab(next);
    tabButtons.current.get(next)?.focus();
  };

  useEffect(() => {
    const text = value.mermaidText;
    if (value.textIsOld || text === null) return;

    let cancelled = false;
    const timer = setTimeout(() => {
      void applyMermaidText(value).then((result) => {
        // A later keystroke or List change wins.
        if (cancelled) return;
        setFailure(result.error && { text, message: result.error.message });
        if (!result.error) onChange(result.draft);
      });
    }, 400);

    return () => {
      cancelled = true;
      clearTimeout(timer);
    };
    // Only a new text starts a read; a List change marks the text old, which cancels one.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [value.mermaidText, value.textIsOld]);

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
    // A kind is the learner's own when they add the component or change its kind here.
    const chosen = board.nodes.find((item) => item.id === saved.id)?.kind !== saved.kind;
    change(
      editingNode === null
        ? [...board.nodes, saved]
        : board.nodes.map((item) => (item.id === saved.id ? saved : item)),
      board.links,
      chosen ? [...new Set([...value.setKinds, saved.id])] : value.setKinds,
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

      <div role="tablist" aria-label="Board input" className="flex gap-1 border-b border-border">
        {tabs.map(([key, text]) => (
          <button
            key={key}
            ref={(element) => {
              if (element) tabButtons.current.set(key, element);
              else tabButtons.current.delete(key);
            }}
            type="button"
            role="tab"
            id={`design-board-tab-${key}`}
            aria-selected={tab === key}
            aria-controls={`design-board-panel-${key}`}
            tabIndex={tab === key ? 0 : -1}
            onClick={() => openTab(key)}
            onKeyDown={moveTab}
            className="min-h-11 border-b-2 border-transparent px-4 text-sm font-semibold text-text-secondary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] aria-selected:border-primary aria-selected:text-text-primary"
          >
            {text}
          </button>
        ))}
      </div>

      {board.nodes.length > 0 && <MermaidDiagram code={boardToMermaid(board)} />}

      <div
        role="tabpanel"
        id="design-board-panel-list"
        aria-labelledby="design-board-tab-list"
        hidden={tab !== "list"}
        className={tab === "list" ? "flex flex-col gap-4" : undefined}
      >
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
        )}
      </div>

      {tab === "mermaid" && (
        <div
          role="tabpanel"
          id="design-board-panel-mermaid"
          aria-labelledby="design-board-tab-mermaid"
          className="flex min-w-0 flex-col gap-3"
        >
          {asking && (
            <div className="flex flex-col gap-2 rounded-field border border-border p-3">
              <p role="alert" className="text-sm text-text-primary">
                The list changed. Replace your Mermaid text with the board? Your comments are removed.
              </p>
              <div className="flex flex-wrap gap-2">
                <Button
                  type="button"
                  variant="secondary"
                  disabled={disabled}
                  onClick={() => {
                    writeBoard();
                    textRef.current?.focus();
                  }}
                >
                  Replace my text
                </Button>
                <Button
                  type="button"
                  variant="ghost"
                  onClick={() => {
                    setDeclined(true);
                    textRef.current?.focus();
                  }}
                >
                  Keep my text
                </Button>
              </div>
            </div>
          )}
          {value.textIsOld && declined && (
            <p role="status" className="text-sm text-text-secondary">
              This text is older than the list.
            </p>
          )}
          <label className="flex flex-col gap-1">
            <span className="field-label">Mermaid text</span>
            <textarea
              ref={textRef}
              className="field-textarea min-h-40 font-mono"
              spellCheck={false}
              maxLength={boardLimits.mermaidText}
              disabled={disabled}
              value={value.mermaidText ?? ""}
              aria-invalid={error !== null}
              onChange={(event) => onChange({ ...value, mermaidText: event.target.value, textIsOld: false })}
            />
          </label>
          {error && (
            <p role="alert" className="text-sm font-medium text-danger">
              {error}
            </p>
          )}
          <p className="text-xs text-text-secondary">
            Supported: flowchart or graph; components A[name], A(name), A([name]), A[[name]], A[(database)],
            A((name)), {"A{name}"}, A&gt;name] and A; links --&gt;, ---, ==&gt; and -.-&gt; (async), with |label|
            or -- label --&gt;; %% comments.
          </p>
          <pre className="overflow-x-auto rounded-field border border-border p-3 text-xs">
            <code>{mermaidExample}</code>
          </pre>
        </div>
      )}
    </section>
  );
}
