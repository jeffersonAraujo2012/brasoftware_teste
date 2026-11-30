import { Suspense } from "react";
import { SignInSection } from "@/features/auth";

export default function LoginPage({ searchParams }: PageProps<"/login">) {
  return (
    <Suspense fallback={null}>
      <SignInSection searchParams={searchParams} />
    </Suspense>
  );
}
