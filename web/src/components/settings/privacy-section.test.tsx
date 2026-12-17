// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";

import { PrivacySection } from "./privacy-section";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

function consent(overrides: Partial<Parameters<typeof PrivacySection>[0]["aiConsent"]> = {}) {
  return {
    state: "never" as const,
    acceptedVersion: null,
    acceptedAt: null,
    withdrawnAt: null,
    currentVersion: "2026-12-10",
    ...overrides,
  };
}

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(cleanup);

describe("PrivacySection", () => {
  it("accept_posts_current_version", async () => {
    apiFetchMock.mockResolvedValue(undefined);

    render(<PrivacySection aiConsent={consent()} />);
    fireEvent.click(screen.getByRole("button", { name: "Accept" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        "/api/v1/settings/consent",
        expect.objectContaining({
          method: "POST",
          body: JSON.stringify({ version: "2026-12-10" }),
        }),
      ),
    );
  });

  it("withdraw_calls_delete", async () => {
    apiFetchMock.mockResolvedValue(undefined);

    render(<PrivacySection aiConsent={consent({ state: "current", acceptedVersion: "2026-12-10" })} />);
    fireEvent.click(screen.getByRole("button", { name: "Withdraw" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        "/api/v1/settings/consent",
        expect.objectContaining({ method: "DELETE" }),
      ),
    );
  });

  it("409_shows_reload_message", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(409, "The privacy notice was updated.", "CONSENT_VERSION_MISMATCH"));

    render(<PrivacySection aiConsent={consent()} />);
    fireEvent.click(screen.getByRole("button", { name: "Accept" }));

    await waitFor(() =>
      expect(
        screen.getByText("The privacy notice was updated. Reload to see the new version."),
      ).toBeTruthy(),
    );
  });

  it("reaccepts_voice_consent_through_the_voice_notice_modal", async () => {
    apiFetchMock.mockResolvedValue(undefined);
    const voiceConsent = consent({
      state: "withdrawn",
      acceptedVersion: "2026-12-13",
      currentVersion: "2026-12-13",
    });

    render(
      <PrivacySection
        aiConsent={consent({ state: "current", acceptedVersion: "2026-12-10" })}
        voiceConsent={voiceConsent}
      />,
    );
    expect(screen.getByText("Withdrawn")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Accept voice consent" }));
    const dialog = screen.getByRole("dialog");
    expect(within(dialog).getByText("Voice sessions")).toBeTruthy();
    fireEvent.click(within(dialog).getByRole("button", { name: "Accept" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        "/api/v1/settings/voice-consent",
        expect.objectContaining({
          method: "POST",
          body: JSON.stringify({ version: "2026-12-13" }),
        }),
      ),
    );
    expect(await screen.findByText("Saved")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Accept voice consent" })).toBeNull();
    expect(screen.getByRole("button", { name: "Withdraw voice consent" })).toBeTruthy();
  });

  it("links_to_the_persistent_voice_notice_for_every_consent_state", () => {
    for (const state of ["never", "current", "outdated", "withdrawn"] as const) {
      render(
        <PrivacySection
          aiConsent={consent()}
          voiceConsent={consent({ state, acceptedVersion: "2026-12-13" })}
        />,
      );

      const link = screen.getAllByRole("link", { name: "Read voice notice" }).at(-1);
      expect(link?.getAttribute("href")).toBe("/privacy#voice");
      cleanup();
    }
  });

  it("explains_what_withdrawn_means_without_repeating_the_notice", () => {
    render(<PrivacySection aiConsent={consent({ state: "withdrawn" })} />);

    expect(screen.getByText("AI features are off until you accept the notice again.")).toBeTruthy();
  });

  it("unknown_version_shows_updating_and_no_accept", () => {
    render(<PrivacySection aiConsent={consent({ currentVersion: "2099-01-01" })} />);

    expect(
      screen.getByText(
      "The privacy notice for this version isn't available yet. AI features stay off until it is.",
    ),
    ).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Accept" })).toBeNull();
  });
});
