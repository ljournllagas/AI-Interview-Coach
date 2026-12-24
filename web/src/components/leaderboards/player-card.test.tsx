// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { ApiError } from "@/lib/api/errors";
import {
  block,
  follow,
  getMemberCard,
  reportMemberName,
  sendChallenge,
  sendKudos,
  takeBackKudos,
  unfollow,
} from "@/lib/leaderboards/api";
import type { MemberCard } from "@/lib/leaderboards/types";

import { PlayerCard } from "./player-card";

vi.mock("@/lib/leaderboards/api", () => ({
  block: vi.fn(),
  follow: vi.fn(),
  getMemberCard: vi.fn(),
  reportMemberName: vi.fn(),
  sendChallenge: vi.fn(),
  sendKudos: vi.fn(),
  takeBackKudos: vi.fn(),
  unfollow: vi.fn(),
}));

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
  const onClose = vi.fn();
  const onChanged = vi.fn();
  render(<PlayerCard memberId={view.memberId} onClose={onClose} onChanged={onChanged} />);
  await screen.findByRole("heading", { name: view.name });
  return { onClose, onChanged };
}

const button = (name: string) => screen.getByRole("button", { name });
const challenges = [
  { key: "two-sum", title: "Two Sum" },
  { key: "lru-cache", title: "LRU Cache" },
];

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
    render(<PlayerCard memberId="m-9" onClose={() => {}} onChanged={() => {}} />);

    expect((await screen.findByRole("alert")).textContent).toBe(
      "This member is not on the leaderboard. Reload the page.",
    );
  });

  it("calls onClose when it is closed", async () => {
    const onClose = vi.fn();
    vi.mocked(getMemberCard).mockResolvedValue(card());
    render(<PlayerCard memberId="m-1" onClose={onClose} onChanged={() => {}} />);

    fireEvent.click(await screen.findByRole("button", { name: "Close" }));

    expect(onClose).toHaveBeenCalled();
  });

  it("offers no actions on your own card", async () => {
    await open(card({ isViewer: true }, { kudos: 3, challenges }));

    expect(screen.getByRole("dialog").textContent).toContain("Kudos this week3");
    expect(screen.getAllByRole("button").map((b) => b.textContent?.trim())).toEqual(["Close"]);
    expect(screen.queryByRole("combobox")).toBeNull();
  });

  it("sends kudos and shows Take back kudos", async () => {
    vi.mocked(sendKudos).mockResolvedValue(undefined);
    const { onChanged } = await open(card({}, { kudos: 0, kudosSent: false }));
    vi.mocked(getMemberCard).mockResolvedValue(card({}, { kudos: 1, kudosSent: true }));

    fireEvent.click(button("Send kudos"));

    expect(await screen.findByRole("button", { name: "Take back kudos" })).toBeTruthy();
    expect(sendKudos).toHaveBeenCalledWith("m-1", "dotnet-backend-engineer");
    expect(takeBackKudos).not.toHaveBeenCalled();
    expect(screen.getByRole("dialog").textContent).toContain("Kudos this week1");
    expect(onChanged).toHaveBeenCalled();
  });

  it("shows the SENDER_NOT_VISIBLE message", async () => {
    const message = "Show yourself on this leaderboard to send kudos and challenges.";
    vi.mocked(sendKudos).mockRejectedValue(new ApiError(409, message, "SENDER_NOT_VISIBLE"));
    const { onChanged } = await open(card());

    fireEvent.click(button("Send kudos"));

    expect((await screen.findByRole("alert")).textContent).toBe(message);
    expect(onChanged).not.toHaveBeenCalled();
    expect((button("Send kudos") as HTMLButtonElement).disabled).toBe(false);
  });

  it("sends the chosen challenge and shows Challenge sent.", async () => {
    vi.mocked(sendChallenge).mockResolvedValue(undefined);
    await open(card({}, { challenges }));

    fireEvent.change(screen.getByRole("combobox", { name: "Challenge to send" }), {
      target: { value: "lru-cache" },
    });
    fireEvent.click(button("Challenge"));

    expect((await screen.findByRole("status")).textContent).toBe("Challenge sent.");
    expect(sendChallenge).toHaveBeenCalledWith("m-1", "dotnet-backend-engineer", "lru-cache");
  });

  it("asks before it blocks, then closes the card", async () => {
    vi.mocked(block).mockResolvedValue(undefined);
    const { onClose, onChanged } = await open(card());

    fireEvent.click(button("Block"));
    expect(
      screen.getByText(
        "You will not see each other on leaderboards. You can unblock this member in Settings.",
      ),
    ).toBeTruthy();
    expect(block).not.toHaveBeenCalled();
    // The button stays, so keyboard focus is not lost.
    expect(button("Block").getAttribute("aria-expanded")).toBe("true");
    fireEvent.click(button("Block member"));

    await vi.waitFor(() => expect(onClose).toHaveBeenCalled());
    expect(block).toHaveBeenCalledWith("m-1");
    expect(onChanged).toHaveBeenCalled();
  });

  it("toggles Follow and Unfollow", async () => {
    vi.mocked(follow).mockResolvedValue(undefined);
    vi.mocked(unfollow).mockResolvedValue(undefined);
    await open(card({ following: false }));
    vi.mocked(getMemberCard).mockResolvedValue(card({ following: true }));

    fireEvent.click(button("Follow"));
    const stop = await screen.findByRole("button", { name: "Unfollow" });
    expect(follow).toHaveBeenCalledWith("m-1");

    vi.mocked(getMemberCard).mockResolvedValue(card({ following: false }));
    fireEvent.click(stop);
    expect(await screen.findByRole("button", { name: "Follow" })).toBeTruthy();
    expect(unfollow).toHaveBeenCalledWith("m-1");
  });
});
