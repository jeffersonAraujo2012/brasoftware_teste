import Link from "next/link";
import type { ReactNode } from "react";
import { buttonStyles } from "@/shared/components/button-styles";
import { PageHeader } from "@/shared/components/page-header";
import { formatCpf } from "@/shared/utils/cpf";
import { formatDateTime } from "@/shared/utils/format-date";
import { loadUserOrNotFound } from "../shared/user.api";
import type { User } from "../shared/user.types";
import { UserStatusBadge } from "../shared/user-status-badge";

type UserDetailsSectionProps = {
  params: Promise<{ id: string }>;
  // Extra header actions for the loaded user, such as deleting it. The page decides what they are.
  actions?: (user: User) => ReactNode;
};

export async function UserDetailsSection({ params, actions }: UserDetailsSectionProps) {
  const { id } = await params;
  const user = await loadUserOrNotFound(id);

  return (
    <>
      <PageHeader
        title={user.fullName}
        description={`Usuário #${user.id}`}
        actions={
          <>
            <Link href={`/users/${user.id}/edit`} className={buttonStyles.secondary}>
              Editar
            </Link>
            {actions?.(user)}
          </>
        }
      />
      <dl className="grid gap-x-6 gap-y-4 rounded-lg border border-slate-200 bg-white p-6 sm:grid-cols-2">
        <Detail label="Nome completo" value={user.fullName} />
        <Detail label="E-mail" value={user.email} />
        <Detail label="CPF" value={formatCpf(user.cpf)} />
        <Detail label="Data de cadastro" value={formatDateTime(user.createdAt)} />
        <div>
          <dt className="text-sm text-slate-500">Status</dt>
          <dd className="mt-1">
            <UserStatusBadge status={user.status} />
          </dd>
        </div>
      </dl>
    </>
  );
}

function Detail({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <dt className="text-sm text-slate-500">{label}</dt>
      <dd className="mt-1 text-slate-900">{value}</dd>
    </div>
  );
}
