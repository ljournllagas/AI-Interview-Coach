// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { GeminiKeyMetadata } from "@/lib/onboarding/types";

import { GeminiKeySection } from "./gemini-key-section";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);
const invalidateBootstrapMock = vi.mocked(invalidateBootstrap);

const missing: GeminiKeyMetadata = {
  state: "missing",
  source: "none",
  maskedKey: null,
  tier: null,
  verifiedAt: null,
  tierObservedAt: null,
  invalidatedAt: null,
  revokedAt: null,
  appManagedKeyEnabled: null,
};

beforeEach(() => {
  apiFetchMock.mockReset();
  invalidateBootstrapMock.mockReset();
});
afterEach(cleanup);

describe("GeminiKeySection", () => {
  it("adds a key, shows masked state and tier disclosure, and revokes on confirm", async () => {
    const active: GeminiKeyMetadata = {
      ...missing,
      state: "active",
      source: "personal",
      maskedKey: "••••••••1234",
      tier: "unknown",
      verifiedAt: "2026-12-19T00:00:00Z",
    };
    const revoked: GeminiKeyMetadata = {
      ...missing,
      state: "revoked",
      maskedKey: "••••••••1234",
      revokedAt: "2026-12-19T00:01:00Z",
    };
    apiFetchMock.mockResolvedValueOnce(active as never);
    apiFetchMock.mockResolvedValueOnce(undefined as never);
    apiFetchMock.mockResolvedValueOnce(revoked as never);

    render(
      <GeminiKeySection initialMetadata={missing} isOwner={false} limitedModeAcknowledged={false} />,
    );

    const button = screen.getByRole("button", { name: "Add API key" }) as HTMLButtonElement;
    expect(button.disabled).toBe(true);
    fireEvent.change(screen.getByLabelText("Gemini API key"), { target: { value: "AIza-test" } });
    fireEvent.click(screen.getByRole("button", { name: "Add API key" }));

    expect(await screen.findByText(/Saved key:/)).toBeTruthy();
    expect(screen.getByText(/••••••••1234/)).toBeTruthy();
    expect(screen.getByText(/couldn't confirm this key's Gemini billing tier/)).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/settings/gemini-key", {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ apiKey: "AIza-test" }),
    });
    expect(invalidateBootstrapMock).toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Revoke key" }));
    expect(await screen.findByText("Your Gemini API key was revoked.")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/settings/gemini-key", { method: "DELETE" });
    expect(screen.getByText(/AI features require your own Gemini API key/)).toBeTruthy();
  });

  it("toggles the owner app-managed key and surfaces actionable verification errors", async () => {
    const owner: GeminiKeyMetadata = {
      ...missing,
      state: "active",
      source: "app_managed",
      tier: "unknown",
      appManagedKeyEnabled: true,
    };
    apiFetchMock.mockResolvedValueOnce({ ...owner, appManagedKeyEnabled: false } as never);
    render(<GeminiKeySection initialMetadata={owner} isOwner limitedModeAcknowledged={false} />);

    fireEvent.click(screen.getByRole("checkbox"));
    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/settings/gemini-key/app-managed", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ enabled: false }),
      }),
    );

    cleanup();
    apiFetchMock.mockReset();
    apiFetchMock.mockRejectedValueOnce(
      new ApiError(429, "Rate limit reached. Wait 30s and try again.", "GEMINI_RATE_LIMITED"),
    );
    render(
      <GeminiKeySection initialMetadata={missing} isOwner={false} limitedModeAcknowledged />,
    );
    expect(screen.getByText("Limited mode")).toBeTruthy();
    fireEvent.change(screen.getByLabelText("Gemini API key"), { target: { value: "AIza-test" } });
    fireEvent.click(screen.getByRole("button", { name: "Add API key" }));
    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toContain("Rate limit reached. Wait 30s and try again.");
  });
});
