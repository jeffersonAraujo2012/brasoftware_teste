import { z as zod } from "zod";
import { isValidCpf } from "@/shared/utils/cpf";
import { USER_STATUSES, type UserField, type UserInput } from "../user.types";

// Mirrors the API limits so the form can answer before the request; the API stays the source of truth.
export const MAX_FULL_NAME_LENGTH = 150;
export const MAX_EMAIL_LENGTH = 254;

export const FIELD_MESSAGES: Record<UserField, string> = {
  fullName: `Informe o nome completo, com até ${MAX_FULL_NAME_LENGTH} caracteres.`,
  email: "Informe um e-mail válido.",
  cpf: "Informe um CPF válido.",
  status: "Selecione o status.",
};

export type UserFormValues = Record<UserField, string>;
export type UserFieldErrors = Partial<Record<UserField, string>>;

export const userFormSchema = zod.object({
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
}) satisfies zod.ZodType<UserInput>;

export type UserFormResult =
  | { success: true; data: UserInput }
  | { success: false; fieldErrors: UserFieldErrors };

export function readUserForm(formData: FormData): UserFormValues {
  const text = (name: UserField) => String(formData.get(name) ?? "").trim();
  return { fullName: text("fullName"), email: text("email"), cpf: text("cpf"), status: text("status") };
}

// Runs the schema and keeps only the first message of each field, which is what the form shows.
export function parseUserForm(values: UserFormValues): UserFormResult {
  const result = userFormSchema.safeParse(values);
  if (result.success) {
    return { success: true, data: result.data };
  }

  const fieldErrors: UserFieldErrors = {};
  for (const [field, messages] of Object.entries(zod.flattenError(result.error).fieldErrors)) {
    fieldErrors[field as UserField] = (messages as string[])[0];
  }

  return { success: false, fieldErrors };
}
