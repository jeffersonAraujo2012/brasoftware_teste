import Link from "next/link";
import { formatDay } from "@/shared/utils/format-date";
import { STATUS_LABELS } from "../shared/status-labels";
import { USER_FILTER_FIELDS, type ListUsersParams, type UserFilterField } from "./list-users.types";
import { hasFilter, listHref } from "./list-params";

type AppliedFiltersProps = {
  // The filter in use, already without the AI question.
  params: ListUsersParams;
  // The question that produced the filter, when the list came from an AI search.
  aiText?: string;
};

const LABELS: Record<UserFilterField, string> = {
  name: "Nome contém",
  email: "E-mail contém",
  status: "Status",
  createdFrom: "Cadastrado de",
  createdTo: "Cadastrado até",
};

// One chip per filter in use. Removing a chip lists again without it, without asking the AI again.
export function AppliedFilters({ params, aiText }: AppliedFiltersProps) {
  if (!hasFilter(params)) {
    return aiText ? (
      <p className="text-sm text-slate-600">
        A IA entendeu <q>{aiText}</q> como uma busca por todos os usuários.
      </p>
    ) : null;
  }

  return (
    <div className="flex flex-wrap items-center gap-2 text-sm">
      <span className="text-slate-600">{aiText ? <>A IA entendeu <q>{aiText}</q> como:</> : "Filtros aplicados:"}</span>
      <ul className="flex flex-wrap gap-2">
        {USER_FILTER_FIELDS.map((field) => {
          const value = params[field];
          if (!value) {
            return null;
          }

          const label = LABELS[field];
          return (
            <li key={field} className="inline-flex items-center gap-1 rounded-full bg-indigo-50 py-0.5 pr-1 pl-3 text-indigo-800 ring-1 ring-indigo-600/20 ring-inset">
              <span>
                {label}: <strong className="font-medium">{displayValue(field, value)}</strong>
              </span>
              <Link
                href={listHref(params, { [field]: undefined, page: 1 })}
                aria-label={`Remover o filtro ${label}`}
                className="rounded-full px-1.5 text-indigo-500 hover:bg-indigo-100 hover:text-indigo-700"
              >
                ×
              </Link>
            </li>
          );
        })}
      </ul>
    </div>
  );
}

function displayValue(field: UserFilterField, value: string): string {
  switch (field) {
    case "status":
      return STATUS_LABELS[value as keyof typeof STATUS_LABELS];
    case "createdFrom":
    case "createdTo":
      return formatDay(value);
    default:
      return value;
  }
}
