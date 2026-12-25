import { cookies, headers } from "next/headers";
import { redirect } from "next/navigation";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import { Header } from "@/components/app-shell/header";
import { codingLabOptional } from "@/components/app-shell/nav";
import { Sidebar } from "@/components/app-shell/sidebar";
import { TabletRail } from "@/components/app-shell/tablet-rail";
import { UnsavedChangesGuard } from "@/components/app-shell/unsaved-changes-guard";
import { ConnectingShell } from "@/components/connecting-shell";
import { GlossaryProvider } from "@/components/glossary/glossary-provider";
import { LeaderboardNoticeDialog } from "@/components/leaderboards/notice-dialog";
import { TourProvider } from "@/components/tour/tour-provider";
import { WhatsNewProvider } from "@/components/whats-new/whats-new-provider";
import type { Bootstrap } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { normalizeGlossaryEntries } from "@/lib/glossary/types";
import { openInterviewStatuses, type InterviewHistoryItem } from "@/lib/interviews/types";
import type { LeaderboardMe } from "@/lib/leaderboards/types";
import {
  sidebarCollapsedCookie,
  sidebarCollapsedFromCookie,
} from "@/lib/sidebar-preference";
import { isLatestUnread } from "@/lib/whats-new/updates";

// The session decides what renders, so this layout is never prerendered.

export default async function AppLayout({ children }: { children: React.ReactNode }) {
  const path = (await headers()).get("x-pathname") ?? "/";
  const sidebarCollapsed = sidebarCollapsedFromCookie(
    (await cookies()).get(sidebarCollapsedCookie)?.value,
  );
  let email: string;
  let displayName: string | null = null;
  let openInterviewId: string | null = null;
  let bootstrap: Bootstrap | null = null;
  let searchProfiles: { key: string; displayName: string }[] = [];
  let glossaryEntries: ReturnType<typeof normalizeGlossaryEntries> = [];
  let leaderboard: LeaderboardMe | null = null;

  try {
    const [me, bootstrapValue, interviews, profiles, glossary, leaderboardValue, developerProfile] = await Promise.all([
      serverApiJson<{ email: string }>("/auth/me"),
      serverApiJson<Bootstrap>("/api/v1/bootstrap"),
      // A failed list still renders the shell; the nav falls back to the New Interview route.
      serverApiJson<InterviewHistoryItem[]>("/api/v1/interviews").catch(() => []),
      // Missing profile options still leave the search palette usable with All profiles.
      serverApiJson<{ key: string; displayName: string }[]>("/api/v1/career-profiles").catch(() => []),
      // A missing glossary leaves Markdown output identical without error UI.
      serverApiJson<unknown>("/api/v1/glossary").catch(() => []),
      // The notice can wait for the next page load.
      serverApiJson<LeaderboardMe>("/api/v1/leaderboard/me").catch(() => null),
      // The avatar falls back to initials from the email.
      serverApiJson<{ displayName?: string | null }>("/api/v1/developer-profile").catch(() => null),
    ]);
    displayName = developerProfile?.displayName ?? null;
    leaderboard = leaderboardValue;
    bootstrap = bootstrapValue;
    email = me.email;
    openInterviewId =
      interviews.find((interview) => openInterviewStatuses.includes(interview.status))?.id ?? null;
    searchProfiles = Array.isArray(profiles)
      ? profiles.map((profile) => ({ key: profile.key, displayName: profile.displayName }))
      : [];
    glossaryEntries = normalizeGlossaryEntries(glossary);
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  if (bootstrap?.onboarding && !bootstrap.onboarding.complete) {
    const step = bootstrap.onboarding.currentStep ?? "profile";
    redirect(`/onboarding?step=${encodeURIComponent(step)}&returnUrl=${encodeURIComponent(path)}`);
  }

  const onboarded = bootstrap?.onboarding?.complete === true;
  const codingOptional = codingLabOptional([
    ...(bootstrap?.selectedCareerProfileKeys ?? []),
    bootstrap?.primaryCareerProfileKey,
  ]);
  const noticeDue = onboarded && leaderboard?.noticeSeen === false;

  return (
    <AiAccessProvider
      initialAiAccess={bootstrap?.aiAccess}
      initialAiConsentState={bootstrap?.aiConsentState}
    >
    <GlossaryProvider entries={glossaryEntries}>
    <WhatsNewProvider initialUnread={isLatestUnread(bootstrap ?? {})}>
    {/* The tour waits, so that it does not open over the leaderboard notice. */}
    <TourProvider autoStart={onboarded && !noticeDue && bootstrap?.tourSeen === false}>
    <div className="flex min-h-screen">
      <a
        href="#main-content"
        className="sr-only z-50 rounded-field bg-primary px-4 py-2 text-sm font-medium text-primary-foreground focus:not-sr-only focus:fixed focus:top-3 focus:left-1/2 focus:inline-flex focus:min-h-11 focus:-translate-x-1/2 focus:items-center focus:px-4 focus:py-2 focus:shadow-lg focus:ring-2 focus:ring-[var(--color-focus-ring)] focus:ring-offset-2 focus:ring-offset-background"
      >
        Skip to content
      </a>
      <UnsavedChangesGuard />
      <TabletRail openInterviewId={openInterviewId} codingOptional={codingOptional} />
      <Sidebar
        openInterviewId={openInterviewId}
        initialCollapsed={sidebarCollapsed}
        codingOptional={codingOptional}
      />
      <div className="flex min-w-0 flex-1 flex-col">
        <Header
          email={email}
          displayName={displayName}
          openInterviewId={openInterviewId}
          searchProfiles={searchProfiles}
          codingOptional={codingOptional}
        />
        <main
          id="main-content"
          tabIndex={-1}
          className="rise-in relative mx-auto w-full max-w-[1280px] flex-1 px-4 py-6 outline-none sm:px-6 md:px-8 md:py-8 lg:px-10 lg:py-9"
        >
          {children}
        </main>
      </div>
    </div>
    {noticeDue && leaderboard && <LeaderboardNoticeDialog me={leaderboard} />}
    </TourProvider>
    </WhatsNewProvider>
    </GlossaryProvider>
    </AiAccessProvider>
  );
}
