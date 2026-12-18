"use client";

import { Loader2 } from "lucide-react";
import Link from "next/link";
import { useEffect, useRef, useState } from "react";

import { CodeEditor } from "@/components/interviews/code-editor";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { apiFetch } from "@/lib/api/client";
import { ApiError, userMessage } from "@/lib/api/errors";
import { applyFeedback } from "@/lib/coding/feedback";
import { codingStatusSummary } from "@/lib/coding/status";
import type {
  CodingAttemptHistoryView,
  CodingAttemptView,
  CodingChallenge,
  CodingFeedbackView,
  CodingJobContext,
} from "@/lib/coding/types";
import { formatManilaDate } from "@/lib/dates";

const maxCodeLength = 20_000;

function languageLabel(language: string): string {
  return language === "python" ? "Python" : "C#";
}

function difficultyLabel(difficulty: CodingChallenge["difficulty"]): string {
  if (difficulty === "medium") return "Medium";
  if (difficulty === "hard") return "Hard";
  return "Easy";
}

export function toAttemptView(item: CodingAttemptHistoryView): CodingAttemptView {
  return {
    id: item.id,
    challengeKey: item.challengeKey,
    challengeTitle: item.challengeTitle,
    language: item.language,
    careerProfileKey: item.careerProfileKey,
    status: item.status,
    passedTests: item.passedTests,
    totalTests: item.totalTests,
    tests: item.tests,
    compileError: item.compileError,
    runtimeError: item.runtimeError,
    timedOut: item.timedOut,
    createdAt: item.createdAt,
    previousAttempt: item.previousAttempt,
    feedback: item.feedback,
  };
}

