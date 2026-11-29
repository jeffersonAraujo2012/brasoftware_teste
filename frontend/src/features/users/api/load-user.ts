import "server-only";

import { notFound } from "next/navigation";
import { ApiError } from "@/shared/api/problem-details";
import type { User } from "../types/user";
import { getUser } from "./users-api";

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
