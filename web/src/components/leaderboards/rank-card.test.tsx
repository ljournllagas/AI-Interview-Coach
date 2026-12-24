// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import { leaderboardBoard, leaderboardRow } from "@/lib/leaderboards/test-data";
import type { LeaderboardBoard } from "@/lib/leaderboards/types";

import { RankCard } from "./rank-card";

afterEach(cleanup);

function board(
  points: number,
  viewer: Partial<NonNullable<LeaderboardBoard["viewer"]>> = {},
  rank: number | null = 4,
): LeaderboardBoard {
  return leaderboardBoard({
    viewer: {
      row: leaderboardRow({ rank, memberId: "me", tier: "Silver", points, isViewer: true }),
      hidden: false,
      nextAbove: { points: 12, name: "Learner 0193" },
      ...viewer,
    },
  });
}

const text = () => document.body.textContent;

describe("RankCard", () => {
  it("shows this week's points, rank, gap, tier and the board link", () => {
    render(<RankCard board={board(90)} />);

    expect(screen.getByText("90 points this week")).toBeTruthy();
    expect(screen.getByText("Rank 4")).toBeTruthy();
    expect(screen.getByText("12 points behind Learner 0193")).toBeTruthy();
    expect(screen.getByText("Silver")).toBeTruthy();
    expect(screen.getByRole("link", { name: "View leaderboard" }).getAttribute("href")).toBe(
      "/career-profiles/dotnet-backend-engineer/leaderboard",
    );
    expect(text()).not.toContain("Hidden");
  });

  it("says point for a gap of 1", () => {
    render(<RankCard board={board(90, { nextAbove: { points: 1, name: "Grace" } })} />);

    expect(screen.getByText("1 point behind Grace")).toBeTruthy();
  });

  it("shows no gap at rank 1", () => {
    render(<RankCard board={board(90, { nextAbove: null }, 1)} />);

    expect(screen.getByText("Rank 1")).toBeTruthy();
    expect(text()).not.toContain("behind");
  });

  it("shows no rank with 0 points", () => {
    render(<RankCard board={board(0, { nextAbove: null }, null)} />);

    expect(screen.getByText("No points this week")).toBeTruthy();
    expect(text()).not.toContain("Rank");
  });

  it("shows kudos and open challenges", () => {
    const value = board(90);
    value.viewer!.row.kudos = 1;
    value.viewer!.openChallenges = 1;

    const { rerender } = render(<RankCard board={value} />);

    expect(screen.getByText("1 person cheered you this week")).toBeTruthy();
    expect(screen.getByText("1 open challenge")).toBeTruthy();

    value.viewer!.row.kudos = 3;
    value.viewer!.openChallenges = 2;
    rerender(<RankCard board={{ ...value }} />);

    expect(screen.getByText("3 people cheered you this week")).toBeTruthy();
    expect(screen.getByText("2 open challenges")).toBeTruthy();
  });

  it("says nothing of kudos or challenges at 0", () => {
    render(<RankCard board={board(90)} />);

    expect(text()).not.toContain("cheered");
    expect(text()).not.toContain("challenge");
  });

  it("marks a hidden viewer", () => {
    render(<RankCard board={board(90, { hidden: true })} />);

    expect(screen.getByText("Hidden")).toBeTruthy();
  });

  it.each([
    [null],
    [leaderboardBoard({ viewerState: "no_member" })],
    [leaderboardBoard({ viewerState: "not_selected" })],
  ])("renders nothing without the viewer's row", (value) => {
    const { container } = render(<RankCard board={value} />);

    expect(container.innerHTML).toBe("");
  });
});
