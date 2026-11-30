import "server-only";

import { type NextRequest, NextResponse } from "next/server";
import * as client from "openid-client";
import { oidcConfiguration, signedOutUrl } from "@/shared/auth/oidc";
import { SESSION_COOKIE } from "@/shared/auth/session";
import { deleteSession, readSession } from "@/shared/auth/session-store";

// POST /auth/logout: ends the session here and in Keycloak, so the next login asks for the password again.
// A POST (not a link) keeps other sites from signing people out with an image tag.
export async function signOut(request: NextRequest): Promise<NextResponse> {
  const id = request.cookies.get(SESSION_COOKIE)?.value;
  const session = id ? readSession(id) : undefined;
  if (id) {
    deleteSession(id);
  }

  const keycloakLogout = client.buildEndSessionUrl(oidcConfiguration(), {
    post_logout_redirect_uri: signedOutUrl(),
    ...(session?.idToken ? { id_token_hint: session.idToken } : {}),
  });

  // 303 turns the POST into a GET on the Keycloak logout page.
  const response = NextResponse.redirect(keycloakLogout, 303);
  response.cookies.delete(SESSION_COOKIE);
  return response;
}
