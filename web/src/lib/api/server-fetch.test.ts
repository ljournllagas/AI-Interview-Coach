import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const { headersMock } = vi.hoisted(() => ({ headersMock: vi.fn() }));

vi.mock("next/headers", () => ({ headers: headersMock }));
vi.mock("@opennextjs/cloudflare", () => ({
  getCloudflareContext: () => {
    throw new Error("no Cloudflare context");
  },
}));

import { serverApiFetch } from "./server-fetch";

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
