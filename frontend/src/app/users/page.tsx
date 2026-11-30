import { Suspense } from "react";
import {
  assignableProfiles,
  canEditUser,
  canManageUsers,
  CreateUserDialog,
  EditUserDialog,
  UserListSection,
  UserListSkeleton,
} from "@/features/users";
import type { Profile } from "@/shared/auth/profiles";
import { requireCurrentUser } from "@/shared/auth/session";
import { PageHeader } from "@/shared/components/page-header";

const DESCRIPTIONS: Record<Profile, string> = {
  master: "Consulte, cadastre, edite e exclua usuários.",
  manager: "Consulte, cadastre e edite usuários. Masters só podem ser alterados por outro master.",
  buyer: "Consulte os usuários.",
  seller: "Consulte os usuários.",
};

export default function UsersPage({ searchParams }: PageProps<"/users">) {
  return (
    <Suspense fallback={<UserListSkeleton />}>
      <UsersScreen searchParams={searchParams} />
    </Suspense>
  );
}

// The actions on screen depend on the profile of the signed-in person, read from the session at request time.
async function UsersScreen({ searchParams }: Pick<PageProps<"/users">, "searchParams">) {
  const viewer = await requireCurrentUser();
  const profiles = assignableProfiles(viewer);
  const canManage = canManageUsers(viewer);

  return (
    <>
      <PageHeader
        title="Usuários"
        description={DESCRIPTIONS[viewer.profile ?? "seller"]}
        actions={canManage ? <CreateUserDialog profiles={profiles} /> : undefined}
      />
      <UserListSection
        searchParams={searchParams}
        emptyAction={
          canManage ? (
            <CreateUserDialog profiles={profiles} triggerLabel="Cadastrar o primeiro usuário" triggerStyle="link" />
          ) : undefined
        }
        rowActions={(user) => (canEditUser(viewer, user) ? <EditUserDialog user={user} profiles={profiles} /> : null)}
      />
    </>
  );
}
