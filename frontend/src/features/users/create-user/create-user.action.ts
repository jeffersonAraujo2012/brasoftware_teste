"use server";

import { revalidatePath } from "next/cache";
import { ApiError } from "@/shared/api/problem-details";
import { createUser } from "./create-user.api";
import { parseUserForm, readUserForm } from "../shared/user-form/user-form.schema";
import { formStateFromApiError, initialFormState, type UserFormState } from "../shared/user-form/user-form.state";

// This PoC has no authentication. In production every action must check who is calling,
// because Server Actions can be invoked by a direct POST.
export async function createUserAction(_previous: UserFormState, formData: FormData): Promise<UserFormState> {
  const values = readUserForm(formData);
  const parsed = parseUserForm(values);
  if (!parsed.success) {
    return { values, fieldErrors: parsed.fieldErrors };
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
