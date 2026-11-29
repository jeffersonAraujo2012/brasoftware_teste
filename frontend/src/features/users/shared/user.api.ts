import "server-only";

import { notFound } from "next/navigation";
import { apiRequest } from "@/shared/api/api-client";
import { ApiError } from "@/shared/api/problem-details";
import type { User } from "./user.types";

// Address of the users resource in the API, used by every use case.
export const USERS_PATH = "/api/users";

export function userPath(id: string): string {
  return `${USERS_PATH}/${encodeURIComponent(id)}`;
}

export function getUser(id: string): Promise<User> {
  return apiRequest<User>(userPath(id));
}

// For pages addressed by id: an id the API rejects (400) or cannot find (404) shows the 404 page.
export async function loadUserOrNotFound(id: string): Promise<User> {
  try {
    return await getUser(id);
  } catch (error) {
    if (error instanceof ApiError && (error.status === 400 || error.status === 404)) {
      notFound();
    }

    throw error;
  }
}
