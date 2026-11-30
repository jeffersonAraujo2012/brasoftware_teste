import type { Metadata } from "next";
import Link from "next/link";
import { Suspense } from "react";
import { UserMenu } from "@/features/auth";
import "./globals.css";

export const metadata: Metadata = {
  title: "Gestão de Usuários",
  description: "Cadastro e gerenciamento de usuários",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="pt-BR" className="h-full antialiased">
      <body className="flex min-h-full flex-col bg-slate-50 text-slate-900">
        <header className="border-b border-slate-200 bg-white">
          <div className="mx-auto flex max-w-5xl items-center justify-between px-4 py-4">
            <Link href="/users" className="text-lg font-semibold text-slate-900">
              Gestão de Usuários
            </Link>
            {/* Reads the session cookie, so it renders at request time, inside its own Suspense boundary. */}
            <Suspense fallback={null}>
              <UserMenu />
            </Suspense>
          </div>
        </header>
        <main className="mx-auto w-full max-w-5xl flex-1 px-4 py-8">{children}</main>
      </body>
    </html>
  );
}
