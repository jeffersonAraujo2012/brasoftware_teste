import { ApiError } from "@/shared/api/problem-details";
import type { Profile } from "@/shared/auth/profiles";
import { FIELD_MESSAGES, withoutPassword, type UserFieldErrors, type UserFormValues } from "./user-form.schema";
import { USER_STATUSES, type User, type UserField } from "../user.types";

// What the form needs to render after a submit: the typed values and why they were rejected,
// or, when the action keeps the user on the page, the id of the user it saved.
export type UserFormState = {
  values: UserFormValues;
  fieldErrors: UserFieldErrors;
  formError?: string;
  savedUserId?: number;
};

const USER_FIELDS: readonly UserField[] = ["fullName", "email", "cpf", "status", "profile", "temporaryPassword"];

const CONFLICT_MESSAGES: Partial<Record<UserField, string>> = {
  email: "Já existe um usuário com este e-mail.",
  cpf: "Já existe um usuário com este CPF.",
};

// A new user starts with the most restricted profile the person can assign.
export function initialFormState(user?: User, defaultProfile: Profile = "seller"): UserFormState {
  return {
    values: {
      fullName: user?.fullName ?? "",
      email: user?.email ?? "",
      cpf: user?.cpf ?? "",
      status: user?.status ?? USER_STATUSES[0],
      profile: user?.profile ?? defaultProfile,
      temporaryPassword: "",
    },
    fieldErrors: {},
  };
}

// Translates API failures the user can fix into field messages; anything else becomes a general message.
// The password is never echoed back to the browser.
export function formStateFromApiError(submitted: UserFormValues, error: ApiError): UserFormState {
  const problem = error.problem;
  const values = withoutPassword(submitted);

  if (error.status === 400 && problem?.errors) {
    const fieldErrors: UserFieldErrors = {};
    for (const field of USER_FIELDS) {
      if (problem.errors[field]) {
        fieldErrors[field] = FIELD_MESSAGES[field];
      }
    }

    const hasFieldErrors = Object.keys(fieldErrors).length > 0;
    return { values, fieldErrors, formError: hasFieldErrors ? undefined : "Os dados enviados são inválidos." };
  }

  if (error.status === 409 && problem?.field && isUserField(problem.field)) {
    return { values, fieldErrors: { [problem.field]: CONFLICT_MESSAGES[problem.field] } };
  }

  if (error.status === 403) {
    return { values, fieldErrors: {}, formError: "O seu perfil não permite esta alteração." };
  }

  if (error.status === 404) {
    return { values, fieldErrors: {}, formError: "Este usuário não existe mais." };
  }

  if (error.status === 503) {
    return {
      values,
      fieldErrors: {},
      formError: "O serviço de login está indisponível, então nada foi salvo. Tente de novo em instantes.",
    };
  }

  return { values, fieldErrors: {}, formError: unexpectedErrorMessage(error) };
}

export function unexpectedErrorMessage(error: ApiError): string {
  const trace = error.problem?.traceId ? ` Código para suporte: ${error.problem.traceId}.` : "";
  return `Não foi possível concluir a operação. Tente novamente.${trace}`;
}

function isUserField(value: string): value is UserField {
  return (USER_FIELDS as readonly string[]).includes(value);
}
