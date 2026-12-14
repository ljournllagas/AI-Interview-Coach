// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { themeChangeEvent } from "@/lib/theme-preference";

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
  document.documentElement.dataset.theme = "light";
});

afterEach(cleanup);

describe("AppearanceForm", () => {
  it("saves_theme_and_shows_saved", async () => {
    apiFetchMock.mockResolvedValue(settings);

    render(<AppearanceForm initialTheme="light" />);

    fireEvent.click(screen.getByRole("radio", { name: /^Dark/ }));

    await waitFor(() => expect(screen.getByText("Saved")).toBeTruthy());

    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/settings",
      expect.objectContaining({ method: "PUT", body: JSON.stringify({ theme: "dark" }) }),
    );
    expect(document.documentElement.dataset.theme).toBe("dark");
  });

  it("follows_an_external_theme_change_and_clears_the_saved_acknowledgement", async () => {
    apiFetchMock.mockResolvedValue(settings);

    render(<AppearanceForm initialTheme="light" />);
    fireEvent.click(screen.getByRole("radio", { name: /^Dark/ }));
    await waitFor(() => expect(screen.getByText("Saved")).toBeTruthy());

    act(() => {
      document.documentElement.dataset.theme = "light";
      window.dispatchEvent(new Event(themeChangeEvent));
    });

    expect((screen.getByRole("radio", { name: /^Light/ }) as HTMLInputElement).checked).toBe(true);
    expect((screen.getByRole("radio", { name: /^Dark/ }) as HTMLInputElement).checked).toBe(false);
    expect(screen.queryByText("Saved")).toBeNull();
  });

  it("restores_the_rendered_theme_when_saving_fails", async () => {
    apiFetchMock.mockRejectedValue(new Error("offline"));

    render(<AppearanceForm initialTheme="light" />);
    fireEvent.click(screen.getByRole("radio", { name: /^Dark/ }));

    expect(await screen.findByRole("alert")).toBeTruthy();
    expect((screen.getByRole("radio", { name: /^Light/ }) as HTMLInputElement).checked).toBe(true);
    expect(document.documentElement.dataset.theme).toBe("light");
  });
});
