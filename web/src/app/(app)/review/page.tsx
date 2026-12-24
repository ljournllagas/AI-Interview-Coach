import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { ConnectingShell } from "@/components/connecting-shell";
import { ReviewQueueBoard } from "@/components/review/review-queue-board";
import { PageHeader } from "@/components/ui/page-header";
import { aiAccessBlockers } from "@/lib/ai/key-state";
import type { Bootstrap } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { resolveLearningLevel } from "@/lib/career-profiles/defaults";
import type { DrillProgress } from "@/lib/drills/progress";
import { parseDrillProgressRows } from "@/lib/review/plan-drills";
import type { ReviewPracticeAccess, ReviewQueueView } from "@/lib/review/types";

function keepSession<T>(fallback: T): (error: unknown) => T {
  return (error) => {
    if (error instanceof UnauthorizedError || error instanceof NotReadyError) throw error;
    return fallback;
  };
}

export default async function ReviewPage() {
  const path = (await headers()).get("x-pathname") ?? "/review";
  let review: ReviewQueueView | null;
  let developerProfile: { defaultTargetLevel: string | null } | null;
  let bootstrap: Bootstrap | null;
  let drillProgressRows: unknown;

  try {
    [review, developerProfile, bootstrap, drillProgressRows] = await Promise.all([
      serverApiJson<ReviewQueueView>("/api/v1/review").catch(keepSession(null)),
      serverApiJson<{ defaultTargetLevel: string | null }>(
        "/api/v1/developer-profile",
      ).catch(keepSession(null)),
      serverApiJson<Bootstrap>("/api/v1/bootstrap").catch(keepSession(null)),
      // Saved drill ratings pick each Learning Plan item's drill; without them only the session rule applies.
      serverApiJson<unknown>("/api/v1/interview-drill-progress").catch(keepSession(null)),
    ]);
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  const drillProgress: DrillProgress | null =
    drillProgressRows === null ? null : parseDrillProgressRows(drillProgressRows);
  const learningLevel = resolveLearningLevel(null, developerProfile?.defaultTargetLevel ?? null);
  const aiAccess = bootstrap?.aiAccess;
  const aiConsentState = bootstrap?.aiConsentState ?? "current";
  const aiBlocked = aiAccess ? !aiAccess.aiAvailable : false;
  const blockers = aiAccess
    ? aiAccessBlockers(aiAccess, aiConsentState)
    : { needsKey: false, needsConsent: false };
  const practiceAccess: ReviewPracticeAccess = aiBlocked
    ? {
        available: false,
        label: blockers.needsKey ? "Add Gemini API key" : "Review AI consent",
        href: blockers.needsKey ? "/settings#gemini-key" : "/settings#privacy",
      }
    : { available: true };

  return (
    <div className="flex flex-col gap-6">
      <PageHeader title="Today's review" />
      <ReviewQueueBoard
        initialQueue={review}
        loadFailed={review === null}
        learningLevel={learningLevel}
        practiceAccess={practiceAccess}
        initialDrillProgress={drillProgress}
      />
    </div>
  );
}
