// @vitest-environment jsdom
import { cleanup, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import { DesignStageBar } from "./design-stage-bar";

afterEach(cleanup);

const stages = [
  { key: "requirements", endsAtSecond: 360 },
  { key: "high_level", endsAtSecond: 900 },
  { key: "deep_dive", endsAtSecond: 1860 },
  { key: "failure", endsAtSecond: 2340 },
  { key: "summary", endsAtSecond: null },
];

const current = () => screen.getByRole("listitem", { current: "step" });

describe("DesignStageBar", () => {
  it("lists_the_stages_and_marks_the_current_one_in_text_with_its_time_left", () => {
    render(<DesignStageBar stages={stages} current="high_level" activeSeconds={400} durationMinutes={45} />);

    expect(screen.getAllByRole("listitem").map((item) => item.querySelector("[data-stage-name]")?.textContent)).toEqual([
      "Requirements",
      "High-level design",
      "Deep dive",
      "Failure and scale",
      "Summary",
    ]);
    expect(within(current()).getByText("Current")).toBeTruthy();
    expect(current().textContent).toContain("High-level design");
    expect(current().textContent).toContain("8:20 left");
    expect(screen.getAllByText("Current")).toHaveLength(1);
  });

  it("never_shows_a_time_left_below_zero", () => {
    render(<DesignStageBar stages={stages} current="requirements" activeSeconds={500} durationMinutes={45} />);

    expect(current().textContent).toContain("0:00 left");
  });

  it("shows_the_time_left_of_the_interview_in_the_summary", () => {
    render(<DesignStageBar stages={stages} current="summary" activeSeconds={2400} durationMinutes={45} />);

    expect(current().textContent).toContain("5:00 left");
  });

  it("announces_a_stage_change_and_stays_silent_on_first_render", () => {
    const view = render(
      <DesignStageBar stages={stages} current="requirements" activeSeconds={0} durationMinutes={45} />,
    );
    const live = screen.getByRole("status");
    expect(live.getAttribute("aria-live")).toBe("polite");
    expect(live.textContent).toBe("");

    view.rerender(<DesignStageBar stages={stages} current="high_level" activeSeconds={60} durationMinutes={45} />);

    expect(live.textContent).toBe("Stage: High-level design");
  });

  it("marks_no_stage_before_the_first_question", () => {
    render(<DesignStageBar stages={stages} current={null} activeSeconds={0} durationMinutes={45} />);

    expect(screen.queryByText("Current")).toBeNull();
    expect(screen.getAllByRole("listitem")).toHaveLength(5);
  });
});
