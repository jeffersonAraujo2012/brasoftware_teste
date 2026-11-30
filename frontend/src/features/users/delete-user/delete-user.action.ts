"use server";

import { revalidatePath } from "next/cache";
import { redirect } from "next/navigation";
import { ApiError } from "@/shared/api/problem-details";
import { requireCurrentUser } from "@/shared/auth/session";
import { deleteUser } from "./delete-user.api";

// Server Actions can be called by a direct POST, so each one checks the session itself; the API then checks
// the profile of the person in the access token.
export async function deleteUserAction(id: string): Promise<void> {
  await requireCurrentUser();

  try {
    await deleteUser(id);
  } catch (error) {
    // Someone else already deleted it: the outcome the user asked for.
    if (!(error instanceof ApiError && error.status === 404)) {
      throw error;
    }
  }

  revalidatePath("/users");
  // redirect throws a control-flow exception, so it stays outside the try/catch.
  redirect("/users");
}
