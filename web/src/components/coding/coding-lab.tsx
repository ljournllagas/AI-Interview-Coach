"use client";

import { Loader2 } from "lucide-react";
import Link from "next/link";
import { useRef, useState } from "react";

import { CodeEditor } from "@/components/interviews/code-editor";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { apiFetch } from "@/lib/api/client";
import { ApiError, userMessage } from "@/lib/api/errors";
import { applyFeedback } from "@/lib/coding/feedback";
import type { CodingAttemptView, CodingChallenge, CodingFeedbackView } from "@/lib/coding/types";

const maxCodeLength = 20_000;

function languageLabel(language: string): string {
  return language === "python" ? "Python" : "C#";
}

function statusSummary(status: string, passed: number, total: number): string {
  switch (status) {
    case "passed":
      return "All tests passed.";
    case "failed":
      return `${passed} of ${total} tests passed.`;
    case "compile_error":
      return "Compilation failed.";
    case "runtime_error":
      return "Runtime error.";
    case "timeout":
      return "Timed out.";
    default:
      return "Tests finished.";
  }
}

export function CodingLab({ challenges }: { challenges: CodingChallenge[] }) {
  const [drafts, setDrafts] = useState<Record<string, string>>(() =>
    Object.fromEntries(challenges.map((challenge) => [challenge.key, challenge.starterCode])),
  );
  const [results, setResults] = useState<Record<string, CodingAttemptView>>({});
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
    try {
      const attempt = await apiFetch<CodingAttemptView>("/api/v1/coding-attempts", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ challengeKey: challenge.key, code }),
      });
      setResults((current) => ({ ...current, [challenge.key]: attempt }));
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

  const getFeedback = async (challenge: CodingChallenge, attempt: CodingAttemptView) => {
    if (feedbackRef.current || runningRef.current) return;
    feedbackRef.current = true;
    setFeedbackKey(challenge.key);
    setErrors((current) => ({ ...current, [challenge.key]: null }));
    setConsentErrors((current) => ({ ...current, [challenge.key]: false }));
    try {
      const feedback = await apiFetch<CodingFeedbackView>(
        `/api/v1/coding-attempts/${attempt.id}/feedback`,
        { method: "POST" },
      );
      setResults((current) => applyFeedback(current, challenge.key, attempt.id, feedback));
    } catch (caught) {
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
                <Card key={challenge.key}>
                  <CardHeader>
                    <CardTitle>{challenge.title}</CardTitle>
                    <p className="text-xs text-text-secondary">
                      {languageLabel(challenge.language)}
                    </p>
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
                          {statusSummary(result.status, result.passedTests, result.totalTests)}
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
                            {`Previous attempt: ${statusSummary(previous.status, previous.passedTests, previous.totalTests)}`}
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
                        </div>
                        {result.feedback && (
                          <div
                            role="status"
                            aria-live="polite"
                            className="flex flex-col gap-2 rounded-tile border border-border p-3"
                          >
                            <h4 className="font-heading text-sm font-semibold text-text-primary">
                              Coach feedback
                            </h4>
                            <p className="text-sm text-text-primary">{result.feedback.summary}</p>
                            {result.feedback.rootCause.trim() !== "" && (
                              <p className="text-sm text-text-secondary">
                                <span className="font-medium text-text-primary">Likely cause:</span>{" "}
                                {result.feedback.rootCause}
                              </p>
                            )}
                            {result.feedback.suggestions.length > 0 && (
                              <div className="flex flex-col gap-1">
                                <h4 className="font-heading text-sm font-semibold text-text-primary">
                                  Suggestions
                                </h4>
                                <ul className="flex list-disc flex-col gap-1 pl-5 text-sm text-text-secondary">
                                  {result.feedback.suggestions.map((item) => (
                                    <li key={item}>{item}</li>
                                  ))}
                                </ul>
                              </div>
                            )}
                            {result.feedback.nextSteps.length > 0 && (
                              <div className="flex flex-col gap-1">
                                <h4 className="font-heading text-sm font-semibold text-text-primary">
                                  Next steps
                                </h4>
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
