// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { getMemberCard } from "@/lib/leaderboards/api";
import { leaderboardBoard, leaderboardRow } from "@/lib/leaderboards/test-data";

import { BoardTable } from "./board-table";
import { LeaderboardPreview } from "./leaderboard-preview";

vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh: vi.fn() }) }));
vi.mock("@/lib/leaderboards/api", () => ({ getMemberCard: vi.fn(), reportMemberName: vi.fn() }));

afterEach(() => {
  cleanup();
  vi.clearAllMocks();
});

const lastRow = () => screen.getAllByRole("row").at(-1)!;
const viewerRow = (rank: number | null, points = 10) =>
  leaderboardRow({ rank, memberId: "me", name: "Ada", tier: "Bronze", points, isViewer: true });

describe("BoardTable", () => {
  it("shows rank, name, tier and points as text", () => {
    render(<BoardTable board={leaderboardBoard()} />);

    expect(screen.getAllByRole("columnheader").map((c) => c.textContent)).toEqual([
      "Rank",
      "Name",
      "Tier",
      "Kudos",
      "Points",
    ]);
    expect(within(lastRow()).getAllByRole("cell").map((c) => c.textContent)).toEqual([
      "1",
      "Grace",
      "Silver",
      "0",
      "90",
    ]);
  });

  it("shows kudos in the row and says who cheered the viewer", () => {
    const viewer = { ...viewerRow(2), kudos: 1 };

    render(
      <BoardTable
        board={leaderboardBoard({
          rows: [leaderboardRow({ kudos: 4 }), viewer],
          viewer: { row: viewer, hidden: false, nextAbove: null },
        })}
      />,
    );

    const [, other, own] = screen.getAllByRole("row");
    expect(within(other).getAllByRole("cell")[3].textContent).toBe("4");
    expect(other.textContent).not.toContain("cheered");
    expect(own.textContent).toContain("1 person cheered you this week");
  });

  it("adds the viewer's row below the listed rows when it is not one of them", () => {
    render(<BoardTable board={leaderboardBoard({ viewer: { row: viewerRow(72), hidden: false, nextAbove: null } })} />);

    expect(screen.getAllByRole("row")).toHaveLength(3);
    expect(within(lastRow()).getByText("72")).toBeTruthy();
    expect(within(lastRow()).getByText("You")).toBeTruthy();
    expect(within(lastRow()).getByText("Your row")).toBeTruthy();
  });

  it("marks the viewer's listed row and adds no second one", () => {
    const row = viewerRow(1);

    render(<BoardTable board={leaderboardBoard({ rows: [row], viewer: { row, hidden: false, nextAbove: null } })} />);

    expect(screen.getAllByRole("row")).toHaveLength(2);
    expect(within(lastRow()).getByText("You")).toBeTruthy();
  });

  it("shows a dash for a viewer with no rank", () => {
    render(
      <BoardTable board={leaderboardBoard({ viewer: { row: viewerRow(null, 0), hidden: false, nextAbove: null } })} />,
    );

    expect(within(lastRow()).getByText("—")).toBeTruthy();
  });

  it("marks a hidden viewer and links to Settings", () => {
    render(
      <BoardTable
        board={leaderboardBoard({ viewer: { row: viewerRow(2), hidden: true, nextAbove: null }, viewerState: "hidden" })}
      />,
    );

    expect(within(lastRow()).getByText("Hidden")).toBeTruthy();
    expect(screen.getByText(/You are hidden from leaderboards/)).toBeTruthy();
    expect(screen.getByRole("link", { name: "Open leaderboard settings" }).getAttribute("href")).toBe(
      "/settings#leaderboards",
    );
  });

  it("does not say nobody earned points above a hidden viewer's own points", () => {
    render(
      <BoardTable
        board={leaderboardBoard({ rows: [], viewer: { row: viewerRow(1), hidden: true, nextAbove: null }, viewerState: "hidden" })}
      />,
    );

    expect(screen.queryByText(/No one has earned/)).toBeNull();
    expect(within(lastRow()).getByText("10")).toBeTruthy();
  });

  it("asks a viewer without the Career Profile to add it", () => {
    render(<BoardTable board={leaderboardBoard({ viewerState: "not_selected" })} />);

    expect(screen.getByText("Add this Career Profile to appear here.")).toBeTruthy();
  });

  it("points a viewer without a member row to Settings", () => {
    render(<BoardTable board={leaderboardBoard({ viewerState: "no_member" })} />);

    expect(screen.getByText(/You are not on leaderboards yet/)).toBeTruthy();
    expect(screen.getByRole("link", { name: "Open leaderboard settings" })).toBeTruthy();
  });

  it.each([
    [
      { window: "week", level: "all" },
      "No one has earned Signal Points on this profile this week. Pass a Coding Lab challenge or finish an Interview to be the first.",
    ],
    [
      { window: "week", level: "all", profileKey: "engineering-manager" },
      "No one has earned Signal Points on this profile this week. Finish an Interview to be the first.",
    ],
    [
      { window: "all", level: "all" },
      "No one has earned Signal Points on this profile yet. Pass a Coding Lab challenge or finish an Interview to be the first.",
    ],
    [
      { window: "week", level: "mid" },
      "No one has earned Signal Points at this level this week. Finish a Mid-level Interview to be the first.",
    ],
    [
      { window: "all", level: "architect" },
      "No one has earned Signal Points at this level yet. Finish an Architect Interview to be the first.",
    ],
  ])("says why the board %o is empty", (view, text) => {
    render(<BoardTable board={leaderboardBoard({ rows: [], ...view })} />);

    expect(screen.getByText(text)).toBeTruthy();
    expect(screen.queryByRole("table")).toBeNull();
  });

  it("opens the player card of a name", async () => {
    vi.mocked(getMemberCard).mockReturnValue(new Promise(() => {}));
    render(<BoardTable board={leaderboardBoard()} />);

    fireEvent.click(screen.getByRole("button", { name: "Grace" }));

    expect(await screen.findByRole("dialog")).toBeTruthy();
    expect(getMemberCard).toHaveBeenCalledWith("m-1");
  });
});

describe("LeaderboardPreview", () => {
  it("shows the top 5 and a link to the board", () => {
    const rows = [1, 2, 3, 4, 5, 6].map((rank) =>
      leaderboardRow({ rank, memberId: `m-${rank}`, name: `Member ${rank}` }),
    );

    render(<LeaderboardPreview board={leaderboardBoard({ rows })} />);

    expect(screen.getAllByRole("row")).toHaveLength(6);
    expect(screen.queryByText("Member 6")).toBeNull();
    expect(screen.getByRole("link", { name: "View leaderboard" }).getAttribute("href")).toBe(
      "/career-profiles/dotnet-backend-engineer/leaderboard",
    );
  });

  it("shows a hidden viewer's own row when nobody else has points", () => {
    const viewer = { row: viewerRow(1), hidden: true, nextAbove: null };

    render(<LeaderboardPreview board={leaderboardBoard({ rows: [], viewer, viewerState: "hidden" })} />);

    expect(screen.queryByText(/No one has earned/)).toBeNull();
    expect(within(lastRow()).getByText("Hidden")).toBeTruthy();
  });

  it("says when the board could not load", () => {
    render(<LeaderboardPreview board={null} />);

    expect(screen.getByText("The leaderboard could not load.")).toBeTruthy();
  });
});
