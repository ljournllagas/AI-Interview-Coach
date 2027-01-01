// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import LeaderboardPage from "@/app/(app)/career-profiles/[profileKey]/leaderboard/page";
import { ApiError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { saveLeaderboardMe } from "@/lib/leaderboards/api";
import { leaderboardBoard, leaderboardMe, leaderboardRow } from "@/lib/leaderboards/test-data";
import type { LeaderboardMe } from "@/lib/leaderboards/types";

vi.mock("next/headers", () => ({ headers: async () => new Headers() }));
vi.mock("next/navigation", () => ({
  useRouter: () => ({ refresh: vi.fn() }),
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  notFound: () => {
    throw new Error("notFound");
  },
}));
vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));
vi.mock("@/lib/leaderboards/api", () => ({
  getMemberCard: vi.fn(),
  reportMemberName: vi.fn(),
  saveLeaderboardMe: vi.fn(),
  declineChallenge: vi.fn(),
}));

afterEach(() => {
  cleanup();
  vi.clearAllMocks();
});

function mockApi(
  board: () => unknown,
  me: LeaderboardMe = leaderboardMe({ noticeSeen: true }),
  challenges: () => unknown = () => ({ received: [], sent: [] }),
) {
  vi.mocked(serverApiJson).mockImplementation(async (path: string) => {
    if (path === "/api/v1/leaderboard/me") return me as never;
    return (path === "/api/v1/rival-challenges" ? challenges() : board()) as never;
  });
}

async function open(search: Record<string, string> = {}, profileKey = "dotnet-backend-engineer") {
  render(
    await LeaderboardPage({
      params: Promise.resolve({ profileKey }),
      searchParams: Promise.resolve(search),
    }),
  );
}

const link = (name: string) => screen.getByRole("link", { name });
const base = "/career-profiles/dotnet-backend-engineer/leaderboard";

