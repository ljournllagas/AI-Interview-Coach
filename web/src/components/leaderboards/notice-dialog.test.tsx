// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { leaderboardMe } from "@/lib/leaderboards/test-data";

import { LeaderboardNoticeDialog } from "./notice-dialog";

const refresh = vi.fn();
vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh }) }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

beforeEach(() => {
  apiFetchMock.mockReset();
  refresh.mockReset();
});

afterEach(cleanup);

describe("LeaderboardNoticeDialog", () => {
  it("shows the notice with the switch on", () => {
    render(<LeaderboardNoticeDialog me={leaderboardMe()} />);

    expect(
      screen.getByText(
        "Your Leaderboard Name and Signal Points appear on the leaderboards of your Career Profiles. Other signed-in users can see them. You can hide yourself at any time in Settings.",
      ),
    ).toBeTruthy();
    expect((screen.getByRole("switch", { name: "Show me on leaderboards" }) as HTMLInputElement).checked).toBe(true);
  });

  it("saves nothing when Escape closes it", async () => {
    render(<LeaderboardNoticeDialog me={leaderboardMe()} />);

    fireEvent.keyDown(screen.getByRole("dialog"), { key: "Escape" });

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("saves the choice on Continue and closes", async () => {
    apiFetchMock.mockResolvedValue(leaderboardMe({ noticeSeen: true }) as never);
    render(<LeaderboardNoticeDialog me={leaderboardMe()} />);

    fireEvent.click(screen.getByRole("switch", { name: "Show me on leaderboards" }));
    fireEvent.click(screen.getByRole("button", { name: "Continue" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/leaderboard/me",
      expect.objectContaining({
        method: "PUT",
        body: JSON.stringify({ visible: false, nameOption: "generated", confirmNotice: true }),
      }),
    );
    expect(refresh).toHaveBeenCalled();
  });

  it("stays open and shows the reason when the save fails", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(409, "Another member uses this nickname.", "NAME_TAKEN"));
    render(<LeaderboardNoticeDialog me={leaderboardMe()} />);

    fireEvent.click(screen.getByRole("button", { name: "Continue" }));

    expect(await screen.findByText("Another member uses this nickname.")).toBeTruthy();
    expect(screen.getByRole("dialog")).toBeTruthy();
  });

  it("cannot continue while a name warning is open", () => {
    render(<LeaderboardNoticeDialog me={leaderboardMe()} />);

    fireEvent.click(screen.getByRole("radio", { name: "Email address" }));

    expect((screen.getByRole("button", { name: "Continue" }) as HTMLButtonElement).disabled).toBe(true);
  });
});
