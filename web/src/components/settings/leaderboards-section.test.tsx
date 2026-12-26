// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { leaderboardMe } from "@/lib/leaderboards/test-data";
import type { LeaderboardMe } from "@/lib/leaderboards/types";

import { LeaderboardsSection } from "./leaderboards-section";

const refresh = vi.fn();
vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh }) }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const confirmed = (overrides: Partial<LeaderboardMe> = {}) =>
  leaderboardMe({
    noticeSeen: true,
    visible: true,
    generatedName: "Learner 1234",
    displayName: "Learner 1234",
    profiles: [
      {
        profileKey: "dotnet-backend-engineer",
        displayName: ".NET Backend Engineer",
        visible: true,
        weekPoints: 10,
        allPoints: 10,
        tier: "bronze",
      },
    ],
    ...overrides,
  });

const button = (name: string) => screen.getByRole("button", { name }) as HTMLButtonElement;
const sent = () => apiFetchMock.mock.calls.map(([, init]) => JSON.parse(String(init?.body)));

beforeEach(() => {
  apiFetchMock.mockReset();
  refresh.mockReset();
});

afterEach(cleanup);

describe("LeaderboardsSection", () => {
  const lists = {
    blocked: [{ memberId: "m-2", name: "Grace" }],
    following: [{ memberId: "m-3", name: "Hidden member" }],
  };

  it("lists blocked and followed members and removes one on Unblock", async () => {
    apiFetchMock.mockResolvedValue(undefined as never);
    render(<LeaderboardsSection initial={confirmed(lists)} />);

    expect(screen.getByRole("heading", { name: "Blocked members" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Following" })).toBeTruthy();
    fireEvent.click(button("Unblock Grace"));

    expect(await screen.findByText("You have not blocked anyone.")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/leaderboard-members/m-2/block", { method: "DELETE" });
    expect(button("Unfollow Hidden member")).toBeTruthy();

    fireEvent.click(button("Unfollow Hidden member"));
    expect(await screen.findByText("You do not follow anyone.")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/leaderboard-members/m-3/follow", { method: "DELETE" });
  });

  it("keeps the row and says why when Unblock fails", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(500, "Request failed with status 500"));
    render(<LeaderboardsSection initial={confirmed(lists)} />);

    fireEvent.click(button("Unblock Grace"));

    expect((await screen.findByRole("alert")).textContent).toBe("That did not work. Try again.");
    expect(button("Unblock Grace").disabled).toBe(false);
  });

  it("shows the lists before the notice is confirmed", () => {
    render(<LeaderboardsSection initial={leaderboardMe(lists)} />);

    expect(button("Continue")).toBeTruthy();
    expect(button("Unblock Grace")).toBeTruthy();
  });

  it("shows no lists when the API sends none", () => {
    render(<LeaderboardsSection initial={confirmed()} />);

    expect(screen.queryByRole("heading", { name: "Blocked members" })).toBeNull();
  });

  it("asks an unconfirmed user to confirm the notice first", async () => {
    apiFetchMock.mockResolvedValue(confirmed() as never);
    render(<LeaderboardsSection initial={leaderboardMe({ profiles: confirmed().profiles })} />);

    expect(screen.getByText(/^Leaderboards are optional\. If you turn this on/)).toBeTruthy();
    expect(screen.queryByRole("switch", { name: ".NET Backend Engineer" })).toBeNull();
    fireEvent.click(button("Continue"));

    await waitFor(() => expect(screen.getByRole("switch", { name: ".NET Backend Engineer" })).toBeTruthy());
    expect(sent()).toEqual([{ visible: false, nameOption: "generated", confirmNotice: true }]);
    expect(refresh).toHaveBeenCalled();
  });

  it("sends only the changed fields", async () => {
    apiFetchMock.mockResolvedValue(confirmed() as never);
    render(<LeaderboardsSection initial={confirmed()} />);

    expect(button("Save").disabled).toBe(true);
    fireEvent.click(screen.getByRole("switch", { name: ".NET Backend Engineer" }));
    fireEvent.click(button("Save"));

    expect(await screen.findByText("Saved")).toBeTruthy();
    expect(sent()).toEqual([{ profileVisibility: { "dotnet-backend-engineer": false } }]);
  });

  it("sends a new nickname with its option", async () => {
    apiFetchMock.mockResolvedValue(confirmed({ nameOption: "nickname", nickname: "Ada L" }) as never);
    render(<LeaderboardsSection initial={confirmed()} />);

    fireEvent.click(screen.getByRole("radio", { name: "Nickname" }));
    fireEvent.change(screen.getByRole("textbox", { name: "Your nickname" }), { target: { value: "Ada L" } });
    fireEvent.click(screen.getByRole("switch", { name: "Show me on leaderboards" }));
    fireEvent.click(button("Save"));

    await screen.findByText("Saved");
    expect(sent()).toEqual([{ visible: false, nameOption: "nickname", nickname: "Ada L" }]);
  });

  it("shows the API reason for a refused name", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(409, "Another member uses this nickname.", "NAME_TAKEN"));
    render(<LeaderboardsSection initial={confirmed()} />);

    fireEvent.click(screen.getByRole("radio", { name: "Nickname" }));
    fireEvent.click(button("Save"));

    expect((await screen.findByRole("alert")).textContent).toBe("Another member uses this nickname.");
  });

  it("dismisses the name reset message and keeps unsaved edits", async () => {
    apiFetchMock.mockResolvedValue(confirmed() as never);
    render(<LeaderboardsSection initial={confirmed({ nameResetPending: true })} />);

    fireEvent.click(screen.getByRole("switch", { name: "Show me on leaderboards" }));
    fireEvent.click(button("Dismiss"));

    await waitFor(() => expect(screen.queryByText(/was reset because other users reported it/)).toBeNull());
    expect(sent()).toEqual([{ dismissNameReset: true }]);
    expect((screen.getByRole("switch", { name: "Show me on leaderboards" }) as HTMLInputElement).checked).toBe(false);
  });

  it("says when the settings could not load", () => {
    render(<LeaderboardsSection initial={null} />);

    expect(screen.getByText("Leaderboard settings could not load.")).toBeTruthy();
  });
});
