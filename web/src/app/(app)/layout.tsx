import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { Header } from "@/components/app-shell/header";
import { Sidebar } from "@/components/app-shell/sidebar";
import { TabletRail } from "@/components/app-shell/tablet-rail";
import { ConnectingShell } from "@/components/connecting-shell";
import type { Bootstrap } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { openInterviewStatuses, type InterviewHistoryItem } from "@/lib/interviews/types";

// The session decides what renders, so this layout is never prerendered.

export default async function AppLayout({ children }: { children: React.ReactNode }) {
  const path = (await headers()).get("x-pathname") ?? "/";
  let email: string;
  let openInterviewId: string | null = null;

  try {
    const [me, , interviews] = await Promise.all([
      serverApiJson<{ email: string }>("/auth/me"),
      serverApiJson<Bootstrap>("/api/v1/bootstrap"),
      // A failed list still renders the shell; the nav falls back to the New Interview route.
      serverApiJson<InterviewHistoryItem[]>("/api/v1/interviews").catch(() => []),
    ]);
    email = me.email;
    openInterviewId =
      interviews.find((interview) => openInterviewStatuses.includes(interview.status))?.id ?? null;
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  return (
    <div className="flex min-h-screen">
      <a
        href="#main-content"
        className="sr-only z-50 rounded-control bg-primary px-4 py-2 text-sm font-medium text-primary-foreground focus:not-sr-only focus:fixed focus:top-3 focus:left-1/2 focus:inline-flex focus:min-h-11 focus:-translate-x-1/2 focus:items-center focus:px-4 focus:py-2 focus:shadow-lg focus:ring-2 focus:ring-[var(--color-focus-ring)] focus:ring-offset-2 focus:ring-offset-background"
      >
        Skip to content
      </a>
      <TabletRail openInterviewId={openInterviewId} />
      <Sidebar openInterviewId={openInterviewId} />
      <div className="flex min-w-0 flex-1 flex-col">
        <Header email={email} openInterviewId={openInterviewId} />
        <main
          id="main-content"
          className="rise-in relative mx-auto w-full max-w-[1200px] flex-1 px-4 py-6 before:pointer-events-none before:absolute before:inset-x-0 before:top-0 before:-z-10 before:h-72 before:bg-[radial-gradient(70%_100%_at_50%_0%,color-mix(in_srgb,var(--palette-mint-400)_7%,transparent),transparent_70%)] md:px-6 md:py-8"
        >
          {children}
        </main>
      </div>
    </div>
  );
}
