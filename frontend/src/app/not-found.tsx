import Link from "next/link";
import { buttonStyles } from "@/shared/components/button-styles";

export default function NotFound() {
  return (
    <div className="rounded-lg border border-slate-200 bg-white p-10 text-center">
      <h1 className="text-xl font-semibold">Página não encontrada</h1>
      <p className="mt-2 text-slate-600">O endereço não existe ou o usuário foi excluído.</p>
      <Link href="/users" className={`${buttonStyles.secondary} mt-6`}>
        Voltar para a lista
      </Link>
    </div>
  );
}
