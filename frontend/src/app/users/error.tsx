"use client"; // Error boundaries must be Client Components.

import Link from "next/link";
import { useEffect } from "react";
import { buttonStyles } from "@/shared/components/button-styles";

export default function UsersErrorPage({ error, retry }: { error: unknown; retry: () => void }) {
  useEffect(() => {
    console.error(error);
  }, [error]);

  return (
    <div role="alert" className="rounded-lg border border-red-200 bg-white p-10 text-center">
      <h1 className="text-xl font-semibold">Não foi possível falar com a API</h1>
      <p className="mt-2 text-slate-600">Verifique se a API está em execução e tente novamente.</p>
      <div className="mt-6 flex justify-center gap-2">
        <button type="button" onClick={() => retry()} className={buttonStyles.primary}>
          Tentar novamente
        </button>
        <Link href="/users" className={buttonStyles.secondary}>
          Voltar para a lista
        </Link>
      </div>
    </div>
  );
}
