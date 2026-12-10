// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";

import { AppearanceForm } from "./appearance-form";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const settings = {
  theme: "dark" as const,
  aiConsent: {
    state: "never" as const,
    acceptedVersion: null,
    acceptedAt: null,
    withdrawnAt: null,
    currentVersion: "2026-12-10",
  },
};

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(cleanup);

describe("AppearanceForm", () => {
  it("saves_theme_and_shows_saved", async () => {
    apiFetchMock.mockResolvedValue(settings);

    render(<AppearanceForm initialTheme="light" />);

    fireEvent.change(screen.getByLabelText("Theme"), { target: { value: "dark" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(screen.getByText("Saved")).toBeTruthy());

    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/settings",
      expect.objectContaining({ method: "PUT", body: JSON.stringify({ theme: "dark" }) }),
    );
    expect(document.documentElement.dataset.theme).toBe("dark");
  });
});
