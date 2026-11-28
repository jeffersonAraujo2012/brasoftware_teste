import { USER_STATUSES, type UserField, type UserInput, type UserStatus } from "../types/user";
import { isValidCpf } from "../utils/cpf";

// Mirrors the API limits so the form can answer before the request; the API stays the source of truth.
export const MAX_FULL_NAME_LENGTH = 150;
export const MAX_EMAIL_LENGTH = 254;

export type UserFormValues = Record<UserField, string>;
export type UserFieldErrors = Partial<Record<UserField, string>>;

export const FIELD_MESSAGES: Record<UserField, string> = {
  fullName: `Informe o nome completo, com até ${MAX_FULL_NAME_LENGTH} caracteres.`,
  email: "Informe um e-mail válido.",
  cpf: "Informe um CPF válido.",
  status: "Selecione o status.",
};

export function readUserForm(formData: FormData): UserFormValues {
  const text = (name: UserField) => String(formData.get(name) ?? "").trim();
  return { fullName: text("fullName"), email: text("email"), cpf: text("cpf"), status: text("status") };
}

export function validateUserForm(values: UserFormValues): UserFieldErrors {
  const errors: UserFieldErrors = {};

  if (values.fullName.length === 0 || values.fullName.length > MAX_FULL_NAME_LENGTH) {
    errors.fullName = FIELD_MESSAGES.fullName;
  }

  if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(values.email) || values.email.length > MAX_EMAIL_LENGTH) {
    errors.email = FIELD_MESSAGES.email;
  }

  if (!isValidCpf(values.cpf)) {
    errors.cpf = FIELD_MESSAGES.cpf;
  }

  if (!isUserStatus(values.status)) {
    errors.status = FIELD_MESSAGES.status;
  }

  return errors;
}

export function toUserInput(values: UserFormValues): UserInput {
  return {
    fullName: values.fullName,
    email: values.email,
    cpf: values.cpf,
    status: values.status as UserStatus,
  };
}

function isUserStatus(value: string): value is UserStatus {
  return (USER_STATUSES as readonly string[]).includes(value);
}
