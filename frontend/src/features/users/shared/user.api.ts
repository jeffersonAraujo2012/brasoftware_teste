import "server-only";

// Address of the users resource in the API, used by every use case.
export const USERS_PATH = "/api/users";

export function userPath(id: string): string {
  return `${USERS_PATH}/${encodeURIComponent(id)}`;
}
