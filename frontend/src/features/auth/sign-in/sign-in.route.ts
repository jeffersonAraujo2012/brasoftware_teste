import "server-only";

import { type NextRequest, NextResponse } from "next/server";
import * as client from "openid-client";
import { authSettings } from "@/shared/auth/auth-settings";
import { callbackUrl, oidcConfiguration } from "@/shared/auth/oidc";
import { SESSION_COOKIE, sessionFromTokens } from "@/shared/auth/session";
import { newId, savePendingSignIn, saveSession, takePendingSignIn } from "@/shared/auth/session-store";

const SIGN_IN_COOKIE = "um_sign_in";
const SIGN_IN_LIFETIME_MS = 10 * 60_000;

// GET /auth/login: sends the browser to the Keycloak login page (Authorization Code flow with PKCE).
// The state and the PKCE verifier stay on this server; the browser only carries an id to find them again.
export async function startSignIn(request: NextRequest): Promise<NextResponse> {
  const codeVerifier = client.randomPKCECodeVerifier();
  const state = client.randomState();
  const id = newId();
  savePendingSignIn(id, {
    state,
    codeVerifier,
    returnTo: safeReturnTo(request.nextUrl.searchParams.get("returnTo")),
    expiresAt: Date.now() + SIGN_IN_LIFETIME_MS,
  });

  const loginPage = client.buildAuthorizationUrl(oidcConfiguration(), {
    redirect_uri: callbackUrl(),
    scope: "openid profile email",
    state,
    code_challenge: await client.calculatePKCECodeChallenge(codeVerifier),
    code_challenge_method: "S256",
    ui_locales: "pt-BR",
  });

  const response = NextResponse.redirect(loginPage);
  response.cookies.set(SIGN_IN_COOKIE, id, cookieOptions(SIGN_IN_LIFETIME_MS / 1000));
  return response;
}

// GET /auth/callback: Keycloak sends the browser back with a code, which this server exchanges for the tokens.
export async function completeSignIn(request: NextRequest): Promise<NextResponse> {
  const pending = takePendingSignIn(request.cookies.get(SIGN_IN_COOKIE)?.value ?? "");
  const appUrl = authSettings().appUrl;

  if (!pending || request.nextUrl.searchParams.has("error")) {
    return withoutSignInCookie(NextResponse.redirect(`${appUrl}/login?error=signin`));
  }

  let sessionId: string;
  try {
    // Rebuilt from the registered callback address, so the exchange matches the redirect_uri sent to Keycloak.
    const currentUrl = new URL(`${callbackUrl()}${request.nextUrl.search}`);
    const tokens = await client.authorizationCodeGrant(oidcConfiguration(), currentUrl, {
      pkceCodeVerifier: pending.codeVerifier,
      expectedState: pending.state,
    });
    sessionId = newId();
    saveSession(sessionId, sessionFromTokens(tokens));
  } catch (error) {
    console.error("Sign-in failed while exchanging the code with Keycloak.", error);
    return withoutSignInCookie(NextResponse.redirect(`${appUrl}/login?error=signin`));
  }

  const response = withoutSignInCookie(NextResponse.redirect(`${appUrl}${pending.returnTo}`));
  response.cookies.set(SESSION_COOKIE, sessionId, cookieOptions());
  return response;
}

// Only paths of this interface: an absolute or protocol-relative address would turn login into an open redirect.
function safeReturnTo(value: string | null): string {
  return value && value.startsWith("/") && !value.startsWith("//") ? value : "/users";
}

function withoutSignInCookie(response: NextResponse): NextResponse {
  response.cookies.delete(SIGN_IN_COOKIE);
  return response;
}

function cookieOptions(maxAgeSeconds?: number) {
  return {
    httpOnly: true,
    sameSite: "lax" as const,
    secure: authSettings().appUrl.startsWith("https://"),
    path: "/",
    maxAge: maxAgeSeconds,
  };
}
