// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";

import { VoiceConsentModal } from "./voice-consent-modal";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(cleanup);

describe("VoiceConsentModal", () => {
  it("accept_posts_current_version_and_reports_accepted", async () => {
    const onResult = vi.fn();
    apiFetchMock.mockResolvedValue(undefined as never);

    render(<VoiceConsentModal version="2026-12-13" open onResult={onResult} />);
    fireEvent.click(screen.getByRole("button", { name: "Accept" }));

    await waitFor(() => expect(onResult).toHaveBeenCalledWith(true));
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/settings/voice-consent",
      expect.objectContaining({ method: "POST", body: JSON.stringify({ version: "2026-12-13" }) }),
    );
  });

  it("conflict_shows_reload_message", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(409, "The privacy notice was updated."));

    render(<VoiceConsentModal version="2026-12-13" open onResult={vi.fn()} />);
    fireEvent.click(screen.getByRole("button", { name: "Accept" }));

    expect(await screen.findByText("The privacy notice was updated. Reload to see the new version.")).toBeTruthy();
  });

  it("cancel_reports_not_accepted", () => {
    const onResult = vi.fn();

    render(<VoiceConsentModal version="2026-12-13" open onResult={onResult} />);
    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));

    expect(onResult).toHaveBeenCalledWith(false);
    expect(apiFetchMock).not.toHaveBeenCalled();
  });
});
