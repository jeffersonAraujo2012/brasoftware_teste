import Link from "next/link";
import type { ReactNode } from "react";
import { formatCpf } from "@/shared/utils/cpf";
import { formatDateTime } from "@/shared/utils/format-date";
import type { User } from "../shared/user.types";
import type { ListUsersParams, UserSortField } from "./list-users.types";
import { listHref, toggledDirection } from "./list-params";
import { UserProfileBadge } from "../shared/user-profile-badge";
import { UserStatusBadge } from "../shared/user-status-badge";

const COLUMNS: { field: UserSortField; label: string }[] = [
  { field: "fullName", label: "Nome" },
  { field: "email", label: "E-mail" },
  { field: "cpf", label: "CPF" },
  { field: "createdAt", label: "Cadastro" },
  { field: "status", label: "Status" },
];

type UserTableProps = {
  users: User[];
  params: ListUsersParams;
  // Extra actions for each row, after "Ver", such as editing the user. The page decides what they are.
  rowActions?: (user: User) => ReactNode;
};

export function UserTable({ users, params, rowActions }: UserTableProps) {
  return (
    <div className="relative overflow-x-auto rounded-lg border border-slate-200 bg-white">
      <table className="min-w-full divide-y divide-slate-200 text-sm">
        <thead className="bg-slate-50">
          <tr>
            {COLUMNS.map((column) => (
              <th key={column.field} scope="col" className="px-4 py-3 text-left font-semibold text-slate-700">
                <SortLink params={params} field={column.field} label={column.label} />
              </th>
            ))}
            {/* The API does not sort by profile, so this header is not a link. */}
            <th scope="col" className="px-4 py-3 text-left font-semibold text-slate-700">
              Perfil
            </th>
            <th scope="col" className="px-4 py-3">
              <span className="sr-only">Ações</span>
            </th>
          </tr>
        </thead>
        <tbody className="divide-y divide-slate-100">
          {users.map((user) => (
            <tr key={user.id} className="hover:bg-slate-50">
              <td className="px-4 py-3 font-medium text-slate-900">{user.fullName}</td>
              <td className="px-4 py-3 text-slate-600">{user.email}</td>
              <td className="px-4 py-3 whitespace-nowrap text-slate-600">{formatCpf(user.cpf)}</td>
              <td className="px-4 py-3 whitespace-nowrap text-slate-600">{formatDateTime(user.createdAt)}</td>
              <td className="px-4 py-3">
                <UserStatusBadge status={user.status} />
              </td>
              <td className="px-4 py-3">
                <UserProfileBadge profile={user.profile} />
              </td>
              <td className="px-4 py-3 text-right whitespace-nowrap">
                <Link href={`/users/${user.id}`} className="font-medium text-indigo-600 hover:text-indigo-500">
                  Ver
                </Link>
                {rowActions && <span className="ml-4">{rowActions(user)}</span>}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function SortLink({ params, field, label }: { params: ListUsersParams; field: UserSortField; label: string }) {
  const isActive = params.sortBy === field;
  const arrow = isActive ? (params.sortDirection === "asc" ? "↑" : "↓") : "";
  const href = listHref(params, { sortBy: field, sortDirection: toggledDirection(params, field), page: 1 });

  return (
    <Link href={href} className="inline-flex items-center gap-1 hover:text-indigo-600" aria-label={`Ordenar por ${label}`}>
      {label}
      <span aria-hidden="true" className="w-3">
        {arrow}
      </span>
    </Link>
  );
}
