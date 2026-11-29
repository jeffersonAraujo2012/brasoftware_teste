import { Suspense } from "react";
import { UserEditSection } from "@/features/users";

export default function EditUserPage({ params }: PageProps<"/users/[id]/edit">) {
  return (
    <Suspense fallback={<p className="text-slate-500">Carregando usuário...</p>}>
      <UserEditSection params={params} />
    </Suspense>
  );
}
