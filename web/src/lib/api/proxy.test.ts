import { afterEach, describe, expect, it, vi } from "vitest";

import { isApiPath, proxyToApi } from "./proxy";

type FetchMock = ReturnType<typeof vi.fn<(request: Request) => Promise<Response>>>;

function stubFetch(response: Response): FetchMock {
  const fetchMock = vi.fn<(request: Request) => Promise<Response>>().mockResolvedValue(response);
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

describe("isApiPath", () => {
  it.each(["/api/v1/x", "/auth/login", "/health/ready"])("routes %s to the API", (path) => {
    expect(isApiPath(path)).toBe(true);
  });

  it.each(["/", "/settings", "/apis", "/_next/static/a.js"])("leaves %s to Next.js", (path) => {
    expect(isApiPath(path)).toBe(false);
  });
});

describe("proxyToApi", () => {
  afterEach(() => vi.unstubAllGlobals());

  it("sends the request to API_ORIGIN with the origin secret and manual redirects", async () => {
    const fetchMock = stubFetch(new Response("ok"));

    await proxyToApi(
      new Request("https://app.example/api/v1/x?y=1", {
        method: "POST",
        headers: { cookie: "a=b", "content-type": "application/json" },
        body: '{"n":1}',
      }),
      { API_ORIGIN: "https://api.example", ORIGIN_SECRET: "s3cret" },
    );

    const sent = fetchMock.mock.calls[0][0];
    expect(sent.url).toBe("https://api.example/api/v1/x?y=1");
    expect(sent.method).toBe("POST");
    expect(sent.redirect).toBe("manual");
    expect(sent.headers.get("x-origin-auth")).toBe("s3cret");
    expect(sent.headers.get("cookie")).toBe("a=b");
    expect(await sent.text()).toBe('{"n":1}');
  });

  it("returns a redirect with every Set-Cookie unchanged", async () => {
    const headers = new Headers({ location: "https://accounts.google.com/o/oauth2/v2/auth" });
    headers.append("set-cookie", "a=1; Path=/");
    headers.append("set-cookie", "b=2; Path=/");
    stubFetch(new Response(null, { status: 302, headers }));

    const response = await proxyToApi(new Request("https://app.example/auth/login"), {
      API_ORIGIN: "https://api.example",
      ORIGIN_SECRET: "s3cret",
    });

    expect(response.status).toBe(302);
    expect(response.headers.get("location")).toBe("https://accounts.google.com/o/oauth2/v2/auth");
    expect(response.headers.getSetCookie()).toEqual(["a=1; Path=/", "b=2; Path=/"]);
  });

  it("calls the local API without the origin header when API_ORIGIN is empty", async () => {
    const fetchMock = stubFetch(new Response("ok"));

    await proxyToApi(new Request("https://app.example/health/live"), {
      API_ORIGIN: "",
      ORIGIN_SECRET: "s3cret",
    });

    const sent = fetchMock.mock.calls[0][0];
    expect(sent.url).toBe("http://localhost:5080/health/live");
    expect(sent.headers.has("x-origin-auth")).toBe(false);
  });
});
