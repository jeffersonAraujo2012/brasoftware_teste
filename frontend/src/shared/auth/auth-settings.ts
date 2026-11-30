import "server-only";

// Read on the server only. The client secret never reaches the browser.
export type AuthSettings = {
  // Address the browser uses to reach Keycloak: login page and logout.
  publicUrl: string;
  // Address the Next.js server uses to reach Keycloak: token exchange and refresh. Inside Docker it is the
  // service name (http://keycloak:8080); outside Docker it is the same as publicUrl.
  internalUrl: string;
  realm: string;
  clientId: string;
  clientSecret: string;
  // Address of this interface as typed in the browser; Keycloak redirects back only to it.
  appUrl: string;
};

export function authSettings(): AuthSettings {
  const clientSecret = process.env.KEYCLOAK_CLIENT_SECRET;
  if (!clientSecret) {
    throw new Error("KEYCLOAK_CLIENT_SECRET must be configured (see frontend/.env.example).");
  }

  const publicUrl = withoutTrailingSlash(process.env.KEYCLOAK_PUBLIC_URL ?? "http://localhost:8180");
  return {
    publicUrl,
    internalUrl: withoutTrailingSlash(process.env.KEYCLOAK_INTERNAL_URL ?? publicUrl),
    realm: process.env.KEYCLOAK_REALM ?? "user-management",
    clientId: process.env.KEYCLOAK_CLIENT_ID ?? "user-management-web",
    clientSecret,
    appUrl: withoutTrailingSlash(process.env.APP_URL ?? "http://localhost:3000"),
  };
}

function withoutTrailingSlash(url: string): string {
  return url.replace(/\/+$/, "");
}
