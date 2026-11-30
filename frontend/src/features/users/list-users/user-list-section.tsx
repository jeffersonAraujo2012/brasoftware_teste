import Link from "next/link";
import type { ReactNode } from "react";
import { ApiError } from "@/shared/api/problem-details";
import type { User } from "../shared/user.types";
import { AiSearchForm } from "./ai-search-form";
import { AppliedFilters } from "./applied-filters";
import { listUsers } from "./list-users.api";
import { MAX_AI_TEXT_LENGTH, MAX_FILTER_TEXT_LENGTH, type ListUsersParams, type UserPage } from "./list-users.types";
import { DEFAULT_LIST_PARAMS, filterFromApplied, hasFilter, listHref, parseListParams, withFilter } from "./list-params";
import { UserFiltersForm } from "./user-filters-form";
import { UserPagination } from "./user-pagination";
import { UserTable } from "./user-table";

type UserListSectionProps = {
  searchParams: Promise<Record<string, string | string[] | undefined>>;
  // Shown when there are no users yet, e.g. a way to create the first one. The page decides what it is.
  emptyAction?: ReactNode;
  // Extra actions for each row of the table, such as editing the user.
  rowActions?: (user: User) => ReactNode;
};

// Reads the query string and the API at request time, so the page renders it inside <Suspense>.
export async function UserListSection({ searchParams, emptyAction, rowActions }: UserListSectionProps) {
  const params = parseListParams(await searchParams);

  let page: UserPage;
  try {
    page = await listUsers(params);
  } catch (error) {
    const message = error instanceof ApiError ? searchErrorMessage(error) : undefined;
    if (!message) {
      throw error;
    }

    return (
      <SearchLayout aiParams={params} filterParams={params}>
        <p role="alert" className="rounded-lg border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-800">
          {message}
        </p>
      </SearchLayout>
    );
  }

  // Links keep the filter the API applied instead of the question, so paging, sorting and editing the
  // filter never ask the AI again.
  const current = withFilter(params, filterFromApplied(page.filter));

  return (
    <SearchLayout aiParams={params} filterParams={current} aiText={params.aiText}>
      <ListBody page={page} params={current} emptyAction={emptyAction} rowActions={rowActions} />
    </SearchLayout>
  );
}

export function UserListSkeleton() {
  return (
    <div className="animate-pulse rounded-lg border border-slate-200 bg-white p-4" aria-busy="true" aria-label="Carregando usuários">
      {Array.from({ length: 5 }, (_, index) => (
        <div key={index} className="my-3 h-5 rounded bg-slate-100" />
      ))}
    </div>
  );
}

type SearchLayoutProps = {
  aiParams: ListUsersParams;
  filterParams: ListUsersParams;
  aiText?: string;
  children: ReactNode;
};

// The search tools stay above the results. While a search runs, the forms set data-pending and the
// results dim, instead of being replaced by a skeleton.
function SearchLayout({ aiParams, filterParams, aiText, children }: SearchLayoutProps) {
  // Remounting the filters form when the filter changes refreshes its default values.
  const filterKey = listHref(filterParams);

  return (
    <div className="group space-y-4">
      <section aria-label="Busca" className="space-y-4 rounded-lg border border-slate-200 bg-white p-4">
        <div>
          <h2 className="mb-2 text-sm font-semibold text-slate-700">Busca com IA</h2>
          <AiSearchForm key={aiParams.aiText ?? ""} params={aiParams} />
        </div>
        <details open={hasFilter(filterParams)} className="border-t border-slate-100 pt-3">
          <summary className="cursor-pointer text-sm font-semibold text-slate-700">Filtros</summary>
          <div className="mt-3">
            <UserFiltersForm key={filterKey} params={filterParams} />
          </div>
        </details>
      </section>
      <AppliedFilters params={filterParams} aiText={aiText} />
      <div className="transition-opacity group-has-data-pending:opacity-50">{children}</div>
    </div>
  );
}

type ListBodyProps = {
  page: UserPage;
  params: ListUsersParams;
  emptyAction?: ReactNode;
  rowActions?: (user: User) => ReactNode;
};

function ListBody({ page, params, emptyAction, rowActions }: ListBodyProps) {
  if (page.totalItems === 0 && hasFilter(params)) {
    return (
      <div className="rounded-lg border border-dashed border-slate-300 bg-white p-10 text-center">
        <p className="text-slate-600">Nenhum usuário encontrado com esses filtros.</p>
        <Link href={listHref(withFilter(params, {}), { page: 1 })} className="mt-2 inline-block font-medium text-indigo-600 hover:text-indigo-500">
          Limpar os filtros
        </Link>
      </div>
    );
  }

  if (page.totalItems === 0) {
    return (
      <div className="rounded-lg border border-dashed border-slate-300 bg-white p-10 text-center">
        <p className="text-slate-600">Nenhum usuário cadastrado ainda.</p>
        {emptyAction && <div className="mt-2">{emptyAction}</div>}
      </div>
    );
  }

  if (page.items.length === 0) {
    return (
      <div className="rounded-lg border border-slate-200 bg-white p-10 text-center">
        <p className="text-slate-600">Esta página não existe.</p>
        <Link
          href={listHref(params, { page: DEFAULT_LIST_PARAMS.page })}
          className="mt-2 inline-block font-medium text-indigo-600 hover:text-indigo-500"
        >
          Voltar para a primeira página
        </Link>
      </div>
    );
  }

  return (
    <>
      <UserTable users={page.items} params={params} rowActions={rowActions} />
      <UserPagination page={page} params={params} />
    </>
  );
}

// Failures the person can act on become a message next to the search; anything else goes to the error page.
function searchErrorMessage(error: ApiError): string | undefined {
  const problem = error.problem;

  if (error.status === 503) {
    return "A busca com IA está inoperante no momento. Tente novamente mais tarde ou use os filtros.";
  }

  if (error.status === 422) {
    return problem?.reason
      ? `A IA não transformou a pergunta em uma busca: ${problem.reason}`
      : "A IA não entendeu a pergunta como uma busca de usuários. Reformule a pergunta ou use os filtros.";
  }

  if (error.status === 400) {
    const errors = problem?.errors ?? {};
    if (errors.createdTo) return "A data final não pode ser anterior à inicial.";
    if (errors.aiText) return `A pergunta pode ter no máximo ${MAX_AI_TEXT_LENGTH} caracteres.`;
    if (errors.name || errors.email) return `Nome e e-mail podem ter no máximo ${MAX_FILTER_TEXT_LENGTH} caracteres.`;
    return "Os filtros informados são inválidos.";
  }

  return undefined;
}
