"use server";

import { revalidatePath } from "next/cache";
import { redirect } from "next/navigation";
import { ApiError } from "@/shared/api/problem-details";
import { deleteUser } from "./delete-user.api";

// This PoC has no authentication. In production every action must check who is calling,
// because Server Actions can be invoked by a direct POST.
export async function deleteUserAction(id: string): Promise<void> {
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
