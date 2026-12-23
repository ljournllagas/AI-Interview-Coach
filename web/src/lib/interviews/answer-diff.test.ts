import { describe, expect, it } from "vitest";

import { additionsRepeatStrongerAnswer, diffAnswer } from "./answer-diff";

describe("diffAnswer", () => {
  it("returns_null_for_missing_blank_or_non_string_inputs", () => {
    expect(diffAnswer(null, "x")).toBeNull();
    expect(diffAnswer("x", undefined)).toBeNull();
    expect(diffAnswer("   ", "x")).toBeNull();
    expect(diffAnswer("x", "")).toBeNull();
    expect(diffAnswer(42 as never, "x")).toBeNull();
  });

  it("returns_null_after_normalizing_whitespace_and_line_endings", () => {
    expect(diffAnswer("Use   a cache. \r\n", "Use a cache.\n")).toBeNull();
    expect(diffAnswer("Use a cache.", "Use a cache.")).toBeNull();
  });

  it("pairs_a_single_sentence_replacement_as_changed", () => {
    expect(diffAnswer("Use a cache.", "Add a cache.")).toEqual({
      parts: [{ kind: "changed", before: "Use a cache.", after: "Add a cache." }],
      additions: ["Add a cache."],
      counts: { added: 0, removed: 0, changed: 1 },
    });
  });

  it("reports_a_trailing_added_sentence", () => {
    expect(diffAnswer("Use a cache.", "Use a cache. It lowers latency.")).toEqual({
      parts: [
        { kind: "same", text: "Use a cache." },
        { kind: "added", text: "It lowers latency." },
      ],
      additions: ["It lowers latency."],
      counts: { added: 1, removed: 0, changed: 0 },
    });
  });

  it("reports_a_removed_sentence", () => {
    expect(diffAnswer("Use a cache. It lowers latency.", "Use a cache.")).toEqual({
      parts: [
        { kind: "same", text: "Use a cache." },
        { kind: "removed", text: "It lowers latency." },
      ],
      additions: [],
      counts: { added: 0, removed: 1, changed: 0 },
    });
  });

  it("pairs_gap_removals_and_additions_and_keeps_leftovers", () => {
    expect(diffAnswer("A. B. End.", "C. End.")).toEqual({
      parts: [
        { kind: "changed", before: "A.", after: "C." },
        { kind: "removed", text: "B." },
        { kind: "same", text: "End." },
      ],
      additions: ["C."],
      counts: { added: 0, removed: 1, changed: 1 },
    });

    expect(
      diffAnswer("Use a cache. Keep metrics.", "Add a cache. Keep metrics. Log misses."),
    ).toEqual({
      parts: [
        { kind: "changed", before: "Use a cache.", after: "Add a cache." },
        { kind: "same", text: "Keep metrics." },
        { kind: "added", text: "Log misses." },
      ],
      additions: ["Add a cache.", "Log misses."],
      counts: { added: 1, removed: 0, changed: 1 },
    });
  });

  it("orders_additions_by_part_order_across_changed_and_added", () => {
    expect(diffAnswer("A. O. B.", "A. X. B. Y.")).toEqual({
      parts: [
        { kind: "same", text: "A." },
        { kind: "changed", before: "O.", after: "X." },
        { kind: "same", text: "B." },
        { kind: "added", text: "Y." },
      ],
      additions: ["X.", "Y."],
      counts: { added: 1, removed: 0, changed: 1 },
    });
  });

  it("caps_additions_at_four_and_clips_by_code_point", () => {
    const capped = diffAnswer("Start.", "Start. One. Two. Three. Four. Five.");
    expect(capped?.additions).toEqual(["One.", "Two.", "Three.", "Four."]);

    const long = "😀".repeat(161) + ".";
    const clipped = diffAnswer("Start.", "Start. " + long);
    expect(clipped?.additions[0]).toBe("😀".repeat(159) + "…");
    expect(Array.from(clipped?.additions[0] ?? "")).toHaveLength(160);
  });

  it("rejects_inputs_over_character_or_segment_bounds", () => {
    expect(diffAnswer("a".repeat(12001), "b")).toBeNull();
    const many = Array.from({ length: 161 }, (_, index) => `S${index + 1}.`).join(" ");
    expect(diffAnswer(many, "Start.")).toBeNull();
  });

  it("splits_lines_and_sentences_while_preserving_literal_text", () => {
    expect(diffAnswer("Line one\r\nLine two", "Line one\nLine changed")).toEqual({
      parts: [
        { kind: "same", text: "Line one" },
        { kind: "changed", before: "Line two", after: "Line changed" },
      ],
      additions: ["Line changed"],
      counts: { added: 0, removed: 0, changed: 1 },
    });

    expect(diffAnswer("Ship it. Done.", "Ship It. Done.")).toEqual({
      parts: [
        { kind: "changed", before: "Ship it.", after: "Ship It." },
        { kind: "same", text: "Done." },
      ],
      additions: ["Ship It."],
      counts: { added: 0, removed: 0, changed: 1 },
    });

    const markup = diffAnswer("Use <script>alert(1)</script>.", "Avoid <b>raw</b> HTML.");
    expect(markup?.parts).toEqual([
      {
        kind: "changed",
        before: "Use <script>alert(1)</script>.",
        after: "Avoid <b>raw</b> HTML.",
      },
    ]);
  });

  it("breaks_lcs_ties_deterministically_toward_removal", () => {
    expect(diffAnswer("A. B.", "B. A.")).toEqual({
      parts: [
        { kind: "removed", text: "A." },
        { kind: "same", text: "B." },
        { kind: "added", text: "A." },
      ],
      additions: ["A."],
      counts: { added: 1, removed: 1, changed: 0 },
    });
  });

  it("decides_repetition_from_the_diff_parts", () => {
    expect(additionsRepeatStrongerAnswer(diffAnswer("Old answer.", "New answer.")!)).toBe(true);
    expect(
      additionsRepeatStrongerAnswer(diffAnswer("Old answer.", "New answer. More detail.")!),
    ).toBe(true);
    expect(additionsRepeatStrongerAnswer(diffAnswer("Keep. Old.", "Keep. New.")!)).toBe(false);
    expect(additionsRepeatStrongerAnswer(diffAnswer("Old. Drop.", "Old.")!)).toBe(false);
  });

  it("treats_five_sentence_and_200_character_replacements_as_the_whole_stronger_answer", () => {
    const fiveSentences = "One. Two. Three. Four. Five.";
    const fiveDiff = diffAnswer("Old answer.", fiveSentences);
    expect(fiveDiff?.parts.some((part) => part.kind === "same")).toBe(false);
    expect(additionsRepeatStrongerAnswer(fiveDiff!)).toBe(true);

    const longSentence = `${"a".repeat(199)}.`;
    expect(Array.from(longSentence)).toHaveLength(200);
    const longDiff = diffAnswer("Old answer.", longSentence);
    expect(longDiff?.parts.some((part) => part.kind === "same")).toBe(false);
    expect(additionsRepeatStrongerAnswer(longDiff!)).toBe(true);
  });

  it("stays_content_agnostic_for_punctuation_only_stronger_text", () => {
    expect(diffAnswer("Use a cache.", "…")).toEqual({
      parts: [{ kind: "changed", before: "Use a cache.", after: "…" }],
      additions: ["…"],
      counts: { added: 0, removed: 0, changed: 1 },
    });
  });
});
