import "server-only";

import * as client from "openid-client";
import { authSettings } from "./auth-settings";

let configuration: client.Configuration | undefined;

// OpenID Connect client for the Keycloak realm, built by hand instead of by discovery: the browser reaches
// Keycloak through the public address and this server through the internal one (inside Docker), while the
// issuer in the tokens is always the public address.
export function oidcConfiguration(): client.Configuration {
  if (configuration) {
    return configuration;
  }

  const settings = authSettings();
  const publicRealm = `${settings.publicUrl}/realms/${settings.realm}`;
  const internalRealm = `${settings.internalUrl}/realms/${settings.realm}`;
  configuration = new client.Configuration(
    {
      issuer: publicRealm,
      authorization_endpoint: `${publicRealm}/protocol/openid-connect/auth`,
      end_session_endpoint: `${publicRealm}/protocol/openid-connect/logout`,
      token_endpoint: `${internalRealm}/protocol/openid-connect/token`,
      jwks_uri: `${internalRealm}/protocol/openid-connect/certs`,
    },
    settings.clientId,
    undefined,
    client.ClientSecretBasic(settings.clientSecret),
  );

  // Local Keycloak runs on plain HTTP; production must use HTTPS.
  if (settings.internalUrl.startsWith("http://") || settings.publicUrl.startsWith("http://")) {
    client.allowInsecureRequests(configuration);
  }

  return configuration;
}

export function callbackUrl(): string {
  return `${authSettings().appUrl}/auth/callback`;
}

export function signedOutUrl(): string {
  return `${authSettings().appUrl}/login`;
}
