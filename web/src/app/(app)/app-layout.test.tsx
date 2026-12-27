// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { useGlossaryEntries } from "@/components/glossary/glossary-provider";
import { leaderboardMe } from "@/lib/leaderboards/test-data";

import AppLayout from "./layout";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/settings?x=1" }),
  cookies: async () => ({ get: () => undefined }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  usePathname: () => "/",
  useRouter: () => ({ push: vi.fn(), refresh: vi.fn(), replace: vi.fn() }),
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const tourAutoStart = vi.hoisted(() => vi.fn());

vi.mock("@/components/tour/tour-provider", async (original) => ({
  ...(await original<typeof import("@/components/tour/tour-provider")>()),
  TourProvider: ({ autoStart, children }: { autoStart: boolean; children: React.ReactNode }) => {
    tourAutoStart(autoStart);
    return children;
  },
}));

const serverApiJsonMock = vi.mocked(serverApiJson);

beforeEach(() => {
  serverApiJsonMock.mockReset();
  vi.stubGlobal(
    "fetch",
    vi.fn(async () => ({ ok: false, status: 503 }) as Response),
  );
});

afterEach(cleanup);

describe("AppLayout", () => {
  it("unauthorized_redirects_to_signin_with_return_url", async () => {
    serverApiJsonMock.mockRejectedValue(new UnauthorizedError());

    await expect(AppLayout({ children: null })).rejects.toThrow(
      "redirect:/signin?returnUrl=%2Fsettings%3Fx%3D1",
    );
  });

  it("not_ready_renders_connecting_shell", async () => {
    serverApiJsonMock.mockRejectedValue(new NotReadyError());

    render(await AppLayout({ children: null }));

    expect(screen.getByText("Connecting")).toBeTruthy();
  });

  it("incomplete_onboarding_redirects_to_the_current_step_with_return_url", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/auth/me") return { email: "ada@example.com" };
      if (path === "/api/v1/bootstrap") {
        return {
          appVersion: "dev",
          onboarding: { complete: false, currentStep: "gemini-key" },
          aiAccess: {
            keyState: "missing",
            keySource: "none",
            maskedKey: null,
            tier: null,
            limitedMode: false,
            aiAvailable: false,
          },
        };
      }
      return [];
    });

    await expect(AppLayout({ children: null })).rejects.toThrow(
      "redirect:/onboarding?step=gemini-key&returnUrl=%2Fsettings%3Fx%3D1",
    );
  });

  it("skip_link_target_is_programmatically_focusable", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/auth/me") return { email: "ada@example.com" };
      if (path === "/api/v1/bootstrap") return { appVersion: "dev" };
      return [];
    });

    render(await AppLayout({ children: null }));

    expect(screen.getByRole("main").getAttribute("tabindex")).toBe("-1");
  });

  it("avatar_initials_come_from_the_developer_profile_display_name", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/auth/me") return { email: "dev@example.com" };
      if (path === "/api/v1/bootstrap") return { appVersion: "dev" };
      if (path === "/api/v1/developer-profile") return { displayName: "Ada Lovelace" };
      return [];
    });

    render(await AppLayout({ children: null }));

    expect(screen.getByRole("button", { name: "AL, Account menu" })).toBeTruthy();
  });

  it("avatar_initials_fall_back_to_the_email_when_the_profile_fails", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/auth/me") return { email: "ada.lovelace@example.com" };
      if (path === "/api/v1/bootstrap") return { appVersion: "dev" };
      if (path === "/api/v1/developer-profile") throw new Error("down");
      return [];
    });

    render(await AppLayout({ children: null }));

    expect(screen.getByRole("button", { name: "AL, Account menu" })).toBeTruthy();
  });

  it("passes_mapped_career_profiles_to_the_header_search_palette", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/auth/me") return { email: "ada@example.com" };
      if (path === "/api/v1/bootstrap") return { appVersion: "dev" };
      if (path === "/api/v1/career-profiles") {
        return [
          { key: "ai-engineer", displayName: "AI Engineer", description: "", currentVersion: 2 },
          {
            key: "dotnet-backend-engineer",
            displayName: ".NET Backend Engineer",
            description: "",
            currentVersion: 3,
          },
        ];
      }
      return [];
    });

    render(await AppLayout({ children: null }));
    fireEvent.click(screen.getByRole("button", { name: "Search" }));

    const select = screen.getByLabelText("Career Profile") as HTMLSelectElement;
    expect([...select.options].map((option) => option.textContent)).toEqual([
      "All profiles",
      "AI Engineer",
      ".NET Backend Engineer",
    ]);
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/career-profiles");
  });

  it("falls_back_to_empty_profile_options_when_the_profile_fetch_fails_or_is_not_an_array", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/auth/me") return { email: "ada@example.com" };
      if (path === "/api/v1/bootstrap") return { appVersion: "dev" };
      if (path === "/api/v1/career-profiles") throw new Error("unavailable");
      return [];
    });

    render(await AppLayout({ children: null }));
    fireEvent.click(screen.getByRole("button", { name: "Search" }));
    expect([...((screen.getByLabelText("Career Profile") as HTMLSelectElement).options)].map(
      (option) => option.textContent,
    )).toEqual(["All profiles"]);
    cleanup();

    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/auth/me") return { email: "ada@example.com" };
      if (path === "/api/v1/bootstrap") return { appVersion: "dev" };
      if (path === "/api/v1/career-profiles") return { not: "an array" };
      return [];
    });

    render(await AppLayout({ children: null }));
    fireEvent.click(screen.getByRole("button", { name: "Search" }));
    expect([...((screen.getByLabelText("Career Profile") as HTMLSelectElement).options)].map(
      (option) => option.textContent,
    )).toEqual(["All profiles"]);
  });

  it.each([
    ["shows the leaderboard notice to a user who did not confirm it", false, true, true],
    ["hides the leaderboard notice after it is confirmed", true, true, false],
    ["hides the leaderboard notice when onboarding is unknown", false, false, false],
  ])("%s, and holds the tour while it is due", async (_, noticeSeen, complete, shown) => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/auth/me") return { email: "ada@example.com" };
      if (path === "/api/v1/bootstrap") {
        const onboarding = complete ? { onboarding: { complete: true, currentStep: null } } : {};
        return { appVersion: "dev", tourSeen: false, ...onboarding };
      }
      if (path === "/api/v1/leaderboard/me") return leaderboardMe({ noticeSeen });
      return [];
    });

    render(await AppLayout({ children: null }));

    expect(screen.queryByRole("dialog", { name: "Choose if you want to be on leaderboards" }) !== null).toBe(shown);
    expect(tourAutoStart).toHaveBeenLastCalledWith(complete && !shown);
  });

  function GlossaryProbe() {
    const entries = useGlossaryEntries();
    return <div data-testid="glossary-probe">{entries.map((entry) => entry.id).join(",")}</div>;
  }

  it("fetches glossary entries in parallel and provides normalized entries to children", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/auth/me") return { email: "ada@example.com" };
      if (path === "/api/v1/bootstrap") return { appVersion: "dev" };
      if (path === "/api/v1/glossary") {
        return [{ id: "idempotency", term: "Idempotency", definition: "Repeats safely.", extra: 1 }];
      }
      return [];
    });

    render(await AppLayout({ children: <GlossaryProbe /> }));

    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/glossary");
    expect(screen.getByTestId("glossary-probe").textContent).toBe("idempotency");
  });

  it("falls back to empty glossary entries when the glossary request fails or is malformed", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/auth/me") return { email: "ada@example.com" };
      if (path === "/api/v1/bootstrap") return { appVersion: "dev" };
      if (path === "/api/v1/glossary") throw new Error("unavailable");
      return [];
    });

    render(await AppLayout({ children: <GlossaryProbe /> }));
    expect(screen.getByRole("main")).toBeTruthy();
    expect(screen.getByTestId("glossary-probe").textContent).toBe("");
    cleanup();

    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/auth/me") return { email: "ada@example.com" };
      if (path === "/api/v1/bootstrap") return { appVersion: "dev" };
      if (path === "/api/v1/glossary") return { not: "an array" };
      return [];
    });

    render(await AppLayout({ children: <GlossaryProbe /> }));
    expect(screen.getByRole("main")).toBeTruthy();
    expect(screen.getByTestId("glossary-probe").textContent).toBe("");
  });
});
