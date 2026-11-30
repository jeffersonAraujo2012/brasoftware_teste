"use client";

import { useRouter } from "next/navigation";
import { useState, useTransition, type FormEvent, type ReactNode } from "react";
import { buttonStyles } from "@/shared/components/button-styles";
import { STATUS_LABELS } from "../shared/status-labels";
import { USER_STATUSES, type UserStatus } from "../shared/user.types";
import { MAX_FILTER_TEXT_LENGTH, type ListUsersParams, type UserFilter } from "./list-users.types";
import { listHref, withFilter } from "./list-params";

type UserFiltersFormProps = {
  params: ListUsersParams;
};

const inputClass =
  "block w-full rounded-md border border-slate-300 bg-white px-3 py-2 text-sm text-slate-900 shadow-sm " +
  "focus:border-indigo-500 focus:ring-1 focus:ring-indigo-500 focus:outline-none";

// Filters typed one by one. It starts with the filter in use, including one understood by the AI, so the
// person can adjust what the AI understood. Submitting sends only these filters: the AI is not asked again.
export function UserFiltersForm({ params }: UserFiltersFormProps) {
  const router = useRouter();
  const [isPending, startTransition] = useTransition();
  const [dateError, setDateError] = useState<string>();

  function apply(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const filter = readFilter(new FormData(event.currentTarget));
    if (filter.createdFrom && filter.createdTo && filter.createdTo < filter.createdFrom) {
      setDateError("A data final não pode ser anterior à inicial.");
      return;
    }

    setDateError(undefined);
    startTransition(() => router.push(listHref(withFilter(params, filter), { page: 1 })));
  }

  function clear() {
    setDateError(undefined);
    startTransition(() => router.push(listHref(withFilter(params, {}), { page: 1 })));
  }

  return (
    <form onSubmit={apply} data-pending={isPending || undefined} aria-label="Filtros" className="grid gap-3 sm:grid-cols-2 lg:grid-cols-6">
      <Field id="filter-name" label="Nome contém" className="lg:col-span-2">
        <input id="filter-name" name="name" defaultValue={params.name ?? ""} maxLength={MAX_FILTER_TEXT_LENGTH} className={inputClass} />
      </Field>
      <Field id="filter-email" label="E-mail contém" className="lg:col-span-2">
        <input
          id="filter-email"
          name="email"
          defaultValue={params.email ?? ""}
          maxLength={MAX_FILTER_TEXT_LENGTH}
          placeholder="nome@ ou @dominio.com"
          className={inputClass}
        />
      </Field>
      <Field id="filter-status" label="Status" className="lg:col-span-2">
        <select id="filter-status" name="status" defaultValue={params.status ?? ""} className={inputClass}>
          <option value="">Todos</option>
          {USER_STATUSES.map((status) => (
            <option key={status} value={status}>
              {STATUS_LABELS[status]}
            </option>
          ))}
        </select>
      </Field>
      <Field id="filter-created-from" label="Cadastrado de" className="lg:col-span-2">
        <input id="filter-created-from" name="createdFrom" type="date" defaultValue={params.createdFrom ?? ""} className={inputClass} />
      </Field>
      <Field id="filter-created-to" label="Cadastrado até" className="lg:col-span-2" error={dateError}>
        <input
          id="filter-created-to"
          name="createdTo"
          type="date"
          defaultValue={params.createdTo ?? ""}
          aria-invalid={dateError ? true : undefined}
          aria-describedby={dateError ? "filter-created-to-error" : undefined}
          className={inputClass}
        />
      </Field>
      <div className="flex items-end gap-2 lg:col-span-2">
        <button type="submit" disabled={isPending} className={buttonStyles.primary}>
          {isPending ? "Filtrando…" : "Filtrar"}
        </button>
        <button type="button" onClick={clear} disabled={isPending} className={buttonStyles.secondary}>
          Limpar
        </button>
      </div>
    </form>
  );
}

function Field({ id, label, className, error, children }: { id: string; label: string; className?: string; error?: string; children: ReactNode }) {
  return (
    <div className={className}>
      <label htmlFor={id} className="block text-sm font-medium text-slate-700">
        {label}
      </label>
      <div className="mt-1">{children}</div>
      {error && (
        <p id={`${id}-error`} className="mt-1 text-sm text-red-600">
          {error}
        </p>
      )}
    </div>
  );
}

function readFilter(formData: FormData): UserFilter {
  const value = (name: string) => String(formData.get(name) ?? "").trim() || undefined;
  return {
    name: value("name"),
    email: value("email"),
    status: value("status") as UserStatus | undefined,
    createdFrom: value("createdFrom"),
    createdTo: value("createdTo"),
  };
}
