import { ApiError } from "@/shared/api/problem-details";
import { FIELD_MESSAGES, type UserFieldErrors, type UserFormValues } from "../schemas/user-form.schema";
import { USER_STATUSES, type User, type UserField } from "../types/user";

// What the form needs to render after a submit: the typed values and why they were rejected,
// or, when the action keeps the user on the page, the id of the user it saved.
export type UserFormState = {
  values: UserFormValues;
  fieldErrors: UserFieldErrors;
  formError?: string;
  savedUserId?: number;
};

const USER_FIELDS: readonly UserField[] = ["fullName", "email", "cpf", "status"];

const CONFLICT_MESSAGES: Partial<Record<UserField, string>> = {
  email: "Já existe um usuário com este e-mail.",
  cpf: "Já existe um usuário com este CPF.",
};

export function initialFormState(user?: User): UserFormState {
  return {
    values: {
      fullName: user?.fullName ?? "",
      email: user?.email ?? "",
      cpf: user?.cpf ?? "",
      status: user?.status ?? USER_STATUSES[0],
    },
    fieldErrors: {},
  };
}

// Translates API failures the user can fix into field messages; anything else becomes a general message.
export function formStateFromApiError(values: UserFormValues, error: ApiError): UserFormState {
  const problem = error.problem;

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

  if (error.status === 404) {
    return { values, fieldErrors: {}, formError: "Este usuário não existe mais." };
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
