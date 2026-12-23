// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";

import { getCachedBootstrap } from "@/lib/api/client";

import { endSession } from "./sign-out";

vi.mock("next/navigation", () => ({ useRouter: () => ({ push: vi.fn(), refresh: vi.fn() }) }));
vi.mock("@/lib/api/client", () => ({ getCachedBootstrap: vi.fn(), invalidateBootstrap: vi.fn() }));

const redirected = { type: "opaqueredirect", ok: false, status: 0 };
const status = (code: number) => ({ type: "basic", ok: code < 300, status: code });
const bootstrap = (token: string) => ({ ...status(200), json: async () => ({ csrfToken: token }) });
const offline = new TypeError("Failed to fetch");

const fetchMock = vi.fn();

function answer({ logout, bootstraps = [] }: { logout: unknown[]; bootstraps?: unknown[] }) {
  fetchMock.mockImplementation(async (path: string) => {
    const next = (path === "/auth/logout" ? logout : bootstraps).shift();
    if (next instanceof Error) throw next;
    return next;
  });
}

const logoutCalls = () => fetchMock.mock.calls.filter(([path]) => path === "/auth/logout");
const sentToken = (index: number) =>
  new Headers(logoutCalls()[index][1].headers).get("X-CSRF-TOKEN");

beforeEach(() => {
  fetchMock.mockReset();
  vi.stubGlobal("fetch", fetchMock);
  vi.mocked(getCachedBootstrap).mockReturnValue({ csrfToken: "cached" } as never);
});

describe("endSession", () => {
  it.each([
    ["redirect", { logout: [redirected] }, true, 1],
    ["400, then a redirect", { logout: [status(400), redirected], bootstraps: [bootstrap("fresh")] }, true, 2],
    ["400 two times", { logout: [status(400), status(400)], bootstraps: [bootstrap("fresh")] }, false, 2],
    ["400, then 401 on the retry", { logout: [status(400), status(401)], bootstraps: [bootstrap("fresh")] }, true, 2],
    ["400, then 401 on bootstrap", { logout: [status(400)], bootstraps: [status(401)] }, true, 1],
    ["400, then 503 on bootstrap", { logout: [status(400)], bootstraps: [status(503)] }, false, 1],
    ["401", { logout: [status(401)] }, true, 1],
    ["503", { logout: [status(503)] }, false, 1],
    ["no connection", { logout: [offline] }, false, 1],
  ])("%s", async (_name, answers, signedOut, calls) => {
    const before = window.location.href;
    answer(answers);

    expect(await endSession()).toBe(signedOut);
    expect(logoutCalls()).toHaveLength(calls);
    expect(sentToken(0)).toBe("cached");
    if (calls === 2) expect(sentToken(1)).toBe("fresh");
    expect(window.location.href).toBe(before);
  });

  it("asks_for_a_token_first_when_none_is_cached", async () => {
    vi.mocked(getCachedBootstrap).mockReturnValue(undefined);
    answer({ logout: [redirected], bootstraps: [bootstrap("first")] });

    expect(await endSession()).toBe(true);
    expect(sentToken(0)).toBe("first");
    expect(logoutCalls()[0][1]).toMatchObject({ method: "POST", redirect: "manual" });
  });
});
