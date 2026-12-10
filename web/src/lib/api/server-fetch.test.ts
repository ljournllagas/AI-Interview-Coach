import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const { headersMock } = vi.hoisted(() => ({ headersMock: vi.fn() }));

vi.mock("next/headers", () => ({ headers: headersMock }));
vi.mock("@opennextjs/cloudflare", () => ({
  getCloudflareContext: () => {
    throw new Error("no Cloudflare context");
  },
}));

import { serverApiFetch, serverApiJson } from "./server-fetch";
import { ApiError, NotReadyError, UnauthorizedError } from "./errors";

describe("serverApiFetch", () => {
  beforeEach(() => {
    headersMock.mockResolvedValue(
      new Headers({ cookie: "a=b", "cf-connecting-ip": "203.0.113.9" }),
    );
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    headersMock.mockReset();
  });

  it("calls the local API with the incoming cookie and client IP in development", async () => {
    const fetchMock = vi
      .fn<(url: string, init?: RequestInit) => Promise<Response>>()
      .mockImplementation(async () => new Response('{"status":"live"}'));
    vi.stubGlobal("fetch", fetchMock);

    const response = await serverApiFetch("/health/live");

    expect(response.ok).toBe(true);
    expect(fetchMock).toHaveBeenCalledOnce();

    const [url, init] = fetchMock.mock.calls[0];
    const forwarded = init?.headers as Headers;
    expect(url).toBe("http://localhost:5080/health/live");
    expect(forwarded.get("cookie")).toBe("a=b");
    expect(forwarded.get("cf-connecting-ip")).toBe("203.0.113.9");
  });
});

describe("serverApiJson", () => {
  beforeEach(() => {
    headersMock.mockResolvedValue(new Headers({ cookie: "a=b" }));
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    headersMock.mockReset();
  });

  function stubFetch(response: () => Promise<Response>) {
    vi.stubGlobal("fetch", vi.fn(response));
  }

  it("json_network_error_throws_NotReady", async () => {
    stubFetch(async () => {
      throw new TypeError("fetch failed");
    });

    await expect(serverApiJson("/api/v1/settings")).rejects.toBeInstanceOf(NotReadyError);
  });

  it("json_503_without_code_throws_NotReady", async () => {
    stubFetch(async () =>
      Response.json({ status: "not_ready", checks: { database: "unreachable" } }, { status: 503 }),
    );

    await expect(serverApiJson("/health/ready")).rejects.toBeInstanceOf(NotReadyError);
  });

  it("json_503_with_code_throws_ApiError", async () => {
    stubFetch(async () =>
      Response.json({ title: "Unavailable", code: "AI_PROVIDER_TEMPORARILY_UNAVAILABLE" }, { status: 503 }),
    );

    const error = await serverApiJson("/api/v1/developer-profile").catch((caught: unknown) => caught);

    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).code).toBe("AI_PROVIDER_TEMPORARILY_UNAVAILABLE");
  });

  it("json_401_throws_Unauthorized", async () => {
    stubFetch(async () => Response.json({ title: "Unauthorized" }, { status: 401 }));

    await expect(serverApiJson("/auth/me")).rejects.toBeInstanceOf(UnauthorizedError);
  });
});
