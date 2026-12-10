import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { Header } from "@/components/app-shell/header";
import { Sidebar } from "@/components/app-shell/sidebar";
import { ConnectingShell } from "@/components/connecting-shell";
import type { Bootstrap } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";

// The session decides what renders, so this layout is never prerendered.
export const instant = false;

export default async function AppLayout({ children }: { children: React.ReactNode }) {
  const path = (await headers()).get("x-pathname") ?? "/";
  let email: string;

  try {
    const me = await serverApiJson<{ email: string }>("/auth/me");
    await serverApiJson<Bootstrap>("/api/v1/bootstrap");
    email = me.email;
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  return (
    <div className="flex min-h-screen">
      <Sidebar />
      <div className="flex min-w-0 flex-1 flex-col">
        <Header email={email} />
        <main className="mx-auto w-full max-w-[1200px] flex-1 p-4 md:p-6">{children}</main>
      </div>
    </div>
  );
}
