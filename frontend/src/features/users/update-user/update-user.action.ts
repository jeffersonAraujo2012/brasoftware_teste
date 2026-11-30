"use server";

import { revalidatePath } from "next/cache";
import { ApiError } from "@/shared/api/problem-details";
import { requireCurrentUser } from "@/shared/auth/session";
import { updateUser } from "./update-user.api";
import { parseUserForm, readUserForm } from "../shared/user-form/user-form.schema";
import { formStateFromApiError, type UserFormState } from "../shared/user-form/user-form.state";

// Server Actions can be called by a direct POST, so each one checks the session itself; the API then checks
// the profile of the person in the access token.
export async function updateUserAction(
  id: string,
  _previous: UserFormState,
  formData: FormData,
): Promise<UserFormState> {
  await requireCurrentUser();

  const values = readUserForm(formData);
  const parsed = parseUserForm(values);
  if (!parsed.success) {
    return { values, fieldErrors: parsed.fieldErrors };
  }

  try {
    await updateUser(id, parsed.data);
  } catch (error) {
    if (error instanceof ApiError) {
      return formStateFromApiError(values, error);
    }

    throw error;
  }

  // The form lives in a dialog over the list or the details: refresh both, and the dialog closes itself.
  revalidatePath("/users");
  revalidatePath(`/users/${id}`);
  return { values, fieldErrors: {}, savedUserId: Number(id) };
}