describe("leaderboard page", () => {
  it("opens on this week and all levels, with the help text", async () => {
    mockApi(() => leaderboardBoard());

    await open();

    expect(serverApiJson).toHaveBeenCalledWith(
      "/api/v1/leaderboards/dotnet-backend-engineer?window=week&level=all",
    );
    expect(screen.getByRole("heading", { name: ".NET Backend Engineer leaderboard" })).toBeTruthy();
    expect(
      screen.getByText(
        "Coding Lab passes and Interview Mode reports earn Signal Points, a practice score. Your 3 highest Interviews each week count. A completed Rival Challenge gives both members 5 points. Your first 3 of these bonuses each week count. Limited Mode accounts earn coding points only, because an Interview needs a Gemini API Key.",
      ),
    ).toBeTruthy();
    expect(link("This week").getAttribute("aria-current")).toBe("page");
    expect(link("All levels").getAttribute("aria-current")).toBe("page");
    expect(link("All time").getAttribute("href")).toBe(`${base}?window=all&level=all`);
    expect(link("All time").getAttribute("aria-current")).toBeNull();
    expect(link("Senior").getAttribute("href")).toBe(`${base}?window=week&level=senior`);
  });

  it("asks for the window and tab of the link", async () => {
    mockApi(() => leaderboardBoard({ window: "all", level: "mid" }));

    await open({ window: "all", level: "mid" });

    expect(serverApiJson).toHaveBeenCalledWith(
      "/api/v1/leaderboards/dotnet-backend-engineer?window=all&level=mid",
    );
    expect(link("Mid-level").getAttribute("aria-current")).toBe("page");
    expect(link("Junior").getAttribute("href")).toBe(`${base}?window=all&level=junior`);
  });

  it("ignores a window or tab that does not exist", async () => {
    mockApi(() => leaderboardBoard());

    await open({ window: "month", level: "staff" });

    expect(serverApiJson).toHaveBeenCalledWith(
      "/api/v1/leaderboards/dotnet-backend-engineer?window=week&level=all",
    );
  });

  it("asks the API for filter=following and marks the tab", async () => {
    mockApi(() => leaderboardBoard());

    await open({ filter: "following", level: "mid" });

    expect(serverApiJson).toHaveBeenCalledWith(
      "/api/v1/leaderboards/dotnet-backend-engineer?window=week&level=mid&filter=following",
    );
    expect(screen.getByRole("navigation", { name: "Members" })).toBeTruthy();
    expect(link("Following").getAttribute("aria-current")).toBe("page");
    expect(link("All members").getAttribute("href")).toBe(`${base}?window=week&level=mid`);
    expect(link("All time").getAttribute("href")).toBe(`${base}?window=all&level=mid&filter=following`);
    expect(link("Senior").getAttribute("href")).toBe(`${base}?window=week&level=senior&filter=following`);
  });

  it("keeps the Following filter on Retry", async () => {
    mockApi(() => {
      throw new ApiError(500, "Request failed with status 500");
    });

    await open({ filter: "following" });

    expect(link("Retry").getAttribute("href")).toBe(`${base}?window=week&level=all&filter=following`);
  });

  it("shows the Following empty text", async () => {
    const viewer = { row: leaderboardRow({ memberId: "me", isViewer: true }), hidden: false, nextAbove: null };
    mockApi(() => leaderboardBoard({ rows: [viewer.row], viewer }));

    await open({ filter: "following" });

    expect(screen.getByText("No one you follow has points in this view.")).toBeTruthy();
    expect(screen.queryByText(/No one has earned/)).toBeNull();
  });

  it("lists the received challenges", async () => {
    mockApi(() => leaderboardBoard(), undefined, () => ({
      received: [
        { id: "c-1", from: "Grace", profileName: ".NET Backend Engineer", challengeKey: "two-sum",
          challengeTitle: "Two Sum", expiresAt: "2026-12-30T00:00:00Z", cannotCount: null },
      ],
      sent: [],
    }));

    await open();

    expect(screen.getByText("Grace challenged you to pass Two Sum.")).toBeTruthy();
  });

  it("shows the board and no challenge list when the challenges cannot load", async () => {
    mockApi(() => leaderboardBoard(), undefined, () => {
      throw new ApiError(404, "Request failed with status 404");
    });

    await open();

    expect(screen.queryByRole("heading", { name: "Challenges" })).toBeNull();
    expect(screen.getByRole("table")).toBeTruthy();
  });

  it("uses the not-found page for an unknown profile", async () => {
    mockApi(() => {
      throw new ApiError(404, "gone", "CAREER_PROFILE_NOT_FOUND");
    });

    await expect(open()).rejects.toThrow("notFound");
  });

  it("offers a retry when the board could not load, as with an older API", async () => {
    mockApi(() => {
      throw new ApiError(404, "Request failed with status 404");
    });

    await open({ window: "all" });

    expect(screen.getByText("The leaderboard could not load.")).toBeTruthy();
    expect(link("Retry").getAttribute("href")).toBe(`${base}?window=all&level=all`);
  });

  it("sends a dead session to sign in", async () => {
    mockApi(() => {
      throw new UnauthorizedError();
    });

    await expect(open()).rejects.toThrow(`redirect:/signin?returnUrl=${encodeURIComponent(base)}`);
  });

  it("shows the name reset message until it is dismissed", async () => {
    mockApi(() => leaderboardBoard(), leaderboardMe({ noticeSeen: true, nameResetPending: true }));
    vi.mocked(saveLeaderboardMe).mockResolvedValue(leaderboardMe({ noticeSeen: true }));
    const message = "Your Leaderboard Name was reset because other users reported it.";

    await open();
    expect(screen.getByText(message)).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Dismiss" }));

    expect(saveLeaderboardMe).toHaveBeenCalledWith({ dismissNameReset: true });
    await waitFor(() => expect(screen.queryByText(message)).toBeNull());
  });
});

describe("leaderboard texts and chips", () => {
  it("tells only Engineering Manager that it earns nothing in Limited Mode (R40)", async () => {
    mockApi(() => leaderboardBoard({ profileName: "Engineering Manager" }));

    await open({}, "engineering-manager");

    expect(
      screen.getByText(
        "Interview Mode reports earn Signal Points, a practice score. Your 3 highest Interviews each week count. A completed Rival Challenge gives both members 5 points. Your first 3 of these bonuses each week count. An Interview needs a Gemini API Key. In Limited Mode, this profile earns nothing.",
      ),
    ).toBeTruthy();
  });

  it("marks the selected chip with the tinted style (R38)", async () => {
    mockApi(() => leaderboardBoard());

    await open();

    for (const name of ["This week", "All levels", "All members"]) {
      expect([...link(name).classList]).toEqual(
        expect.arrayContaining(["border-primary", "bg-primary-subtle", "text-primary"]),
      );
    }
    expect(link("All time").classList.contains("bg-primary-subtle")).toBe(false);
  });
});
