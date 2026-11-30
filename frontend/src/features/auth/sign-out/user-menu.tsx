import { PROFILE_LABELS } from "@/shared/auth/profiles";
import { getCurrentUser } from "@/shared/auth/session";

// Who is signed in, with the profile that decides what they can do, and the way out.
export async function UserMenu() {
  const user = await getCurrentUser();
  if (!user) {
    return null;
  }

  return (
    <div className="flex items-center gap-4">
      <div className="text-right text-sm leading-tight">
        <p className="font-medium text-slate-900">{user.name || user.email}</p>
        <p className="text-slate-500">{user.profile ? PROFILE_LABELS[user.profile] : "Sem perfil"}</p>
      </div>
      <form action="/auth/logout" method="post">
        <button type="submit" className="text-sm font-medium text-slate-600 hover:text-slate-900">
          Sair
        </button>
      </form>
    </div>
  );
}
