"use server";

import { revalidatePath } from "next/cache";
import { ApiError } from "@/shared/api/problem-details";
import { updateUser } from "./update-user.api";
import { parseUserForm, readUserForm } from "../shared/user-form/user-form.schema";
import { formStateFromApiError, type UserFormState } from "../shared/user-form/user-form.state";

// This PoC has no authentication. In production every action must check who is calling,
// because Server Actions can be invoked by a direct POST.
export async function updateUserAction(
  id: string,
  _previous: UserFormState,
  formData: FormData,
): Promise<UserFormState> {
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
