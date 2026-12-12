export type ApiProxyEnv = { API_ORIGIN?: string; ORIGIN_SECRET?: string };

const devApiOrigin = "http://localhost:5080";

export function isApiPath(pathname: string): boolean {
  return (
    pathname.startsWith("/api/") || pathname.startsWith("/auth/") || pathname.startsWith("/health/")
  );
}

/**
 * Forwards a browser request to the API on Cloud Run, proving it came through the Worker with
 * the origin secret. Redirects are passed back untouched so the OIDC sign-in flow reaches the
 * browser. An empty API_ORIGIN (local `cf:preview`) means the local API.
 */
export function proxyToApi(request: Request, env: ApiProxyEnv): Promise<Response> {
  const { pathname, search } = new URL(request.url);
  const headers = new Headers(request.headers);
  if (env.API_ORIGIN) headers.set("x-origin-auth", env.ORIGIN_SECRET ?? "");

  return fetch(
    new Request(`${env.API_ORIGIN || devApiOrigin}${pathname}${search}`, {
      method: request.method,
      headers,
      body: request.body,
      redirect: "manual",
      // Required by Node's fetch for a streamed body; ignored by Workers.
      duplex: "half",
    } as RequestInit),
  );
}