export function CodingLab({
  challenges,
  initialHistory,
  focusChallengeKey,
  jobContext,
}: {
  challenges: CodingChallenge[];
  initialHistory?: Record<string, CodingAttemptHistoryView[]>;
  focusChallengeKey?: string | null;
  jobContext?: CodingJobContext | null;
}) {
  const contextBriefId = jobContext?.prepBriefId ?? null;
  const contextTitle = jobContext?.jobDescriptionTitle ?? null;
  const [activeJobContext, setActiveJobContext] = useState<CodingJobContext | null>(
    jobContext ?? null,
  );
  useEffect(() => {
    setActiveJobContext(
      contextBriefId !== null && contextTitle !== null
        ? { prepBriefId: contextBriefId, jobDescriptionTitle: contextTitle }
        : null,
    );
  }, [contextBriefId, contextTitle]);
  const [history, setHistory] = useState<Record<string, CodingAttemptHistoryView[]>>(
    () => initialHistory ?? {},
  );
  const rowsFor = (key: string) => history[key] ?? [];
  const [drafts, setDrafts] = useState<Record<string, string>>(() =>
    Object.fromEntries(
      challenges.map((challenge) => [
        challenge.key,
        rowsFor(challenge.key)[0]?.code ?? challenge.starterCode,
      ]),
    ),
  );
  const [results, setResults] = useState<Record<string, CodingAttemptView>>(() =>
    Object.fromEntries(
      challenges.flatMap((challenge) => {
        const latest = rowsFor(challenge.key)[0];
        return latest ? [[challenge.key, toAttemptView(latest)] as const] : [];
      }),
    ),
  );
  const [errors, setErrors] = useState<Record<string, string | null>>({});
  const [consentErrors, setConsentErrors] = useState<Record<string, boolean>>({});
  const [runningKey, setRunningKey] = useState<string | null>(null);
  const [feedbackKey, setFeedbackKey] = useState<string | null>(null);
  const runningRef = useRef(false);
  const feedbackRef = useRef(false);

  const run = async (challenge: CodingChallenge) => {
    if (feedbackRef.current || runningRef.current) return;
    const code = (drafts[challenge.key] ?? "").trim();
    if (code.length === 0 || code.length > maxCodeLength) return;
    runningRef.current = true;
    setRunningKey(challenge.key);
    setErrors((current) => ({ ...current, [challenge.key]: null }));
    setConsentErrors((current) => ({ ...current, [challenge.key]: false }));
    try {
      const attempt = await apiFetch<CodingAttemptView>("/api/v1/coding-attempts", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ challengeKey: challenge.key, code }),
      });
      setResults((current) => ({ ...current, [challenge.key]: attempt }));
      setHistory((current) => ({
        ...current,
        [challenge.key]: [
          { ...attempt, code },
          ...(current[challenge.key] ?? []),
        ],
      }));
    } catch (caught) {
      setErrors((current) => ({
        ...current,
        [challenge.key]: userMessage(caught, "Couldn't run the tests. Try again."),
      }));
    } finally {
      runningRef.current = false;
      setRunningKey(null);
    }
  };

  const loadAttempt = (challenge: CodingChallenge, item: CodingAttemptHistoryView) => {
    if (runningRef.current || feedbackRef.current) return;
    setDrafts((current) => ({ ...current, [challenge.key]: item.code }));
    setResults((current) => ({ ...current, [challenge.key]: toAttemptView(item) }));
    setErrors((current) => ({ ...current, [challenge.key]: null }));
    setConsentErrors((current) => ({ ...current, [challenge.key]: false }));
  };

  const getFeedback = async (challenge: CodingChallenge, attempt: CodingAttemptView) => {
    if (feedbackRef.current || runningRef.current) return;
    feedbackRef.current = true;
    setFeedbackKey(challenge.key);
    setErrors((current) => ({ ...current, [challenge.key]: null }));
    setConsentErrors((current) => ({ ...current, [challenge.key]: false }));
    try {
      const feedbackPath = activeJobContext
        ? `/api/v1/coding-attempts/${attempt.id}/feedback?prepBriefId=${encodeURIComponent(activeJobContext.prepBriefId)}`
        : `/api/v1/coding-attempts/${attempt.id}/feedback`;
      const feedback = await apiFetch<CodingFeedbackView>(feedbackPath, { method: "POST" });
      setResults((current) => applyFeedback(current, challenge.key, attempt.id, feedback));
    } catch (caught) {
      if (caught instanceof ApiError && caught.code === "PREP_BRIEF_NOT_FOUND") {
        setActiveJobContext(null);
        setErrors((current) => ({
          ...current,
          [challenge.key]: "Prep brief context is no longer available. Get feedback again without it.",
        }));
        return;
      }
      setErrors((current) => ({
        ...current,
        [challenge.key]: userMessage(caught, "Couldn't get feedback. Try again."),
      }));
      if (caught instanceof ApiError && caught.code === "CONSENT_REQUIRED") {
        setConsentErrors((current) => ({ ...current, [challenge.key]: true }));
      }
    } finally {
      feedbackRef.current = false;
      setFeedbackKey(null);
    }
  };

  const groups = challenges.reduce<Array<{ displayName: string; challenges: CodingChallenge[] }>>(
    (accumulator, challenge) => {
      const existing = accumulator.find(
        (group) => group.displayName === challenge.careerProfileDisplayName,
      );
      if (existing) {
        existing.challenges.push(challenge);
      } else {
        accumulator.push({
          displayName: challenge.careerProfileDisplayName,
          challenges: [challenge],
        });
      }
      return accumulator;
    },
    [],
  );

  return (
    <div className="flex flex-col gap-6">
      {activeJobContext && (
        <p className="flex min-w-0 flex-wrap items-center gap-1 rounded-tile border border-border p-3 text-sm text-text-secondary">
          <span className="font-medium text-text-primary">Coaching for:</span>{" "}
          <span className="min-w-0 break-words">{activeJobContext.jobDescriptionTitle}</span>
        </p>
      )}
      <nav
        aria-label="Challenge navigation"
        className="flex flex-wrap items-center gap-2 rounded-tile border border-border p-3"
      >
        <span className="text-xs font-medium text-text-muted">Jump to</span>
        {challenges.map((challenge) => (
          <a
            key={challenge.key}
            href={`#challenge-${challenge.key}`}
            className="inline-flex min-h-11 items-center rounded-full border border-border px-3 text-xs text-text-secondary transition-colors hover:border-border-strong hover:text-text-primary"
          >
            {challenge.title}
          </a>
        ))}
      </nav>
      {groups.map((group) => (
        <section key={group.displayName} className="flex flex-col gap-3">
          <h2 className="font-heading text-xl font-semibold text-text-primary">
            {group.displayName}
          </h2>
          <div className="flex flex-col gap-4">
            {group.challenges.map((challenge) => {
              const draft = drafts[challenge.key] ?? "";
              const trimmedLength = draft.trim().length;
              const overLimit = trimmedLength > maxCodeLength;
              const empty = trimmedLength === 0;
              const running = runningKey === challenge.key;
              const result = results[challenge.key];
              const error = errors[challenge.key];
              const previous = result?.previousAttempt;
              return (
                <Card
                  key={challenge.key}
                  id={`challenge-${challenge.key}`}
                  className={
                    focusChallengeKey === challenge.key ? "ring-2 ring-focus-ring" : undefined
                  }
                >
                  <CardHeader>
                    <CardTitle>{challenge.title}</CardTitle>
                    <div className="flex flex-wrap items-center gap-2 text-xs text-text-secondary">
                      <span>{languageLabel(challenge.language)}</span>
                      <span aria-hidden>·</span>
                      <span>{difficultyLabel(challenge.difficulty)}</span>
                    </div>
                  </CardHeader>
                  <CardContent className="flex flex-col gap-4">
                    <p className="text-sm text-text-secondary">{challenge.description}</p>
                    <CodeEditor
                      value={draft}
                      onChange={(next) =>
                        setDrafts((current) => ({ ...current, [challenge.key]: next }))
                      }
                      label={`${challenge.title} code`}
                      language={challenge.language}
                      path={`coding/${challenge.key}.${challenge.language === "python" ? "py" : "cs"}`}
                      readOnly={runningKey !== null}
                    />
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <p className="text-xs text-text-muted">
                        {trimmedLength.toLocaleString("en-US")} /{" "}
                        {maxCodeLength.toLocaleString("en-US")} characters
                      </p>
                      <Button
                        type="button"
                        disabled={runningKey !== null || feedbackKey !== null || empty || overLimit}
                        aria-busy={running}
                        aria-label={running ? `Running. ${challenge.title}` : `Run tests for ${challenge.title}`}
                        onClick={() => void run(challenge)}
                      >
                        {running ? (
                          <>
                            <Loader2 aria-hidden className="animate-spin" />
                            Running.
                          </>
                        ) : (
                          "Run tests"
                        )}
                      </Button>
                    </div>
                    {overLimit && (
                      <p role="alert" className="text-sm text-danger">
                        Write between 1 and 20,000 characters.
                      </p>
                    )}
                    {error && (
                      <p
                        role="alert"
                        className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger dark:border-danger/50 dark:bg-danger/10"
                      >
                        {error}{" "}
                        {consentErrors[challenge.key] && (
                          <Link
                            href="/settings#privacy"
                            className="tap-link font-medium text-primary hover:underline"
                          >
                            Open Privacy settings
                          </Link>
                        )}
                      </p>
                    )}
                    {result && (
                      <div
                        role="status"
                        aria-live="polite"
                        className="flex flex-col gap-3 rounded-tile border border-border p-3"
                      >
                        <p className="text-sm font-medium text-text-primary">
                          {codingStatusSummary(result.status, result.passedTests, result.totalTests)}
                        </p>
                        {result.tests.length > 0 && (
                          <ul aria-label="Test results" className="flex flex-col gap-1.5 text-sm">
                            {result.tests.map((test) => (
                              <li key={test.name} className="flex flex-col gap-0.5">
                                <span className="font-medium text-text-primary">
                                  {test.passed ? "Passed" : "Failed"} · {test.name}
                                </span>
                                {test.message && (
                                  <span className="text-xs text-text-secondary">{test.message}</span>
                                )}
                              </li>
                            ))}
                          </ul>
                        )}
                        {result.compileError && (
                          <p className="text-sm text-danger">{result.compileError}</p>
                        )}
                        {result.runtimeError && (
                          <p className="text-sm text-danger">{result.runtimeError}</p>
                        )}
                        {previous && (
                          <p className="text-xs text-text-secondary">
                            {`Previous attempt: ${codingStatusSummary(previous.status, previous.passedTests, previous.totalTests)}`}
                          </p>
                        )}
                      </div>
                    )}
                    {result && (
                      <div className="flex flex-col gap-3">
                        <div>
                          <Button
                            type="button"
                            disabled={feedbackKey !== null || runningKey !== null}
                            aria-busy={feedbackKey === challenge.key}
                            aria-label={
                              feedbackKey === challenge.key
                                ? `Getting feedback. ${challenge.title}`
                                : `Get feedback for ${challenge.title}`
                            }
                            onClick={() => void getFeedback(challenge, result)}
                          >
                            {feedbackKey === challenge.key ? (
                              <>
                                <Loader2 aria-hidden className="animate-spin" />
                                Getting feedback.
                              </>
                            ) : (
                              "Get feedback"
                            )}
                          </Button>
                          <p className="mt-1.5 text-xs text-text-muted">
                            Sends this code, its test results and any active Prep Brief context to
                            Google Gemini under your AI consent. It uses your monthly AI budget.
                          </p>
                        </div>
                        {result.feedback && (
                          <div
                            role="status"
                            aria-live="polite"
                            className="flex flex-col gap-2 rounded-tile border border-border p-3"
                          >
                            <h3 className="font-heading text-sm font-semibold text-text-primary">
                              Coach feedback
                            </h3>
                            <p className="text-sm text-text-primary">{result.feedback.summary}</p>
                            {result.feedback.rootCause.trim() !== "" && (
                              <p className="text-sm text-text-secondary">
                                <span className="font-medium text-text-primary">Likely cause:</span>{" "}
                                {result.feedback.rootCause}
                              </p>
                            )}
                            {result.feedback.suggestions.length > 0 && (
                              <div className="flex flex-col gap-1">
                                <h3 className="font-heading text-sm font-semibold text-text-primary">
                                  Suggestions
                                </h3>
                                <ul className="flex list-disc flex-col gap-1 pl-5 text-sm text-text-secondary">
                                  {result.feedback.suggestions.map((item) => (
                                    <li key={item}>{item}</li>
                                  ))}
                                </ul>
                              </div>
                            )}
                            {result.feedback.nextSteps.length > 0 && (
                              <div className="flex flex-col gap-1">
                                <h3 className="font-heading text-sm font-semibold text-text-primary">
                                  Next steps
                                </h3>
                                <ul className="flex list-disc flex-col gap-1 pl-5 text-sm text-text-secondary">
                                  {result.feedback.nextSteps.map((item) => (
                                    <li key={item}>{item}</li>
                                  ))}
                                </ul>
                              </div>
                            )}
                          </div>
                        )}
                      </div>
                    )}
                    {rowsFor(challenge.key).length > 0 && (
                      <section className="flex flex-col gap-2">
                        <h3 className="font-heading text-sm font-semibold text-text-primary">
                          Attempt history
                        </h3>
                        <ul
                          aria-label={`Attempt history for ${challenge.title}`}
                          className="flex flex-col gap-1.5"
                        >
                          {rowsFor(challenge.key)
                            .slice(0, 10)
                            .map((item, index) => (
                              <li
                                key={item.id}
                                className="flex flex-wrap items-center justify-between gap-2 rounded-tile border border-border p-2 text-sm"
                              >
                                <div className="flex flex-col gap-0.5">
                                  <span className="font-medium text-text-primary">
                                    {codingStatusSummary(item.status, item.passedTests, item.totalTests)}
                                  </span>
                                  <time
                                    dateTime={item.createdAt}
                                    className="text-xs text-text-secondary"
                                  >
                                    {formatManilaDate(item.createdAt)}
                                  </time>
                                </div>
                                <Button
                                  type="button"
                                  disabled={runningKey !== null || feedbackKey !== null}
                                  aria-label={`Load attempt ${index + 1} for ${challenge.title}`}
                                  onClick={() => loadAttempt(challenge, item)}
                                >
                                  Load attempt
                                </Button>
                              </li>
                            ))}
                        </ul>
                      </section>
                    )}
                  </CardContent>
                </Card>
              );
            })}
          </div>
        </section>
      ))}
    </div>
  );
}
