// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { ApiError } from "@/lib/api/errors";
import { codingChallengeHref } from "@/lib/career-profiles/links";
import { declineChallenge } from "@/lib/leaderboards/api";
import type { ReceivedChallenge } from "@/lib/leaderboards/types";

import { ChallengeList } from "./challenge-list";

const refresh = vi.fn();
vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh }) }));
vi.mock("@/lib/leaderboards/api", () => ({ declineChallenge: vi.fn() }));

afterEach(() => {
  cleanup();
  vi.clearAllMocks();
});

const challenge = (overrides: Partial<ReceivedChallenge> = {}): ReceivedChallenge => ({
  id: "c-1",
  from: "Grace",
  profileName: ".NET Backend Engineer",
  challengeKey: "two-sum",
  challengeTitle: "Two Sum",
  expiresAt: "2026-12-30T00:00:00Z",
  cannotCount: null,
  ...overrides,
});

describe("ChallengeList", () => {
  it("lists a challenge with its Coding Lab link and declines it", async () => {
    vi.mocked(declineChallenge).mockResolvedValue(undefined);
    render(<ChallengeList challenges={[challenge()]} />);

    expect(screen.getByRole("heading", { name: "Challenges" })).toBeTruthy();
    expect(screen.getByText("Grace challenged you to pass Two Sum.")).toBeTruthy();
    expect(screen.getByText(".NET Backend Engineer")).toBeTruthy();
    expect(screen.getByRole("link", { name: "Open in Coding Lab" }).getAttribute("href")).toBe(
      codingChallengeHref("two-sum"),
    );
    fireEvent.click(screen.getByRole("button", { name: "Decline" }));

    await vi.waitFor(() => expect(refresh).toHaveBeenCalled());
    expect(declineChallenge).toHaveBeenCalledWith("c-1");
  });

  it.each([
    ["solution_opened", "This challenge cannot count because you have already seen its reference solution."],
    ["already_passed", "This challenge cannot count because you already passed it."],
  ] as const)("shows the reason and no link when the challenge cannot count (%s)", (cannotCount, reason) => {
    render(<ChallengeList challenges={[challenge({ cannotCount })]} />);

    expect(screen.getByText(reason)).toBeTruthy();
    expect(screen.queryByRole("link")).toBeNull();
    expect(screen.getByRole("button", { name: "Decline" })).toBeTruthy();
  });

  it("says why a decline failed and keeps the challenge", async () => {
    const message = "This challenge is not open. Reload the page.";
    vi.mocked(declineChallenge).mockRejectedValue(new ApiError(404, message, "CHALLENGE_NOT_FOUND"));
    render(<ChallengeList challenges={[challenge()]} />);

    fireEvent.click(screen.getByRole("button", { name: "Decline" }));

    expect((await screen.findByRole("alert")).textContent).toBe(message);
    expect(refresh).not.toHaveBeenCalled();
  });

  it("shows nothing without a challenge", () => {
    const { container } = render(<ChallengeList challenges={[]} />);

    expect(container.innerHTML).toBe("");
  });
});
