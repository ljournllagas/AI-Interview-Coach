import { NextResponse, type NextRequest } from "next/server";

const CONNECT_SRC =
  "'self' https://generativelanguage.googleapis.com wss://generativelanguage.googleapis.com "
  + "https://*.r2.cloudflarestorage.com";

function contentSecurityPolicy(isDevelopment: boolean) {
  const connectSrc = isDevelopment ? `${CONNECT_SRC} ws://localhost:3000` : CONNECT_SRC;
  return (
    "default-src 'self'; base-uri 'self'; object-src 'none'; frame-ancestors 'none'; "
    + "form-action 'self'; img-src 'self' data: blob:; font-src 'self' data:; "
    + "style-src 'self' 'unsafe-inline'; script-src 'self' 'unsafe-inline' 'unsafe-eval'; "
    + "worker-src 'self' blob:; "
    + `connect-src ${connectSrc}`
  );
}

/**
 * Layouts don't receive the pathname, so the (app) layout reads it back from this header
 * to build the sign-in return URL.
 */
export function proxy(request: NextRequest) {
  const headers = new Headers(request.headers);
  headers.set("x-pathname", request.nextUrl.pathname + request.nextUrl.search);

  const isDevelopment = process.env.NODE_ENV === "development";
  const response = NextResponse.next({ request: { headers } });
  response.headers.set("x-content-type-options", "nosniff");
  response.headers.set("x-frame-options", "DENY");
  response.headers.set("referrer-policy", "no-referrer");
  response.headers.set("permissions-policy", "camera=(), microphone=(self), geolocation=()");
  response.headers.set("content-security-policy", contentSecurityPolicy(isDevelopment));
  if (process.env.NODE_ENV === "production") {
    response.headers.set("strict-transport-security", "max-age=31536000; includeSubDomains");
  }

  return response;
}

export const config = {
  // Page requests only: /api, /auth and /health are forwarded to the API.
  matcher: ["/((?!api|auth|health|_next/static|_next/image|favicon.ico).*)"],
};
