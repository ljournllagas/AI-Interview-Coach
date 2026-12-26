// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import type { Star } from "@/lib/interviews/types";

import { StarRow } from "./star-row";

function star(overrides: Partial<Star> = {}): Star {
  return {
    situation: { rating: "clear", evidence: "Named the release week." },
    task: { rating: "weak", evidence: "The goal stayed vague." },
    action: { rating: "missing", evidence: "No step of your own." },
    result: { rating: "clear", evidence: "Deploy time fell." },
    ownership: null,
    measurableResult: null,
    completeness: 2.5,
    ...overrides,
  };
}

afterEach(cleanup);

describe("StarRow", () => {
  it("shows_four_labelled_parts_with_a_rating_word_and_evidence", () => {
    render(<StarRow star={star()} />);

    expect(screen.getByRole("heading", { name: "STAR structure" })).toBeTruthy();
    expect(screen.getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "SituationClearNamed the release week.",
      "TaskWeakThe goal stayed vague.",
      "ActionMissingNo step of your own.",
      "ResultClearDeploy time fell.",
    ]);
    expect(screen.queryByText(/Your own actions/)).toBeNull();
    expect(screen.queryByText(/Measurable result/)).toBeNull();
  });

  it.each([
    ["own", "Your own actions: Clear"],
    ["mixed", "Your own actions: Partly. Say what you did yourself."],
    ["team", "Your own actions: Not shown. Say what you did yourself."],
  ] as const)("describes_ownership_%s", (ownership, line) => {
    render(<StarRow star={star({ ownership })} />);

    expect(screen.getByText(line)).toBeTruthy();
  });

  it.each([
    [true, "Measurable result: Yes"],
    [false, "Measurable result: No. Give a number or a concrete outcome."],
  ] as const)("describes_a_measurable_result_of_%s", (measurableResult, line) => {
    render(<StarRow star={star({ measurableResult })} />);

    expect(screen.getByText(line)).toBeTruthy();
  });
});
