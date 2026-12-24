// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { ApiError } from "@/lib/api/errors";
import { getMemberCard, reportMemberName } from "@/lib/leaderboards/api";
import type { MemberCard } from "@/lib/leaderboards/types";

import { PlayerCard } from "./player-card";

vi.mock("@/lib/leaderboards/api", () => ({ getMemberCard: vi.fn(), reportMemberName: vi.fn() }));

afterEach(() => {
  cleanup();
  vi.clearAllMocks();
});

function card(overrides: Partial<MemberCard> = {}, profile: Partial<MemberCard["profiles"][number]> = {}): MemberCard {
  return {
    memberId: "m-1",
    name: "Grace",
    joinedMonth: "2026-12",
    isViewer: false,
    profiles: [
      {
        profileKey: "dotnet-backend-engineer",
        displayName: ".NET Backend Engineer",
        tier: "Silver",
        nextTier: null,
        pointsToNextTier: null,
        codingPasses: 4,
        interviews: 2,
        week: { points: 30, rank: 3 },
        all: { points: 120, rank: null },
        ...profile,
      },
    ],
    ...overrides,
  };
}

async function open(view: MemberCard) {
  vi.mocked(getMemberCard).mockResolvedValue(view);
  render(<PlayerCard memberId={view.memberId} onClose={() => {}} />);
  await screen.findByRole("heading", { name: view.name });
}

describe("PlayerCard", () => {
  it("shows the fields of the member", async () => {
    await open(card());

    const text = screen.getByRole("dialog").textContent;
    expect(text).toContain("Joined December 2026");
    expect(text).toContain(".NET Backend Engineer");
    expect(text).toContain("Silver");
    expect(text).toContain("Coding Lab passes4");
    expect(text).toContain("Interviews2");
    expect(text).toContain("This week30 points, rank 3");
    expect(text).toContain("All time120 points, no rank");
    expect(text).not.toContain("points to");
  });

  it("shows the points to the next tier when the API sends them", async () => {
    await open(card({ isViewer: true }, { nextTier: "Gold", pointsToNextTier: 480 }));

    expect(screen.getByText("480 points to Gold")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Report name" })).toBeNull();
  });

  it("reports the name that the reporter saw", async () => {
    vi.mocked(reportMemberName).mockResolvedValue(undefined);
    await open(card());

    fireEvent.click(screen.getByRole("button", { name: "Report name" }));

    expect(reportMemberName).toHaveBeenCalledWith("m-1", "Grace");
    expect(await screen.findByText("Report sent.")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Report name" })).toBeNull();
  });

  it("says when the name changed before the report", async () => {
    vi.mocked(reportMemberName).mockRejectedValue(new ApiError(409, "changed", "NAME_CHANGED"));
    await open(card());

    fireEvent.click(screen.getByRole("button", { name: "Report name" }));

    expect((await screen.findByRole("alert")).textContent).toBe(
      "This name changed. Close the card and try again.",
    );
  });

  it("shows why a card cannot be read", async () => {
    vi.mocked(getMemberCard).mockRejectedValue(
      new ApiError(404, "This member is not on the leaderboard. Reload the page.", "MEMBER_NOT_FOUND"),
    );
    render(<PlayerCard memberId="m-9" onClose={() => {}} />);

    expect((await screen.findByRole("alert")).textContent).toBe(
      "This member is not on the leaderboard. Reload the page.",
    );
  });

  it("calls onClose when it is closed", async () => {
    const onClose = vi.fn();
    vi.mocked(getMemberCard).mockResolvedValue(card());
    render(<PlayerCard memberId="m-1" onClose={onClose} />);

    fireEvent.click(await screen.findByRole("button", { name: "Close" }));

    expect(onClose).toHaveBeenCalled();
  });
});
