// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";

import { ConsentModal } from "./consent-modal";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(cleanup);

describe("ConsentModal", () => {
  it("accept_posts_version_and_reports_accepted", async () => {
    const onResult = vi.fn();

    render(<ConsentModal version="2026-12-10" open onResult={onResult} />);
    fireEvent.click(screen.getByRole("button", { name: "Accept" }));

    await waitFor(() => expect(onResult).toHaveBeenCalledWith(true));
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/settings/consent",
      expect.objectContaining({ method: "POST", body: JSON.stringify({ version: "2026-12-10" }) }),
    );
  });

  it("cancel_reports_not_accepted", () => {
    const onResult = vi.fn();

    render(<ConsentModal version="2026-12-10" open onResult={onResult} />);
    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));

    expect(onResult).toHaveBeenCalledWith(false);
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("unknown_version_shows_updating_and_no_accept", () => {
    render(<ConsentModal version="2099-01-01" open onResult={vi.fn()} />);

    expect(
      screen.getByText("The privacy notice is being updated. AI features are unavailable until then."),
    ).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Accept" })).toBeNull();
  });

  it("focus_moves_into_dialog_on_open", async () => {
    render(<ConsentModal version="2026-12-10" open onResult={vi.fn()} />);

    const dialog = screen.getByRole("dialog");

    await waitFor(() => expect(dialog.contains(document.activeElement)).toBe(true));
  });

  it("escape_closes_without_accepting", async () => {
    const onResult = vi.fn();

    render(<ConsentModal version="2026-12-10" open onResult={onResult} />);

    await waitFor(() => expect(screen.getByRole("dialog").contains(document.activeElement)).toBe(true));
    fireEvent.keyDown(document.activeElement as HTMLElement, { key: "Escape" });

    await waitFor(() => expect(onResult).toHaveBeenCalledWith(false));
    expect(apiFetchMock).not.toHaveBeenCalled();
  });
});
