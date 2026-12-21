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

import { serverApiFetch, serverApiJson, serverApiJsonOrNull } from "./server-fetch";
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

describe("serverApiJsonOrNull", () => {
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

  it("returns the parsed body on success", async () => {
    stubFetch(async () => Response.json({ ok: true }));

    await expect(serverApiJsonOrNull<{ ok: boolean }>("/api/v1/career-profiles/x")).resolves.toEqual({
      ok: true,
    });
  });

  it.each([
    [404, { title: "Not Found", code: "COMPETENCY_NOT_FOUND" }],
    [409, { title: "Conflict", code: "CONFLICT" }],
    [500, { title: "Server Error", code: "INTERNAL_ERROR" }],
  ])("returns null for a coded %i response", async (status, body) => {
    stubFetch(async () => Response.json(body, { status }));

    await expect(serverApiJsonOrNull("/api/v1/x")).resolves.toBeNull();
  });

  it("rethrows UnauthorizedError on 401", async () => {
    stubFetch(async () => Response.json({ title: "Unauthorized" }, { status: 401 }));

    await expect(serverApiJsonOrNull("/api/v1/x")).rejects.toBeInstanceOf(UnauthorizedError);
  });

  it("rethrows NotReadyError for an uncoded 503", async () => {
    stubFetch(async () => Response.json({ status: "not_ready" }, { status: 503 }));

    await expect(serverApiJsonOrNull("/api/v1/x")).rejects.toBeInstanceOf(NotReadyError);
  });

  it("rethrows NotReadyError on a network rejection", async () => {
    stubFetch(async () => {
      throw new TypeError("fetch failed");
    });

    await expect(serverApiJsonOrNull("/api/v1/x")).rejects.toBeInstanceOf(NotReadyError);
  });

  it("returns null for a non-ApiError failure", async () => {
    stubFetch(
      async () =>
        ({
          ok: true,
          status: 200,
          text: async () => {
            throw new Error("stream failed");
          },
        }) as unknown as Response,
    );

    await expect(serverApiJsonOrNull("/api/v1/x")).resolves.toBeNull();
  });

  it("still rethrows auth and not-ready failures instead of null", async () => {
    stubFetch(async () => Response.json({ title: "Unauthorized" }, { status: 401 }));
    await expect(serverApiJsonOrNull("/api/v1/x")).rejects.toBeInstanceOf(UnauthorizedError);

    stubFetch(async () => Response.json({ status: "not_ready" }, { status: 503 }));
    await expect(serverApiJsonOrNull("/api/v1/x")).rejects.toBeInstanceOf(NotReadyError);
  });
});
