import Link from "next/link";
import { listUsers } from "../api/users-api";
import { DEFAULT_LIST_PARAMS, listHref, parseListParams } from "../utils/list-params";
import { CreateUserDialog } from "./create-user-dialog";
import { UserPagination } from "./user-pagination";
import { UserTable } from "./user-table";

type UserListSectionProps = {
  searchParams: Promise<Record<string, string | string[] | undefined>>;
};

// Reads the query string and the API at request time, so the page renders it inside <Suspense>.
export async function UserListSection({ searchParams }: UserListSectionProps) {
  const params = parseListParams(await searchParams);
  const page = await listUsers(params);

  if (page.totalItems === 0) {
    return (
      <div className="rounded-lg border border-dashed border-slate-300 bg-white p-10 text-center">
        <p className="text-slate-600">Nenhum usuário cadastrado ainda.</p>
        <div className="mt-2">
          <CreateUserDialog triggerLabel="Cadastrar o primeiro usuário" triggerStyle="link" />
        </div>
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
      <UserTable users={page.items} params={params} />
      <UserPagination page={page} params={params} />
    </>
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
