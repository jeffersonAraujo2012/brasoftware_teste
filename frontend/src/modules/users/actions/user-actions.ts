"use server";

import { revalidatePath } from "next/cache";
import { redirect } from "next/navigation";
import { ApiError } from "@/shared/api/problem-details";
import { createUser, deleteUser, updateUser } from "../api/users-api";
import { readUserForm, toUserInput, validateUserForm } from "../validation/user-form";
import { formStateFromApiError, initialFormState, type UserFormState } from "./user-form-state";

// This PoC has no authentication. In production every action must check who is calling,
// because Server Actions can be invoked by a direct POST.

export async function createUserAction(_previous: UserFormState, formData: FormData): Promise<UserFormState> {
  const values = readUserForm(formData);
  const fieldErrors = validateUserForm(values);
  if (Object.keys(fieldErrors).length > 0) {
    return { values, fieldErrors };
  }

  let createdId: number;
  try {
    createdId = (await createUser(toUserInput(values))).id;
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

export async function updateUserAction(
  id: string,
  _previous: UserFormState,
  formData: FormData,
): Promise<UserFormState> {
  const values = readUserForm(formData);
  const fieldErrors = validateUserForm(values);
  if (Object.keys(fieldErrors).length > 0) {
    return { values, fieldErrors };
  }

  try {
    await updateUser(id, toUserInput(values));
  } catch (error) {
    if (error instanceof ApiError) {
      return formStateFromApiError(values, error);
    }

    throw error;
  }

  revalidatePath("/users");
  // redirect throws a control-flow exception, so it stays outside the try/catch.
  redirect(`/users/${id}`);
}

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
  redirect("/users");
}
