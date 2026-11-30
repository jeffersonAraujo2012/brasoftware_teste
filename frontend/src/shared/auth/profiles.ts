// Profiles of the API contract, which are also the Keycloak realm roles.
export const PROFILES = ["master", "manager", "buyer", "seller"] as const;
export type Profile = (typeof PROFILES)[number];

export const PROFILE_LABELS: Record<Profile, string> = {
  master: "Master",
  manager: "Gerente",
  buyer: "Comprador",
  seller: "Vendedor",
};

export function isProfile(value: unknown): value is Profile {
  return typeof value === "string" && (PROFILES as readonly string[]).includes(value);
}
