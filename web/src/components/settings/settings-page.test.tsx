// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { ApiError, NotReadyError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";

import SettingsPage from "@/app/(app)/settings/page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/settings" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  useRouter: () => ({ push: vi.fn(), refresh: vi.fn() }),
}));

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);

beforeEach(() => {
  serverApiJsonMock.mockReset();
});

afterEach(cleanup);

describe("SettingsPage", () => {
  it("renders_connecting_shell_when_not_ready", async () => {
    serverApiJsonMock.mockRejectedValue(new NotReadyError());

    render(await SettingsPage());

    expect(screen.getByText("Connecting")).toBeTruthy();
  });

  it("settings_page_renders_form_when_career_profiles_fail", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      switch (path) {
        case "/api/v1/settings":
          return {
            theme: "system",
            aiConsent: {
              state: "never",
              acceptedVersion: null,
              acceptedAt: null,
              withdrawnAt: null,
              currentVersion: "1",
            },
          } as never;
        case "/api/v1/developer-profile":
          return {
            displayName: "Ada",
            currentRole: "Engineer",
            yearsExperience: 4.5,
            defaultCareerProfileKey: "ai-engineer",
            defaultTargetLevel: "senior",
          } as never;
        case "/auth/me":
          return { email: "ada@example.com" } as never;
        case "/api/v1/career-profiles":
          throw new ApiError(500, "x");
        default:
          throw new Error(`unexpected path: ${path}`);
      }
    });

    render(await SettingsPage());

    expect(screen.getByText("Career Profiles couldn't be loaded.")).toBeTruthy();
    expect(screen.getAllByRole("button", { name: "Save" }).length).toBeGreaterThan(0);
  });
});
