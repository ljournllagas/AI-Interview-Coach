import { NextRequest } from "next/server";
import { afterEach, describe, expect, it, vi } from "vitest";

import { proxy } from "./proxy";

const PRODUCTION_CSP =
  "default-src 'self'; base-uri 'self'; object-src 'none'; frame-ancestors 'none'; form-action 'self'; "
  + "img-src 'self' data: blob:; font-src 'self' data:; style-src 'self' 'unsafe-inline'; "
  + "script-src 'self' 'unsafe-inline' 'unsafe-eval'; worker-src 'self' blob:; "
  + "connect-src 'self' https://generativelanguage.googleapis.com "
  + "wss://generativelanguage.googleapis.com https://*.r2.cloudflarestorage.com";

describe("proxy", () => {
  afterEach(() => {
    vi.unstubAllEnvs();
  });

  it("sets_x_pathname_with_search", () => {
    const response = proxy(new NextRequest("https://app.test/settings?x=1"));

    expect(response.headers.get("x-middleware-request-x-pathname")).toBe("/settings?x=1");
  });

  it("sets_security_headers_on_page_responses", () => {
    const response = proxy(new NextRequest("https://app.test/settings"));

    expect(response.headers.get("x-content-type-options")).toBe("nosniff");
    expect(response.headers.get("x-frame-options")).toBe("DENY");
    expect(response.headers.get("referrer-policy")).toBe("no-referrer");
    expect(response.headers.get("permissions-policy")).toBe(
      "camera=(), microphone=(self), geolocation=()",
    );
    expect(response.headers.get("content-security-policy")).toBe(PRODUCTION_CSP);
    expect(response.headers.get("strict-transport-security")).toBeNull();
  });

  it("adds_the_local_websocket_source_only_in_development", () => {
    vi.stubEnv("NODE_ENV", "development");
    const development = proxy(new NextRequest("https://app.test/settings"));
    expect(development.headers.get("content-security-policy")).toContain(" ws://localhost:3000");

    vi.unstubAllEnvs();
    const nonDevelopment = proxy(new NextRequest("https://app.test/settings"));
    expect(nonDevelopment.headers.get("content-security-policy")).not.toContain("ws://localhost:3000");
  });

  it("adds_hsts_only_in_production", () => {
    vi.stubEnv("NODE_ENV", "production");
    const response = proxy(new NextRequest("https://app.test/settings"));

    expect(response.headers.get("strict-transport-security")).toBe(
      "max-age=31536000; includeSubDomains",
    );
    expect(response.headers.get("content-security-policy")).toBe(PRODUCTION_CSP);
  });
});
