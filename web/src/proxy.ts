import { NextResponse, type NextRequest } from "next/server";

/**
 * Layouts don't receive the pathname, so the (app) layout reads it back from this header
 * to build the sign-in return URL.
 */
export function proxy(request: NextRequest) {
  const headers = new Headers(request.headers);
  headers.set("x-pathname", request.nextUrl.pathname + request.nextUrl.search);

  return NextResponse.next({ request: { headers } });
}

export const config = {
  // Page requests only: /api, /auth and /health are forwarded to the API.
  matcher: ["/((?!api|auth|health|_next/static|_next/image|favicon.ico).*)"],
};
