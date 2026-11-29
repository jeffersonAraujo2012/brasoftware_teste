"use client";

import Link from "next/link";
import { useActionState, useEffect, useId } from "react";
import { buttonStyles } from "@/shared/components/button-styles";
import { CpfInput } from "@/shared/components/cpf-input";
import type { UserFormState } from "./user-form.state";
import { USER_STATUSES, type UserField } from "../user.types";
import { STATUS_LABELS } from "../status-labels";
import { MAX_EMAIL_LENGTH, MAX_FULL_NAME_LENGTH } from "./user-form.schema";

// A page form cancels by navigating; a dialog form cancels by closing itself.
type CancelBehavior = { href: string } | { onCancel: () => void };

type UserFormProps = {
  action: (state: UserFormState, formData: FormData) => Promise<UserFormState>;
  initialState: UserFormState;
  submitLabel: string;
  cancel: CancelBehavior;
  onSaved?: (userId: number) => void;
  framed?: boolean;
  autoFocus?: boolean;
};

export function UserForm({
  action,
  initialState,
  submitLabel,
  cancel,
  onSaved,
  framed = true,
  autoFocus = false,
}: UserFormProps) {
  const [state, formAction, pending] = useActionState(action, initialState);
  const { values, fieldErrors, formError, savedUserId } = state;
  // Prefix for element ids, unique per form instance: a page can render the form more than once.
  const formId = useId();
  const fieldId = (name: UserField) => `${formId}-${name}`;

  useEffect(() => {
    if (savedUserId !== undefined) {
      onSaved?.(savedUserId);
    }
  }, [savedUserId, onSaved]);

  return (
    <form
      action={formAction}
      noValidate
      className={`space-y-5 ${framed ? "rounded-lg border border-slate-200 bg-white p-6" : ""}`}
    >
      {formError && (
        <p role="alert" className="rounded-md bg-red-50 px-4 py-3 text-sm text-red-700">
          {formError}
        </p>
      )}

      <Field label="Nome completo" id={fieldId("fullName")} error={fieldErrors.fullName}>
        <input
          id={fieldId("fullName")}
          name="fullName"
          defaultValue={values.fullName}
          required
          maxLength={MAX_FULL_NAME_LENGTH}
          autoComplete="name"
          autoFocus={autoFocus}
          {...describedBy(fieldId("fullName"), fieldErrors.fullName)}
          className={inputClass(fieldErrors.fullName)}
        />
      </Field>

      <Field label="E-mail" id={fieldId("email")} error={fieldErrors.email}>
        <input
          id={fieldId("email")}
          name="email"
          type="email"
          defaultValue={values.email}
          required
          maxLength={MAX_EMAIL_LENGTH}
          autoComplete="email"
          {...describedBy(fieldId("email"), fieldErrors.email)}
          className={inputClass(fieldErrors.email)}
        />
      </Field>

      <Field label="CPF" id={fieldId("cpf")} error={fieldErrors.cpf} hint="Digite só os números; a pontuação é preenchida sozinha.">
        <CpfInput
          id={fieldId("cpf")}
          name="cpf"
          defaultValue={values.cpf}
          required
          placeholder="000.000.000-00"
          {...describedBy(fieldId("cpf"), fieldErrors.cpf)}
          className={inputClass(fieldErrors.cpf)}
        />
      </Field>

      <Field label="Status" id={fieldId("status")} error={fieldErrors.status}>
        {/* After each submit React resets the form, and a <select> resets to the option of its first render.
            The key remounts it whenever the submitted status changes, so a rejected submit keeps the choice. */}
        <select
          key={values.status}
          id={fieldId("status")}
          name="status"
          defaultValue={values.status}
          {...describedBy(fieldId("status"), fieldErrors.status)}
          className={inputClass(fieldErrors.status)}
        >
          {USER_STATUSES.map((status) => (
            <option key={status} value={status}>
              {STATUS_LABELS[status]}
            </option>
          ))}
        </select>
      </Field>

      <div className="flex justify-end gap-2 pt-2">
        {"href" in cancel ? (
          <Link href={cancel.href} className={buttonStyles.secondary}>
            Cancelar
          </Link>
        ) : (
          <button type="button" onClick={cancel.onCancel} className={buttonStyles.secondary}>
            Cancelar
          </button>
        )}
        <button type="submit" disabled={pending} className={buttonStyles.primary}>
          {pending ? "Salvando..." : submitLabel}
        </button>
      </div>
    </form>
  );
}

type FieldProps = {
  label: string;
  id: string;
  error?: string;
  hint?: string;
  children: React.ReactNode;
};

function Field({ label, id, error, hint, children }: FieldProps) {
  return (
    <div>
      <label htmlFor={id} className="block text-sm font-medium text-slate-700">
        {label}
      </label>
      <div className="mt-1">{children}</div>
      {hint && !error && <p className="mt-1 text-xs text-slate-500">{hint}</p>}
      {error && (
        <p id={`${id}-error`} className="mt-1 text-sm text-red-600">
          {error}
        </p>
      )}
    </div>
  );
}

function describedBy(id: string, error?: string) {
  return error ? { "aria-invalid": true, "aria-describedby": `${id}-error` } : {};
}

function inputClass(error?: string) {
  const border = error ? "border-red-400 focus:border-red-500 focus:ring-red-500" : "border-slate-300 focus:border-indigo-500 focus:ring-indigo-500";
  return `block w-full rounded-md border bg-white px-3 py-2 text-sm text-slate-900 shadow-sm focus:ring-1 focus:outline-none ${border}`;
}
