import "server-only";

import { randomBytes } from "node:crypto";
import type { Profile } from "./profiles";

export type SessionUser = {
  subject: string;
  name: string;
  email: string;
  profile: Profile | null;
};

export type Session = {
  accessToken: string;
  refreshToken?: string;
  idToken?: string;
  // Epoch milliseconds.
  accessTokenExpiresAt: number;
  expiresAt: number;
  user: SessionUser;
};

// A login that went to Keycloak and has not come back yet.
export type PendingSignIn = {
  state: string;
  codeVerifier: string;
  returnTo: string;
  expiresAt: number;
};

// Tokens stay on this server (backend for frontend): the browser only holds a random session id in an
// httpOnly cookie, so scripts in the page can never read a token. The store lives in memory, which fits one
// instance of the interface; with more instances it would move to a shared store such as Redis.
// globalThis keeps it across module reloads in development.
const store = globalThis as typeof globalThis & {
  userManagementSessions?: Map<string, Session>;
  userManagementSignIns?: Map<string, PendingSignIn>;
};
const sessions = (store.userManagementSessions ??= new Map());
const signIns = (store.userManagementSignIns ??= new Map());

export function newId(): string {
  return randomBytes(32).toString("base64url");
}

export function saveSession(id: string, session: Session): void {
  removeExpired();
  sessions.set(id, session);
}

export function readSession(id: string): Session | undefined {
  const session = sessions.get(id);
  if (session && session.expiresAt <= Date.now()) {
    sessions.delete(id);
    return undefined;
  }

  return session;
}

export function deleteSession(id: string): void {
  sessions.delete(id);
}

export function savePendingSignIn(id: string, signIn: PendingSignIn): void {
  removeExpired();
  signIns.set(id, signIn);
}

// A pending sign-in can be used only once.
export function takePendingSignIn(id: string): PendingSignIn | undefined {
  const signIn = signIns.get(id);
  signIns.delete(id);
  return signIn && signIn.expiresAt > Date.now() ? signIn : undefined;
}

function removeExpired(): void {
  const now = Date.now();
  for (const [id, session] of sessions) {
    if (session.expiresAt <= now) sessions.delete(id);
  }
  for (const [id, signIn] of signIns) {
    if (signIn.expiresAt <= now) signIns.delete(id);
  }
}
