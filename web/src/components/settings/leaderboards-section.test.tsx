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
  it("asks an unconfirmed user to confirm the notice first", async () => {
    apiFetchMock.mockResolvedValue(confirmed() as never);
    render(<LeaderboardsSection initial={leaderboardMe({ profiles: confirmed().profiles })} />);

    expect(screen.getByText(/Your Leaderboard Name and Signal Points appear on the leaderboards/)).toBeTruthy();
    expect(screen.queryByRole("switch", { name: ".NET Backend Engineer" })).toBeNull();
    fireEvent.click(button("Continue"));

    await waitFor(() => expect(screen.getByRole("switch", { name: ".NET Backend Engineer" })).toBeTruthy());
    expect(sent()).toEqual([{ visible: true, nameOption: "generated", confirmNotice: true }]);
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
