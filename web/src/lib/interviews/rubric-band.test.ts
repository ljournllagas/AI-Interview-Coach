import { describe, expect, it } from "vitest";

import type { CareerProfileRubricStudy, RubricAnchorView } from "@/lib/career-profiles/types";

import { explainRubricBand } from "./rubric-band";

const standardAnchors: RubricAnchorView[] = [
  { band: "1-2", description: "Basic." },
  { band: "3-4", description: "Developing." },
  { band: "5-6", description: "Solid." },
  { band: "7-8", description: "Strong." },
  { band: "9-10", description: "Exceptional." },
];

function rubric(
  anchors: RubricAnchorView[] = standardAnchors,
): Pick<CareerProfileRubricStudy, "dimensions"> {
  return {
    dimensions: [
      {
        key: "technical_accuracy",
        displayName: "Technical accuracy",
        weight: 0.35,
        evidenceRequirement: "Show worked reasoning.",
        anchors,
      },
    ],
  };
}

describe("explainRubricBand", () => {
  it("maps_scores_to_current_and_next_bands", () => {
    expect(explainRubricBand(rubric(), "technical_accuracy", 7)).toEqual({
      current: { band: "7-8", description: "Strong." },
      next: { band: "9-10", description: "Exceptional." },
    });
    expect(explainRubricBand(rubric(), "technical_accuracy", 6.5)).toEqual({
      current: { band: "5-6", description: "Solid." },
      next: { band: "7-8", description: "Strong." },
    });
    expect(explainRubricBand(rubric(), "technical_accuracy", 10)).toEqual({
      current: { band: "9-10", description: "Exceptional." },
      next: null,
    });
    expect(explainRubricBand(rubric(), "technical_accuracy", 0)).toEqual({
      current: null,
      next: { band: "1-2", description: "Basic." },
    });
    expect(explainRubricBand(rubric(), "technical_accuracy", 4)).toEqual({
      current: { band: "3-4", description: "Developing." },
      next: { band: "5-6", description: "Solid." },
    });
    expect(explainRubricBand(rubric(), "technical_accuracy", 2.9)).toEqual({
      current: { band: "1-2", description: "Basic." },
      next: { band: "3-4", description: "Developing." },
    });
  });

  it("returns_no_bands_for_missing_or_out_of_range_inputs", () => {
    const empty = { current: null, next: null };
    for (const score of [null, undefined, Number.NaN, Number.POSITIVE_INFINITY, -0.1, 10.1]) {
      expect(explainRubricBand(rubric(), "technical_accuracy", score)).toEqual(empty);
    }
    expect(explainRubricBand(null, "technical_accuracy", 5)).toEqual(empty);
    expect(explainRubricBand(undefined, "technical_accuracy", 5)).toEqual(empty);
    expect(explainRubricBand(rubric(), "unknown_key", 5)).toEqual(empty);
    expect(explainRubricBand({ dimensions: [] }, "technical_accuracy", 5)).toEqual(empty);
    expect(explainRubricBand(rubric([]), "technical_accuracy", 5)).toEqual(empty);
  });

  it("ignores_malformed_and_duplicate_anchors_and_keeps_the_first_valid_band", () => {
    const anchors: RubricAnchorView[] = [
      { band: "abc", description: "Bad band." },
      { band: "10-2", description: "Reversed band." },
      { band: "7-8", description: "   " },
      { band: " 7-8 ", description: "  First strong.  " },
      { band: "7-8", description: "Duplicate strong." },
      { band: "5-6", description: "Solid." },
    ];

    expect(explainRubricBand(rubric(anchors), "technical_accuracy", 7)).toEqual({
      current: { band: "7-8", description: "First strong." },
      next: null,
    });
    expect(explainRubricBand(rubric(anchors), "technical_accuracy", 5)).toEqual({
      current: { band: "5-6", description: "Solid." },
      next: { band: "7-8", description: "First strong." },
    });
  });

  it("sorts_non_standard_bands_by_lower_bound_and_trims_output", () => {
    const anchors: RubricAnchorView[] = [
      { band: " 8-9 ", description: "  Advanced.  " },
      { band: " 1-3 ", description: "  Early.  " },
    ];

    expect(explainRubricBand(rubric(anchors), "technical_accuracy", 2)).toEqual({
      current: { band: "1-3", description: "Early." },
      next: { band: "8-9", description: "Advanced." },
    });
    expect(explainRubricBand(rubric(anchors), "technical_accuracy", 8.5)).toEqual({
      current: { band: "8-9", description: "Advanced." },
      next: null,
    });
  });

  it("tolerates_runtime_malformed_shapes", () => {
    const empty = { current: null, next: null };
    const malformedDimensions = [
      null,
      { dimensions: null },
      { dimensions: "not-an-array" },
      { dimensions: [null, "bad", 42] },
      {
        dimensions: [
          {
            key: "technical_accuracy",
            displayName: "Technical accuracy",
            weight: 0.35,
            evidenceRequirement: "",
            anchors: null,
          },
        ],
      },
      {
        dimensions: [
          {
            key: "technical_accuracy",
            displayName: "Technical accuracy",
            weight: 0.35,
            evidenceRequirement: "",
            anchors: [null, { band: 7, description: "Strong." }, { band: "7-8", description: null }],
          },
        ],
      },
    ] as unknown as Pick<CareerProfileRubricStudy, "dimensions">[];

    expect(explainRubricBand({ dimensions: null } as unknown as Pick<
      CareerProfileRubricStudy,
      "dimensions"
    >, "technical_accuracy", 5)).toEqual(empty);
    for (const candidate of malformedDimensions) {
      expect(explainRubricBand(candidate, "technical_accuracy", 7)).toEqual(empty);
    }
  });
});
