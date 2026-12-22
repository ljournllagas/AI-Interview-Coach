import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { AnswerLibraryBrowser } from "@/components/answers/answer-library-browser";
import { ConnectingShell } from "@/components/connecting-shell";
import { PageHeader } from "@/components/ui/page-header";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { normalizeAnswerLibrary, type AnswerLibraryData } from "@/lib/answer-library/types";

function emptyLibrary(): AnswerLibraryData {
  return {
    counts: {
      prepBank: 0,
      practiceDrill: 0,
      interview: 0,
      codingAttempt: 0,
      answerCoach: 0,
      total: 0,
    },
    prepBank: [],
    practiceDrills: [],
    interviewAnswers: [],
    codingAttempts: [],
    answerCoach: [],
  };
}

export default async function AnswersPage() {
  const path = (await headers()).get("x-pathname") ?? "/answers";
  let library = emptyLibrary();
  let loadFailed = false;
  try {
    const raw = await serverApiJson<unknown>("/api/v1/answer-library");
    const normalized = normalizeAnswerLibrary(raw);
    if (normalized === null) {
      loadFailed = true;
    } else {
      library = normalized;
    }
  } catch (error) {
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;
    loadFailed = true;
  }

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="My Answers"
        description="Revisit your saved answers, practice drills, interview answers, coding attempts and AI feedback in one read-only place."
      />
      <AnswerLibraryBrowser initialLibrary={library} loadFailed={loadFailed} />
    </div>
  );
}
