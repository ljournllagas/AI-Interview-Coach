// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { Bootstrap } from "@/lib/api/client";
import { serverApiJson } from "@/lib/api/server-fetch";

import DashboardPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);

const bootstrap: Bootstrap = {
  appVersion: "dev",
  profileComplete: false,
  aiConsentState: "never",
  consentVersion: "2026-12-10",
  csrfToken: "token",
};

function apiReturns(displayName: string | null, overrides: Partial<Bootstrap> = {}) {
  serverApiJsonMock.mockImplementation(async (path: string) => {
    if (path === "/api/v1/developer-profile") return { displayName };
    return { ...bootstrap, ...overrides };
  });
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
});

afterEach(cleanup);

describe("DashboardPage", () => {
  it("greets_by_display_name", async () => {
    apiReturns("Ada");

    render(await DashboardPage());

    expect(screen.getByRole("heading", { name: "Welcome back, Ada" })).toBeTruthy();
  });

  it("neutral_greeting_without_name", async () => {
    apiReturns(null);

    render(await DashboardPage());

    expect(screen.getByRole("heading", { name: "Welcome back" })).toBeTruthy();
  });

  it("shows_profile_prompt_when_incomplete", async () => {
    apiReturns("Ada", { profileComplete: false });

    render(await DashboardPage());

    expect(screen.getByRole("link", { name: "Complete your Developer Profile" }).getAttribute("href")).toBe(
      "/settings#developer-profile",
    );
  });

  it("hides_profile_prompt_when_complete", async () => {
    apiReturns("Ada", { profileComplete: true });

    render(await DashboardPage());

    expect(screen.queryByRole("link", { name: "Complete your Developer Profile" })).toBeNull();
  });

  it("shows_consent_link_unless_current", async () => {
    apiReturns("Ada", { aiConsentState: "current" });

    const { unmount } = render(await DashboardPage());
    expect(screen.queryByRole("link", { name: /^AI Consent:/ })).toBeNull();
    unmount();

    apiReturns("Ada", { aiConsentState: "withdrawn" });
    render(await DashboardPage());

    expect(screen.getByRole("link", { name: "AI Consent: Withdrawn" }).getAttribute("href")).toBe(
      "/settings#privacy",
    );
  });
});
