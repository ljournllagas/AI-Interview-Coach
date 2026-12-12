import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const { headersMock, cloudflareEnv } = vi.hoisted(() => ({
  headersMock: vi.fn(),
  cloudflareEnv: { current: undefined as Record<string, string> | undefined },
}));

vi.mock("next/headers", () => ({ headers: headersMock }));
vi.mock("@opennextjs/cloudflare", () => ({
  getCloudflareContext: () => {
    if (!cloudflareEnv.current) throw new Error("no Cloudflare context");
    return { env: cloudflareEnv.current };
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
    cloudflareEnv.current = undefined;
  });

  function stubFetch() {
    const fetchMock = vi
      .fn<(url: string, init?: RequestInit) => Promise<Response>>()
      .mockImplementation(async () => new Response('{"status":"live"}'));
    vi.stubGlobal("fetch", fetchMock);
    return fetchMock;
  }

  it("calls API_ORIGIN with the origin secret and cookie on Cloudflare", async () => {
    cloudflareEnv.current = { API_ORIGIN: "https://api.example", ORIGIN_SECRET: "s3cret" };
    const fetchMock = stubFetch();

    await serverApiFetch("/api/v1/settings");

    const [url, init] = fetchMock.mock.calls[0];
    const forwarded = init?.headers as Headers;
    expect(url).toBe("https://api.example/api/v1/settings");
    expect(forwarded.get("x-origin-auth")).toBe("s3cret");
    expect(forwarded.get("cookie")).toBe("a=b");
    expect(forwarded.has("cf-connecting-ip")).toBe(false);
  });

  it("calls the local API without the origin header when API_ORIGIN is empty", async () => {
    cloudflareEnv.current = { API_ORIGIN: "", ORIGIN_SECRET: "s3cret" };
    const fetchMock = stubFetch();

    await serverApiFetch("/health/live");

    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toBe("http://localhost:5080/health/live");
    expect((init?.headers as Headers).has("x-origin-auth")).toBe(false);
  });

  it("calls the local API with the incoming cookie in development", async () => {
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
    expect(forwarded.has("cf-connecting-ip")).toBe(false);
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
