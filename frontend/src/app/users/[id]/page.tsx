import { Suspense } from "react";
import { UserDetailsSection } from "@/features/users";

export default function UserPage({ params }: PageProps<"/users/[id]">) {
  return (
    <Suspense fallback={<p className="text-slate-500">Carregando usuário...</p>}>
      <UserDetailsSection params={params} />
    </Suspense>
  );
}
