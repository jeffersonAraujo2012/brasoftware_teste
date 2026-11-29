import Link from "next/link";
import { buttonStyles } from "@/shared/components/button-styles";
import type { ListUsersParams, UserPage } from "../types/user";
import { listHref } from "../utils/list-params";

type UserPaginationProps = {
  page: UserPage;
  params: ListUsersParams;
};

export function UserPagination({ page, params }: UserPaginationProps) {
  const hasPrevious = page.page > 1;
  const hasNext = page.page < page.totalPages;

  return (
    <nav aria-label="Paginação" className="mt-4 flex items-center justify-between text-sm text-slate-600">
      <p>
        Página {page.page} de {page.totalPages} · {page.totalItems} usuário(s)
      </p>
      <div className="flex gap-2">
        <PageLink enabled={hasPrevious} href={listHref(params, { page: page.page - 1 })} label="Anterior" />
        <PageLink enabled={hasNext} href={listHref(params, { page: page.page + 1 })} label="Próxima" />
      </div>
    </nav>
  );
}

function PageLink({ enabled, href, label }: { enabled: boolean; href: string; label: string }) {
  if (!enabled) {
    return (
      <span aria-disabled="true" className={`${buttonStyles.secondary} pointer-events-none opacity-50`}>
        {label}
      </span>
    );
  }

  return (
    <Link href={href} className={buttonStyles.secondary}>
      {label}
    </Link>
  );
}
