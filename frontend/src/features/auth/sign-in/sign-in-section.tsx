import { redirect } from "next/navigation";
import { buttonStyles } from "@/shared/components/button-styles";
import { getCurrentUser } from "@/shared/auth/session";

type SignInSectionProps = {
  searchParams: Promise<Record<string, string | string[] | undefined>>;
};

const MESSAGES: Record<string, { tone: "info" | "error"; text: string }> = {
  expired: { tone: "info", text: "Sua sessão terminou. Entre de novo para continuar." },
  error: { tone: "error", text: "Não foi possível concluir o login. Tente de novo." },
};

// Landing page of the login: the e-mail and password are typed on the Keycloak page, never on this interface.
export async function SignInSection({ searchParams }: SignInSectionProps) {
  if (await getCurrentUser()) {
    redirect("/users");
  }

  const params = await searchParams;
  const returnTo = typeof params.returnTo === "string" ? params.returnTo : "/users";
  const message = params.error ? MESSAGES.error : params.expired ? MESSAGES.expired : undefined;

  return (
    <div className="mx-auto mt-10 max-w-md rounded-xl border border-slate-200 bg-white p-8 text-center shadow-sm">
      <div className="mx-auto h-10 w-10 rounded-xl bg-gradient-to-br from-indigo-600 to-violet-600 shadow-md shadow-indigo-500/30" />
      <h1 className="mt-4 text-2xl font-semibold text-slate-900">Gestão de Usuários</h1>
      <p className="mt-2 text-sm text-slate-600">Entre com o seu e-mail e senha para acessar o sistema.</p>

      {message && (
        <p
          role={message.tone === "error" ? "alert" : "status"}
          className={`mt-6 rounded-md px-4 py-3 text-sm ${message.tone === "error" ? "bg-red-50 text-red-700" : "bg-indigo-50 text-indigo-700"}`}
        >
          {message.text}
        </p>
      )}

      <a href={`/auth/login?returnTo=${encodeURIComponent(returnTo)}`} className={`${buttonStyles.primary} mt-6 w-full`}>
        Entrar
      </a>
      <p className="mt-4 text-xs text-slate-500">
        No primeiro acesso, você vai criar uma nova senha no lugar da senha temporária.
      </p>
    </div>
  );
}
