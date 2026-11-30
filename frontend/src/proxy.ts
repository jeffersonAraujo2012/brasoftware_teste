import { type NextRequest, NextResponse } from "next/server";

// First barrier: without the session cookie, every page goes to the login page, remembering where the person
// wanted to go. It only checks that the cookie exists; pages, Server Actions and the API client still check
// the session itself, because a proxy matcher can silently stop covering a route.
export function proxy(request: NextRequest) {
  if (request.cookies.has("um_session")) {
    return NextResponse.next();
  }

  const login = new URL("/login", request.url);
  login.searchParams.set("returnTo", `${request.nextUrl.pathname}${request.nextUrl.search}`);
  return NextResponse.redirect(login);
}

export const config = {
  // Everything except the login page, the login routes and Next.js files.
  matcher: ["/((?!login|auth/|_next/|favicon.ico).*)"],
};
