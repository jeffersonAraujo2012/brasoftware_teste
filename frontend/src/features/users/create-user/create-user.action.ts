"use server";

import { revalidatePath } from "next/cache";
import { ApiError } from "@/shared/api/problem-details";
import { requireCurrentUser } from "@/shared/auth/session";
import { createUser } from "./create-user.api";
import { parseNewUserForm, readUserForm, withoutPassword } from "../shared/user-form/user-form.schema";
import { formStateFromApiError, initialFormState, type UserFormState } from "../shared/user-form/user-form.state";

// Server Actions can be called by a direct POST, so each one checks the session itself; the API then checks
// the profile of the person in the access token.
export async function createUserAction(_previous: UserFormState, formData: FormData): Promise<UserFormState> {
  await requireCurrentUser();

  const values = readUserForm(formData);
  const parsed = parseNewUserForm(values);
  if (!parsed.success) {
    return { values: withoutPassword(values), fieldErrors: parsed.fieldErrors };
  }

  let createdId: number;
  try {
    createdId = (await createUser(parsed.data)).id;
  } catch (error) {
    if (error instanceof ApiError) {
      return formStateFromApiError(values, error);
    }

    throw error;
  }

  // The form lives in a dialog over the list: refresh the list and hand back an empty form.
  revalidatePath("/users");
  return { ...initialFormState(), savedUserId: createdId };
}
