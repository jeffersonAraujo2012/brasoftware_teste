import { Suspense } from "react";
import { assignableProfiles, canDeleteUser, canEditUser, DeleteUserButton, EditUserDialog, UserDetailsSection } from "@/features/users";
import { requireCurrentUser } from "@/shared/auth/session";

export default function UserPage({ params }: PageProps<"/users/[id]">) {
  return (
    <Suspense fallback={<p className="text-slate-500">Carregando usuário...</p>}>
      <UserScreen params={params} />
    </Suspense>
  );
}

// Edit and delete appear only for the profiles that may use them; the API checks them again on submit.
async function UserScreen({ params }: Pick<PageProps<"/users/[id]">, "params">) {
  const viewer = await requireCurrentUser();
  const profiles = assignableProfiles(viewer);

  return (
    <UserDetailsSection
      params={params}
      actions={(user) => (
        <>
          {canEditUser(viewer, user) && <EditUserDialog user={user} profiles={profiles} triggerStyle="button" />}
          {canDeleteUser(viewer, user) && <DeleteUserButton userId={user.id} userName={user.fullName} />}
        </>
      )}
    />
  );
}
