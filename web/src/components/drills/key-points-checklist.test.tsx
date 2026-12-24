// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { useState } from "react";
import { afterEach, describe, expect, it } from "vitest";

import {
  checklistSuggestion,
  KeyPointsChecklist,
  suggestedRatingIndex,
  toggleChecklist,
  type ChecklistState,
} from "./key-points-checklist";

afterEach(cleanup);

describe("suggestedRatingIndex", () => {
  it("maps the covered share onto a three-level scale", () => {
    expect(suggestedRatingIndex(0, 4, 3)).toBe(0);
    expect(suggestedRatingIndex(1, 4, 3)).toBe(0);
    expect(suggestedRatingIndex(2, 4, 3)).toBe(1);
    expect(suggestedRatingIndex(3, 4, 3)).toBe(1);
    expect(suggestedRatingIndex(4, 4, 3)).toBe(2);
    expect(suggestedRatingIndex(1, 1, 3)).toBe(2);
  });

  it("suggests the top of a two-level scale only when every point is covered", () => {
    expect(suggestedRatingIndex(0, 3, 2)).toBe(0);
    expect(suggestedRatingIndex(2, 3, 2)).toBe(0);
    expect(suggestedRatingIndex(3, 3, 2)).toBe(1);
  });

  it("returns null when there is nothing to judge", () => {
    expect(suggestedRatingIndex(0, 0, 3)).toBeNull();
    expect(suggestedRatingIndex(1, 2, 1)).toBeNull();
  });
});

describe("checklist state helpers", () => {
  it("toggles a point, marks the list touched and suggests only once touched", () => {
    expect(checklistSuggestion(undefined, 3, 3)).toBeNull();
    const state = toggleChecklist(undefined, 1, true);
    expect(state).toEqual({ checked: [false, true], touched: true });
    expect(checklistSuggestion(state, 3, 3)).toBe(0);
    const cleared = toggleChecklist(state, 1, false);
    expect(cleared.touched).toBe(true);
    expect(checklistSuggestion(cleared, 3, 3)).toBe(0);
  });
});

function Harness({ levels = ["Needs more practice", "Solid", "Strong"] }: { levels?: string[] }) {
  const [state, setState] = useState<ChecklistState>({ checked: [], touched: false });
  return (
    <KeyPointsChecklist
      idPrefix="demo"
      points={["First point", "Second point", "Third point", "Fourth point"]}
      checked={state.checked}
      touched={state.touched}
      ratingLabels={levels}
      onCheckedChange={(index, value) => setState((current) => toggleChecklist(current, index, value))}
    />
  );
}

describe("KeyPointsChecklist", () => {
  it("renders each point as a labelled checkbox in a named group", () => {
    render(<Harness />);
    expect(screen.getByRole("group", { name: "Tick each point your answer covered" })).toBeTruthy();
    expect(screen.getAllByRole("checkbox")).toHaveLength(4);
    expect(screen.getByRole("checkbox", { name: "First point" })).toBeTruthy();
    expect(screen.getByRole("status").textContent).toBe(
      "Tick the points you covered to get a suggested rating.",
    );
  });

  it("updates the suggested rating as points are ticked, without saving anything", () => {
    render(<Harness />);
    fireEvent.click(screen.getByRole("checkbox", { name: "First point" }));
    expect(screen.getByRole("status").textContent).toBe(
      "You covered 1 of 4. Suggested rating: Needs more practice. Choose a rating to save it.",
    );
    fireEvent.click(screen.getByRole("checkbox", { name: "Second point" }));
    expect(screen.getByRole("status").textContent).toContain("Suggested rating: Solid.");
    fireEvent.click(screen.getByRole("checkbox", { name: "Third point" }));
    fireEvent.click(screen.getByRole("checkbox", { name: "Fourth point" }));
    expect(screen.getByRole("status").textContent).toContain(
      "You covered 4 of 4. Suggested rating: Strong.",
    );
  });

  it("renders nothing without points", () => {
    const { container } = render(
      <KeyPointsChecklist
        idPrefix="empty"
        points={[]}
        checked={[]}
        touched={false}
        ratingLabels={["Needs practice", "Got it"]}
        onCheckedChange={() => undefined}
      />,
    );
    expect(container.innerHTML).toBe("");
  });
});
