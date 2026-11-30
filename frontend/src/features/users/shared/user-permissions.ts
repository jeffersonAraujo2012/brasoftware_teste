import { PROFILES, type Profile } from "@/shared/auth/profiles";
import type { SessionUser } from "@/shared/auth/session-store";
import type { User } from "./user.types";

// Same rules as the API (UsersController and Api/Security), used only to hide what the person cannot do.
// The API still checks every request, so a hidden button is never the protection.

export function canManageUsers(viewer: SessionUser): boolean {
  return viewer.profile === "master" || viewer.profile === "manager";
}

export function canEditUser(viewer: SessionUser, user: User): boolean {
  return viewer.profile === "master" || (viewer.profile === "manager" && user.profile !== "master");
}

// Nobody deletes their own account; the e-mail identifies it, since it is the Keycloak username.
export function canDeleteUser(viewer: SessionUser, user: User): boolean {
  return viewer.profile === "master" && user.email !== viewer.email;
}

export function assignableProfiles(viewer: SessionUser): readonly Profile[] {
  if (viewer.profile === "master") return PROFILES;
  if (viewer.profile === "manager") return PROFILES.filter((profile) => profile !== "master");
  return [];
}
