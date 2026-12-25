import { describe, expect, it } from "vitest";

import { remarkGlossaryTerms } from "./remark-glossary";
import { segmentGlossaryText } from "./match";
import type { GlossaryEntryView } from "./types";

function entry(id: string, term: string, aliases: string[] = []): GlossaryEntryView {
  return {
    id,
    term,
    aliases,
    definition: "Definition text.",
    example: null,
    relatedTermIds: [],
    relatedCompetencies: [],
    relatedQuestions: [],
  };
}

function matched(segments: ReturnType<typeof segmentGlossaryText>) {
  return segments.filter((segment) => segment.entryId !== null);
}

describe("segmentGlossaryText", () => {
  it("matches literal terms and aliases case-insensitively on whole-word boundaries", () => {
    const entries = [entry("idempotency", "Idempotency", ["idempotent"]), entry("race", "Race")];
    const segments = segmentGlossaryText(
      "An idempotent, IDEMPOTENCY-safe request avoids race conditions and idempotently repeats.",
      entries,
    );

    expect(matched(segments).map((segment) => [segment.entryId, segment.text])).toEqual([
      ["idempotency", "idempotent"],
      ["race", "race"],
    ]);
    expect(segments.map((segment) => segment.text).join("")).toBe(
      "An idempotent, IDEMPOTENCY-safe request avoids race conditions and idempotently repeats.",
    );
    expect(matched(segmentGlossaryText("Use IDEMPOTENT here.", entries)).map((segment) => segment.text)).toEqual([
      "IDEMPOTENT",
    ]);
  });

  it("keeps acronym case so ordinary words stay plain", () => {
    const entries = [entry("did", "Difference-in-differences", ["DiD"]), entry("ndcg", "nDCG")];
    const found = (text: string) => matched(segmentGlossaryText(text, entries)).map((segment) => segment.text);

    expect(found("What did you do? Did it work?")).toEqual([]);
    expect(found("Use DiD and NDCG.")).toEqual(["DiD", "NDCG"]);
  });

  it("links DI lifetime keywords only when the prompt is about lifetimes", () => {
    const entries = [entry("scoped", "Scoped"), entry("transient", "Transient")];
    const found = (text: string, context?: string) =>
      matched(segmentGlossaryText(text, entries, new Set(), context)).map((segment) => segment.text);

    expect(found("Retry transient errors with a scoped token.")).toEqual([]);
    expect(found("Compare transient and scoped lifetimes.")).toEqual(["transient", "scoped"]);
    expect(found("Inject a scoped ", "Inject a scoped `DbContext` into a singleton.")).toEqual(["scoped"]);
  });

  it("treats Unicode letters, numbers and underscore as word characters", () => {
    const entries = [entry("idem", "idem"), entry("cafe", "café")];
    const segments = segmentGlossaryText("idem_x, 1idem, idem1, idem. café, cafés, xcafé", entries);

    expect(matched(segments).map((segment) => segment.text)).toEqual(["idem", "café"]);
  });

  it("chooses the longest match at each position with id tie-break and never overlaps", () => {
    const entries = [entry("model", "model"), entry("language-model", "language model"), entry("a", "language")];
    const segments = segmentGlossaryText("A language model handles model input.", entries);

    expect(matched(segments).map((segment) => [segment.entryId, segment.text])).toEqual([
      ["language-model", "language model"],
      ["model", "model"],
    ]);
  });

  it("emits at most one explainer per entry id per document and keeps later occurrences plain", () => {
    const seen = new Set<string>();
    const entries = [entry("retry", "Retry"), entry("tries", "tries")];
    const segments = segmentGlossaryText("Retry now. retry later. Retry tries.", entries, seen);

    expect(matched(segments).map((segment) => [segment.entryId, segment.text])).toEqual([
      ["retry", "Retry"],
      ["tries", "tries"],
    ]);
    expect(seen.has("retry")).toBe(true);
    expect(segments.map((segment) => segment.text).join("")).toBe("Retry now. retry later. Retry tries.");
  });

  it("returns unchanged text for empty entries or unmatched input and an empty list for empty text", () => {
    expect(segmentGlossaryText("", [entry("a-one", "alpha")])).toEqual([]);
    expect(segmentGlossaryText("plain text", [])).toEqual([{ text: "plain text", entryId: null }]);
    expect(segmentGlossaryText("plain text", [entry("a-one", "alpha")])).toEqual([
      { text: "plain text", entryId: null },
    ]);
  });

  it("skips protected mdast subtrees and recurses through prose containers", () => {
    const entries = [entry("alpha", "alpha")];
    const skippedTypes = [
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
    ];
    const skippedTree = {
      type: "root",
      children: skippedTypes.map((type) => ({
        type,
        children: [{ type: "text", value: "alpha" }],
      })),
    };
    remarkGlossaryTerms(entries)()(skippedTree);
    expect(
      skippedTree.children.some((node) => {
        const children = (node as { children?: Array<{ type?: string }> }).children ?? [];
        return children.some((child) => child.type === "glossaryTerm");
      }),
    ).toBe(false);

    const proseTree = {
      type: "root",
      children: [
        {
          type: "paragraph",
          children: [
            {
              type: "emphasis",
              children: [{ type: "text", value: "alpha" }],
            },
          ],
        },
        {
          type: "blockquote",
          children: [{ type: "list", children: [{ type: "listItem", children: [{ type: "text", value: "alpha" }] }] }],
        },
      ],
    };
    remarkGlossaryTerms(entries)()(proseTree);
    expect(JSON.stringify(proseTree)).toContain('"data-glossary-term":"alpha"');
    expect(JSON.stringify(proseTree)).toContain('"hName":"span"');
  });

  it("matches independently per text node and never spans inline splits", () => {
    const entries = [entry("idempotent", "idempotent")];
    const first = segmentGlossaryText("idem", entries);
    const second = segmentGlossaryText("potent", entries);

    expect(matched(first)).toEqual([]);
    expect(matched(second)).toEqual([]);

    const tree = {
      type: "root",
      children: [
        {
          type: "paragraph",
          children: [
            { type: "text", value: "Use idem" },
            { type: "emphasis", children: [{ type: "text", value: "potent" }] },
            { type: "text", value: " here" },
          ],
        },
      ],
    };
    remarkGlossaryTerms(entries)()(tree);
    const paragraph = tree.children[0] as { children: Array<{ type?: string }> };
    expect(paragraph.children.map((child) => child.type)).toEqual(["text", "emphasis", "text"]);
  });
});
