import { z as zod } from "zod";
import { PROFILES } from "@/shared/auth/profiles";
import { isValidCpf } from "@/shared/utils/cpf";
import { USER_STATUSES, type NewUserInput, type UserField, type UserInput } from "../user.types";

// Mirrors the API limits so the form can answer before the request; the API stays the source of truth.
export const MAX_FULL_NAME_LENGTH = 150;
export const MAX_EMAIL_LENGTH = 254;
export const MIN_PASSWORD_LENGTH = 8;
export const MAX_PASSWORD_LENGTH = 128;

export const FIELD_MESSAGES: Record<UserField, string> = {
  fullName: `Informe o nome completo, com até ${MAX_FULL_NAME_LENGTH} caracteres.`,
  email: "Informe um e-mail válido.",
  cpf: "Informe um CPF válido.",
  status: "Selecione o status.",
  profile: "Selecione o perfil.",
  temporaryPassword: `Informe uma senha de ${MIN_PASSWORD_LENGTH} a ${MAX_PASSWORD_LENGTH} caracteres, diferente do e-mail.`,
};

export type UserFormValues = Record<UserField, string>;
export type UserFieldErrors = Partial<Record<UserField, string>>;

const userFields = {
  fullName: zod
    .string()
    .min(1, FIELD_MESSAGES.fullName)
    .max(MAX_FULL_NAME_LENGTH, FIELD_MESSAGES.fullName),
  // The HTML5 rule is permissive on purpose: the form must not reject an address the API accepts.
  email: zod
    .string()
    .max(MAX_EMAIL_LENGTH, FIELD_MESSAGES.email)
    .pipe(zod.email({ pattern: zod.regexes.html5Email, error: FIELD_MESSAGES.email })),
  cpf: zod.string().refine(isValidCpf, FIELD_MESSAGES.cpf),
  status: zod.enum(USER_STATUSES, { error: FIELD_MESSAGES.status }),
  profile: zod.enum(PROFILES, { error: FIELD_MESSAGES.profile }),
};

export const userFormSchema = zod.object(userFields) satisfies zod.ZodType<UserInput>;

// Same rules as the realm password policy: length(8) and notUsername (the e-mail is the username).
export const newUserFormSchema = zod
  .object({
    ...userFields,
    temporaryPassword: zod
      .string()
      .min(MIN_PASSWORD_LENGTH, FIELD_MESSAGES.temporaryPassword)
      .max(MAX_PASSWORD_LENGTH, FIELD_MESSAGES.temporaryPassword),
  })
  .refine((user) => user.temporaryPassword.toLowerCase() !== user.email.toLowerCase(), {
    path: ["temporaryPassword"],
    error: FIELD_MESSAGES.temporaryPassword,
  }) satisfies zod.ZodType<NewUserInput>;

export type UserFormResult<T> = { success: true; data: T } | { success: false; fieldErrors: UserFieldErrors };

export function readUserForm(formData: FormData): UserFormValues {
  const text = (name: UserField) => String(formData.get(name) ?? "").trim();
  return {
    fullName: text("fullName"),
    email: text("email"),
    cpf: text("cpf"),
    status: text("status"),
    profile: text("profile"),
    // Not trimmed: spaces may be part of a password.
    temporaryPassword: String(formData.get("temporaryPassword") ?? ""),
  };
}

// The password is never sent back to the browser in the form state.
export function withoutPassword(values: UserFormValues): UserFormValues {
  return { ...values, temporaryPassword: "" };
}

export function parseUserForm(values: UserFormValues): UserFormResult<UserInput> {
  return toResult(userFormSchema.safeParse(values));
}

export function parseNewUserForm(values: UserFormValues): UserFormResult<NewUserInput> {
  return toResult(newUserFormSchema.safeParse(values));
}

// Keeps only the first message of each field, which is what the form shows.
function toResult<T>(result: zod.ZodSafeParseResult<T>): UserFormResult<T> {
  if (result.success) {
    return { success: true, data: result.data };
  }

  const fieldErrors: UserFieldErrors = {};
  for (const [field, messages] of Object.entries(zod.flattenError(result.error).fieldErrors)) {
    fieldErrors[field as UserField] = (messages as string[])[0];
  }

  return { success: false, fieldErrors };
}
