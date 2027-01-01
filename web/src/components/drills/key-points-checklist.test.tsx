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
import { MissNote, missNoteText } from "./miss-note";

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

function Harness({ levels = ["Needs practice", "Solid", "Strong"] }: { levels?: string[] }) {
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
      "You covered 1 of 4. Suggested rating: Needs practice. Choose a rating to save it.",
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

describe("MissNote", () => {
  const points = ["Name the `await` point", "Give an example"];

  it("lists only the unticked points, keeping inline code", () => {
    const { container } = render(<MissNote points={points} checked={[false, true]} />);
    expect(screen.getByText("Next time, add:")).toBeTruthy();
    expect(screen.getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "Name the await point",
    ]);
    expect(screen.getByText("await").tagName).toBe("CODE");
    expect(container.textContent).not.toContain("`");
    expect(missNoteText(points, [false, true])).toBe("Next time, add: Name the await point");
  });

  it("says to name every point before the reveal when all are ticked", () => {
    render(<MissNote points={points} checked={[true, true]} />);
    expect(
      screen.getByText(
        "You ticked every point. Next time, say them all before you reveal the answer.",
      ),
    ).toBeTruthy();
    expect(screen.queryByRole("list")).toBeNull();
  });

  it("starts with the first two points when nothing is ticked (R14, R15)", () => {
    const list = [...points, "Say when it fails"];
    render(<MissNote points={list} checked={[false, false, false]} />);
    expect(screen.getByText("Start with these, then add the rest next time:")).toBeTruthy();
    expect(screen.getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "Name the await point",
      "Give an example",
    ]);
    expect(missNoteText(list)).toBe(
      "Start with these, then add the rest next time: Name the await point; Give an example",
    );
  });

  it.each([1, 2])("lists every point of an item with %i (R14)", (count) => {
    render(<MissNote points={points.slice(0, count)} />);
    expect(screen.getByText("Next time, add:")).toBeTruthy();
    expect(screen.getAllByRole("listitem")).toHaveLength(count);
  });

  it("says to answer out loud first when the item has no points", () => {
    render(<MissNote points={[]} />);
    expect(
      screen.getByText("Next time, say your answer out loud first, then tick what you covered."),
    ).toBeTruthy();
    expect(screen.queryByRole("list")).toBeNull();
  });
});

describe("KeyPointsChecklist summary", () => {
  function Harness({ summary }: { summary?: string }) {
    const [state, setState] = useState<ChecklistState | undefined>();
    return (
      <KeyPointsChecklist
        idPrefix="summary"
        points={["First point"]}
        checked={state?.checked ?? []}
        onCheckedChange={(index, value) => setState((current) => toggleChecklist(current, index, value))}
        ratingLabels={["Needs practice", "Solid", "Strong"]}
        touched={state?.touched ?? false}
        summary={summary}
      />
    );
  }

  it.each(["", "My own words."])("replaces the rating text before and after a tick: %j", (summary) => {
    render(<Harness summary={summary} />);

    expect(screen.getByRole("status").textContent).toBe(summary);
    fireEvent.click(screen.getByRole("checkbox", { name: "First point" }));
    expect(screen.getByRole("status").textContent).toBe(summary);
  });

  it("keeps the rating text when there is no summary", () => {
    render(<Harness />);

    expect(screen.getByRole("status").textContent).toBe("Tick the points you covered to get a suggested rating.");
  });
});
