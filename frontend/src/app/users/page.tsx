import { Suspense } from "react";
import { CreateUserDialog, EditUserDialog, UserListSection, UserListSkeleton } from "@/features/users";
import { PageHeader } from "@/shared/components/page-header";

export default function UsersPage({ searchParams }: PageProps<"/users">) {
  return (
    <>
      <PageHeader
        title="Usuários"
        description="Consulte, cadastre, edite e exclua usuários."
        actions={<CreateUserDialog />}
      />
      <Suspense fallback={<UserListSkeleton />}>
        <UserListSection
          searchParams={searchParams}
          emptyAction={<CreateUserDialog triggerLabel="Cadastrar o primeiro usuário" triggerStyle="link" />}
          rowActions={(user) => <EditUserDialog user={user} />}
        />
      </Suspense>
    </>
  );
}
