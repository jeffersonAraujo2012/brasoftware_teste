import "server-only";

import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import * as client from "openid-client";
import { oidcConfiguration } from "./oidc";
import { PROFILES, type Profile } from "./profiles";
import { deleteSession, readSession, saveSession, type Session, type SessionUser } from "./session-store";

export const SESSION_COOKIE = "um_session";

// Renew the access token a little before it expires, so a request never leaves with an expired token.
const RENEW_BEFORE_MS = 30_000;

export type { SessionUser };

// Builds the session from Keycloak's token response. The ID token claims carry the person's name, e-mail and
// realm roles; the highest of the four profiles is the one the interface shows.
export function sessionFromTokens(tokens: client.TokenEndpointResponse & client.TokenEndpointResponseHelpers): Session {
  const claims = tokens.claims();
  const roles = Array.isArray(claims?.roles) ? claims.roles : [];
  const profile: Profile | null = PROFILES.find((candidate) => roles.includes(candidate)) ?? null;
  const now = Date.now();
  // Keycloak sends how long the refresh token lives; the session ends with it.
  const refreshExpiresIn = Number((tokens as { refresh_expires_in?: number }).refresh_expires_in ?? 0);

  return {
    accessToken: tokens.access_token,
    refreshToken: tokens.refresh_token,
    idToken: tokens.id_token,
    accessTokenExpiresAt: now + (tokens.expires_in ?? 0) * 1000,
    expiresAt: now + Math.max(refreshExpiresIn, tokens.expires_in ?? 0) * 1000,
    user: {
      subject: String(claims?.sub ?? ""),
      name: displayName(claims),
      email: String(claims?.email ?? ""),
      profile,
    },
  };
}

// Keycloak keeps first and last names apart and always has both, so the API repeats a one-word name as the
// last name ("Administrador Administrador"). The interface shows it once.
function displayName(claims: client.IDToken | undefined): string {
  const given = String(claims?.given_name ?? "");
  const family = String(claims?.family_name ?? "");
  if (!given) {
    return String(claims?.name ?? claims?.email ?? "");
  }

  return family && family !== given ? `${given} ${family}` : given;
}

export async function sessionId(): Promise<string | undefined> {
  return (await cookies()).get(SESSION_COOKIE)?.value;
}

export async function getCurrentUser(): Promise<SessionUser | null> {
  const id = await sessionId();
  return id ? (readSession(id)?.user ?? null) : null;
}

// For pages and Server Actions that need someone signed in: without a session, go to the login page.
export async function requireCurrentUser(): Promise<SessionUser> {
  const user = await getCurrentUser();
  if (!user) {
    redirect("/login");
  }

  return user;
}

// A valid access token for the API, renewed with the refresh token when it is about to expire. When Keycloak
// refuses to renew it (the session was ended, for example because the user was deactivated), the session ends
// here too and the person goes back to the login page.
export async function requireAccessToken(): Promise<string> {
  const id = await sessionId();
  const session = id ? readSession(id) : undefined;
  if (!id || !session) {
    redirect("/login");
  }

  if (session.accessTokenExpiresAt - RENEW_BEFORE_MS > Date.now()) {
    return session.accessToken;
  }

  if (session.refreshToken) {
    try {
      const renewed = sessionFromTokens(await client.refreshTokenGrant(oidcConfiguration(), session.refreshToken));
      saveSession(id, renewed);
      return renewed.accessToken;
    } catch {
      // Falls through to ending the session.
    }
  }

  deleteSession(id);
  redirect("/login?expired=1");
}

// Called when the API answers 401: the token was refused, so the session is no longer useful.
export async function endCurrentSession(): Promise<never> {
  const id = await sessionId();
  if (id) {
    deleteSession(id);
  }

  redirect("/login?expired=1");
}
