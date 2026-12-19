// @vitest-environment jsdom
import { render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";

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

const serverApiJsonMock = vi.mocked(serverApiJson);

beforeEach(() => {
  serverApiJsonMock.mockReset();
  vi.stubGlobal(
    "fetch",
    vi.fn(async () => ({ ok: false, status: 503 }) as Response),
  );
});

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
});
