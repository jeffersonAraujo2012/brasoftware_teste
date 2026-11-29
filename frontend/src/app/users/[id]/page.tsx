import { Suspense } from "react";
import { DeleteUserButton, EditUserDialog, UserDetailsSection } from "@/features/users";

export default function UserPage({ params }: PageProps<"/users/[id]">) {
  return (
    <Suspense fallback={<p className="text-slate-500">Carregando usuário...</p>}>
      <UserDetailsSection
        params={params}
        actions={(user) => (
          <>
            <EditUserDialog user={user} triggerStyle="button" />
            <DeleteUserButton userId={user.id} userName={user.fullName} />
          </>
        )}
      />
    </Suspense>
  );
}
