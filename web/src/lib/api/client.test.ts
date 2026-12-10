// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch, getBootstrap, invalidateBootstrap } from "./client";
import { ApiError, NotReadyError, UnauthorizedError } from "./errors";

const bootstrap = {
  appVersion: "abc123",
  profileComplete: false,
  aiConsentState: "never",
  consentVersion: "2026-12-10",
  csrfToken: "csrf-token",
};

function jsonResponse(status: number, body?: unknown) {
  return {
    ok: status >= 200 && status < 300,
    status,
    text: async () => (body === undefined ? "" : JSON.stringify(body)),
  } as Response;
}

function stubFetch(handler: (url: string, init?: RequestInit) => Response) {
  const mock = vi.fn(async (url: string, init?: RequestInit) => handler(url, init));
  vi.stubGlobal("fetch", mock);
  return mock;
}

function requestHeaders(mock: ReturnType<typeof stubFetch>, url: string) {
  const call = mock.mock.calls.find(([called]) => called === url);
  return call?.[1]?.headers as Headers | undefined;
}

const location = { href: "", pathname: "/settings", search: "?tab=theme" };

beforeEach(() => {
  location.href = "";
  Object.defineProperty(window, "location", { value: location, writable: true, configurable: true });
  invalidateBootstrap();
});

describe("apiFetch", () => {
  it("adds_csrf_header_on_put", async () => {
    const mock = stubFetch((url) =>
      url === "/api/v1/bootstrap" ? jsonResponse(200, bootstrap) : jsonResponse(200, { theme: "dark" }),
    );

    await apiFetch("/api/v1/settings", { method: "PUT", body: JSON.stringify({ theme: "dark" }) });

    expect(requestHeaders(mock, "/api/v1/settings")?.get("X-CSRF-TOKEN")).toBe("csrf-token");
  });

  it("no_csrf_on_get", async () => {
    const mock = stubFetch(() => jsonResponse(200, { theme: "system" }));

    await apiFetch("/api/v1/settings");

    expect(mock).toHaveBeenCalledOnce();
    expect(mock.mock.calls[0][0]).toBe("/api/v1/settings");
  });

  it("401_redirects_to_signin_with_return_url", async () => {
    stubFetch((url) => (url === "/api/v1/bootstrap" ? jsonResponse(200, bootstrap) : jsonResponse(401)));

    await expect(apiFetch("/api/v1/settings", { method: "PUT" })).rejects.toBeInstanceOf(UnauthorizedError);
    expect(location.href).toBe("/signin?returnUrl=%2Fsettings%3Ftab%3Dtheme");
  });

  it("503_without_code_throws_NotReady", async () => {
    stubFetch(() => jsonResponse(503, { status: "not_ready", checks: { database: "unreachable" } }));

    await expect(apiFetch("/health/ready")).rejects.toBeInstanceOf(NotReadyError);
  });

  it("503_with_code_throws_ApiError_with_code", async () => {
    stubFetch(() =>
      jsonResponse(503, { title: "Unavailable", code: "AI_PROVIDER_TEMPORARILY_UNAVAILABLE" }),
    );

    const error = await apiFetch("/api/v1/developer-profile").catch((caught: unknown) => caught);

    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).code).toBe("AI_PROVIDER_TEMPORARILY_UNAVAILABLE");
  });

  it("network_error_throws_NotReady", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => Promise.reject(new TypeError("fetch failed"))));

    await expect(apiFetch("/api/v1/settings")).rejects.toBeInstanceOf(NotReadyError);
  });

  it("400_maps_field_errors", async () => {
    stubFetch(() =>
      jsonResponse(400, { title: "One or more validation errors occurred.", errors: { displayName: ["Required"] } }),
    );

    const error = await apiFetch("/api/v1/developer-profile").catch((caught: unknown) => caught);

    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).status).toBe(400);
    expect((error as ApiError).fieldErrors).toEqual({ displayName: ["Required"] });
  });
});

describe("getBootstrap", () => {
  it("is_cached_until_invalidated", async () => {
    const mock = stubFetch(() => jsonResponse(200, bootstrap));

    const first = await getBootstrap();
    const second = await getBootstrap();
    invalidateBootstrap();
    await getBootstrap();

    expect(first).toEqual(bootstrap);
    expect(second).toBe(first);
    expect(mock).toHaveBeenCalledTimes(2);
  });
});
