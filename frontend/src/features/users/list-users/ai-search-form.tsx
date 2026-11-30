"use client";

import { useRouter } from "next/navigation";
import { useTransition, type FormEvent } from "react";
import { buttonStyles } from "@/shared/components/button-styles";
import { MAX_AI_TEXT_LENGTH, type ListUsersParams } from "./list-users.types";
import { listHref, withFilter } from "./list-params";

type AiSearchFormProps = {
  params: ListUsersParams;
};

// Sends the question to the list in aiText. The API asks the AI for a filter and returns it with the users,
// so the filters form and the chips show what was understood.
export function AiSearchForm({ params }: AiSearchFormProps) {
  const router = useRouter();
  const [isPending, startTransition] = useTransition();

  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const aiText = String(new FormData(event.currentTarget).get("aiText") ?? "").trim();
    // A new question starts from the first page and replaces any filter in use.
    const href = listHref(withFilter(params, {}), { page: 1, aiText: aiText || undefined });
    startTransition(() => router.push(href));
  }

  return (
    <form onSubmit={search} data-pending={isPending || undefined} className="flex flex-col gap-2 sm:flex-row" role="search">
      <label htmlFor="ai-text" className="sr-only">
        Pergunta para a busca com IA
      </label>
      <input
        id="ai-text"
        name="aiText"
        type="search"
        defaultValue={params.aiText ?? ""}
        maxLength={MAX_AI_TEXT_LENGTH}
        placeholder="Pergunte com suas palavras, como “usuários inativos cadastrados em outubro”"
        className="block w-full rounded-md border border-slate-300 bg-white px-3 py-2 text-sm text-slate-900 shadow-sm focus:border-indigo-500 focus:ring-1 focus:ring-indigo-500 focus:outline-none"
      />
      <button type="submit" disabled={isPending} className={`${buttonStyles.primary} shrink-0`}>
        {isPending ? "Interpretando…" : "Buscar com IA"}
      </button>
    </form>
  );
}
