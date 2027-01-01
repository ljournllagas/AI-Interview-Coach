"use client";

import { ChevronRight, Dumbbell, Loader2 } from "lucide-react";
import Link from "next/link";
import { useCallback, useEffect, useId, useMemo, useRef, useState } from "react";
import { flushSync } from "react-dom";

import { ReportProblem } from "@/components/content/report-problem";
import { useAiAccess } from "@/components/ai/ai-access-provider";
import { AiTierNotice, AiUnavailableNotice } from "@/components/ai/ai-unavailable-notice";
import { CodeEditor } from "@/components/interviews/code-editor";
import { Button, LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardTitle } from "@/components/ui/card";
import { aiAccessBlockers } from "@/lib/ai/key-state";
import { aiErrorMessage, isKeyStateError } from "@/lib/api/ai-errors";
import { apiFetch } from "@/lib/api/client";
import { ApiError, userMessage } from "@/lib/api/errors";
import { solutionWarning } from "@/lib/certificates/texts";
import { useCertificateTrack } from "@/lib/certificates/use-track";
import { profilePresentation } from "@/lib/career-profiles/presentation";
import { projectHref } from "@/lib/career-profiles/links";
import { briefGroups, markCode } from "@/lib/coding/brief";
import { diffCode } from "@/lib/coding/code-diff";
import { applyFeedback } from "@/lib/coding/feedback";
import { isSolutionLockedError, loadChallengeSolution } from "@/lib/coding/learning";
import { codingDebugChecklist, codingFailureGuidance, codingStatusSummary } from "@/lib/coding/status";
import type {
  CodeExampleResult,
  CodingAttemptHistoryView,
  CodingAttemptView,
  CodingChallenge,
  CodingFeedbackView,
  CodingJobContext,
  CodingRating,
  CodingRatingView,
  CodingSolutionView,
} from "@/lib/coding/types";
import { formatManilaDate } from "@/lib/dates";
import { returnSentence, reviewReturn } from "@/lib/drills/next-weak";
import { renderInlineCode } from "@/lib/glossary/inline-code";
import { useUnsavedChanges } from "@/lib/use-unsaved-changes";
import { cn } from "@/lib/utils";

const maxCodeLength = 20_000;

function languageLabel(language: string): string {
  return language === "python" ? "Python" : "C#";
}

function difficultyLabel(difficulty: CodingChallenge["difficulty"]): string {
  if (difficulty === "medium") return "Medium";
  if (difficulty === "hard") return "Hard";
  return "Easy";
}

const hintTierLabels = ["Approach nudge", "High-level outline", "Edge cases and pitfalls"] as const;

const ratingOptions = [
  { value: "needs-practice", label: "Needs practice" },
  { value: "got-it", label: "Got it" },
] as const;

/** A rating save in this visit. `returns` is set once the save succeeds. */
type RatingSave = { pending?: boolean; returns?: string | null; error?: string };

function LabelledCode({ label, value }: { label: string; value: string }) {
  return (
    <div className="flex min-w-0 flex-col gap-1">
      <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">{label}</p>
      <pre className="min-w-0 overflow-x-auto rounded-field border border-border bg-background p-2 font-mono text-xs whitespace-pre-wrap break-words text-text-primary">
        <code>{value}</code>
      </pre>
    </div>
  );
}

/** The failed examples of a run, each with the result of the learner's code. */
function FailedExamples({ examples, id }: { examples: CodeExampleResult[]; id: string }) {
  return (
    <section aria-labelledby={id} className="flex flex-col gap-2">
      <h4 id={id} className="font-heading text-sm font-semibold text-text-primary">
        Compare with the examples
      </h4>
      <p className="text-sm text-text-secondary">
        {`${examples.filter((example) => example.passed).length} of ${examples.length} examples pass.`}
      </p>
      <ul className="flex flex-col gap-3">
        {examples.map(
          (example, index) =>
            !example.passed && (
              <li
                key={index}
                className="flex min-w-0 flex-col gap-2 rounded-tile border border-border p-3"
              >
                <LabelledCode label="Input" value={example.input} />
                <LabelledCode label="Expected" value={example.expected} />
                <LabelledCode label="Your result" value={example.actual} />
              </li>
            ),
        )}
      </ul>
    </section>
  );
}

function ChallengeBrief({ description }: { description: string }) {
  return briefGroups(description).map((group) => (
    <section key={group.heading} className="flex flex-col gap-1">
      <h3 className="font-heading text-sm font-semibold text-text-primary">{group.heading}</h3>
      {group.sentences.map((sentence, index) => (
        <p
          key={index}
          className="max-w-[60ch] text-sm leading-relaxed break-words text-text-secondary"
        >
          {renderInlineCode(markCode(sentence))}
        </p>
      ))}
    </section>
  ));
}

function ChallengeExampleItem({
  example,
  index,
}: {
  example: CodingChallenge["examples"][number];
  index: number;
}) {
  return (
    <li className="flex min-w-0 flex-col gap-2 rounded-tile border border-border p-3">
      <p className="text-sm font-medium text-text-primary">{`Example ${index + 1}`}</p>
      <LabelledCode label="Input" value={example.input} />
      <LabelledCode label="Output" value={example.output} />
      <p className="text-sm leading-relaxed text-text-secondary">{example.explanation}</p>
    </li>
  );
}

function ChallengeExamples({ challenge }: { challenge: CodingChallenge }) {
  const [first, ...more] = challenge.examples;
  if (!first) return null;

  return (
    <section className="flex flex-col gap-3">
      <h3 className="font-heading text-sm font-semibold text-text-primary">Examples</h3>
      <ol className="flex flex-col gap-3">
        <ChallengeExampleItem example={first} index={0} />
      </ol>
      {more.length > 0 && (
        <details
          key={challenge.key}
          className="group/section rounded-tile border border-border"
        >
          <summary className="flex min-h-11 cursor-pointer list-none items-center gap-2 px-3 py-2 text-sm font-medium text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
            <ChevronRight
              aria-hidden
              className="size-4 shrink-0 transition-transform group-open/section:rotate-90"
            />
            {`More examples (${more.length})`}
          </summary>
          <ol start={2} className="flex flex-col gap-3 border-t border-border p-3">
            {more.map((example, index) => (
              <ChallengeExampleItem example={example} index={index + 1} key={index + 1} />
            ))}
          </ol>
        </details>
      )}
    </section>
  );
}

/** Whitespace-insensitive code, so reformatting the stub does not count as an attempt. */
function normalizedCode(code: string): string {
  return code.replace(/\s+/g, "");
}

function ChallengeHints({
  challenge,
  revealedCount,
  onReveal,
}: {
  challenge: CodingChallenge;
  revealedCount: number;
  onReveal: () => void;
}) {
  const visibleHints = challenge.hints.slice(0, revealedCount);
  const nextIndex = revealedCount;
  return (
    <section className="flex flex-col gap-2">
      <h3 className="font-heading text-sm font-semibold text-text-primary">Hints</h3>
      {visibleHints.length > 0 && (
        <ol className="flex flex-col gap-2">
          {visibleHints.map((hint, index) => (
            <li
              key={index}
              id={`hint-${challenge.key}-${index}`}
              className="flex flex-col gap-1 rounded-tile border border-border p-3"
            >
              <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
                {hintTierLabels[index] ?? `Hint ${index + 1}`}
              </p>
              <p className="text-sm leading-relaxed text-text-secondary">{hint}</p>
            </li>
          ))}
        </ol>
      )}
      {nextIndex < challenge.hints.length && (
        <Button
          type="button"
          variant="outline"
          size="sm"
          className="min-h-11 w-fit"
          aria-controls={`hint-${challenge.key}-${nextIndex}`}
          aria-expanded={false}
          onClick={onReveal}
        >
          {`Show hint ${nextIndex + 1}`}
        </Button>
      )}
    </section>
  );
}

function SolutionContent({ view }: { view: CodingSolutionView }) {
  return (
    <div className="flex min-w-0 flex-col gap-3 rounded-tile border border-border p-3">
      <div className="flex flex-wrap gap-x-4 gap-y-1 text-xs text-text-secondary">
        <p>
          <span className="font-medium text-text-primary">Time complexity</span>{" "}
          <span>{view.timeComplexity}</span>
        </p>
        <p>
          <span className="font-medium text-text-primary">Space complexity</span>{" "}
          <span>{view.spaceComplexity}</span>
        </p>
      </div>
      <p className="text-sm leading-relaxed text-text-secondary">{view.explanation}</p>
      <pre
        role="region"
        aria-label="Reference solution code"
        tabIndex={0}
        className="min-w-0 overflow-x-auto rounded-field border border-border bg-background p-3 font-mono text-xs whitespace-pre text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
      >
        <code>{view.referenceSolution}</code>
      </pre>
    </div>
  );
}

function CodeCompare({
  id,
  attemptCode,
  referenceSolution,
}: {
  id: string;
  attemptCode: string;
  referenceSolution: string;
}) {
  const headingId = useId();
  const diff = useMemo(
    () => diffCode(attemptCode, referenceSolution),
    [attemptCode, referenceSolution],
  );
  return (
    <section id={id} aria-labelledby={headingId} className="flex min-w-0 flex-col gap-2">
      <h4 id={headingId} className="font-heading text-sm font-semibold text-text-primary">
        Your latest attempt compared with the reference solution
      </h4>
      {diff === null ? (
        <p className="text-sm text-text-secondary">
          This code is too long or empty to compare here.
        </p>
      ) : (
        <>
          <p className="text-sm text-text-secondary">
            {`Lines only in the reference: ${diff.counts.added}. Lines only in your attempt: ${diff.counts.removed}. Lines the same: ${diff.counts.same}.`}
          </p>
          <div
            role="region"
            aria-label="Code comparison"
            tabIndex={0}
            className="min-w-0 overflow-x-auto rounded-field border border-border bg-background p-3 font-mono text-xs text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
          >
            {diff.lines.map((line, index) => (
              <div
                key={index}
                className={cn(
                  "whitespace-pre",
                  line.kind === "added" && "bg-success/10",
                  line.kind === "removed" && "bg-danger/10",
                )}
              >
                <span aria-hidden="true">
                  {line.kind === "added" ? "+" : line.kind === "removed" ? "-" : " "}
                </span>
                {line.kind === "added" && (
                  <span className="sr-only">Only in the reference: </span>
                )}
                {line.kind === "removed" && (
                  <span className="sr-only">Only in your attempt: </span>
                )}
                <span className="whitespace-pre">{line.text}</span>
              </div>
            ))}
          </div>
        </>
      )}
    </section>
  );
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
    examples: item.examples,
    compileError: item.compileError,
    runtimeError: item.runtimeError,
    timedOut: item.timedOut,
    createdAt: item.createdAt,
    previousAttempt: item.previousAttempt,
    feedback: item.feedback,
    rating: item.rating,
    ratedAt: item.ratedAt,
  };
}

export function CodingLab({
  challenges,
  initialHistory,
  historyLoadFailedKeys = [],
  focusChallengeKey,
  fromReview = false,
  jobContext,
  defaultProfileKey = null,
  defaultProfileName = null,
  projectProfileKeys = [],
}: {
  challenges: CodingChallenge[];
  initialHistory?: Record<string, CodingAttemptHistoryView[]>;
  historyLoadFailedKeys?: readonly string[];
  focusChallengeKey?: string | null;
  fromReview?: boolean;
  jobContext?: CodingJobContext | null;
  defaultProfileKey?: string | null;
  defaultProfileName?: string | null;
  projectProfileKeys?: readonly string[];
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

  const profileOrder = useMemo(() => {
    const keys: string[] = [];
    if (defaultProfileKey) keys.push(defaultProfileKey);
    for (const challenge of challenges) {
      if (!keys.includes(challenge.careerProfileKey)) keys.push(challenge.careerProfileKey);
    }
    if (!keys.includes("engineering-manager")) keys.push("engineering-manager");
    return keys;
  }, [challenges, defaultProfileKey]);

  const profileDisplayName = (key: string): string => {
    if (key === defaultProfileKey && defaultProfileName) return defaultProfileName;
    return (
      challenges.find((challenge) => challenge.careerProfileKey === key)
        ?.careerProfileDisplayName ?? profilePresentation(key).displayName
    );
  };

  const focusedChallenge = focusChallengeKey
    ? challenges.find((challenge) => challenge.key === focusChallengeKey)
    : undefined;
  const initialProfileKey =
    focusedChallenge?.careerProfileKey ?? defaultProfileKey ?? profileOrder[0] ?? "";
  const initialChallenge =
    focusedChallenge ??
    challenges.find((challenge) => challenge.careerProfileKey === initialProfileKey);
  const [profileFilter, setProfileFilter] = useState(initialProfileKey);
  const [languageFilter, setLanguageFilter] = useState("all");
  const [difficultyFilter, setDifficultyFilter] = useState("all");
  const [activeKey, setActiveKey] = useState<string | null>(initialChallenge?.key ?? null);

  // Opened from Today's review, or by link while it needs practice: the old answer stays hidden
  // until the learner runs code again.
  const [recallKey, setRecallKey] = useState(() =>
    focusedChallenge &&
    (fromReview || initialHistory?.[focusedChallenge.key]?.[0]?.rating === "needs-practice")
      ? focusedChallenge.key
      : null,
  );

  const [history, setHistory] = useState<Record<string, CodingAttemptHistoryView[]>>(
    () => initialHistory ?? {},
  );
  const rowsFor = (key: string) => history[key] ?? [];
  const [drafts, setDrafts] = useState<Record<string, string>>(() =>
    Object.fromEntries(
      challenges.map((challenge) => [
        challenge.key,
        challenge.key === recallKey
          ? challenge.starterCode
          : (rowsFor(challenge.key)[0]?.code ?? challenge.starterCode),
      ]),
    ),
  );
  const [results, setResults] = useState<Record<string, CodingAttemptView>>(() =>
    Object.fromEntries(
      challenges.flatMap((challenge) => {
        const latest = challenge.key === recallKey ? undefined : rowsFor(challenge.key)[0];
        return latest ? [[challenge.key, toAttemptView(latest)] as const] : [];
      }),
    ),
  );
  // Running the tests is what saves code, so a draft matching the starter or a saved run is safe.
  useUnsavedChanges(
    challenges.some((challenge) => {
      const draft = (drafts[challenge.key] ?? "").trim();
      const kept = [challenge.starterCode, ...rowsFor(challenge.key).map((row) => row.code)];
      return draft !== "" && kept.every((code) => code.trim() !== draft);
    }),
  );
  const [errors, setErrors] = useState<Record<string, string | null>>({});
  const [consentErrors, setConsentErrors] = useState<Record<string, boolean>>({});
  const [revealedHintCounts, setRevealedHintCounts] = useState<Record<string, number>>({});
  const [confirmingSolutionKeys, setConfirmingSolutionKeys] = useState<Record<string, boolean>>({});
  const [solutionViews, setSolutionViews] = useState<Record<string, CodingSolutionView>>({});
  const [solutionStatuses, setSolutionStatuses] = useState<Record<string, "loading" | "error">>({});
  const [solutionLockedByServer, setSolutionLockedByServer] = useState<Record<string, boolean>>({});
  const [compareOpen, setCompareOpen] = useState<Record<string, boolean>>({});
  const [controlsOpen, setControlsOpen] = useState(!initialChallenge);
  const [hadMatch, setHadMatch] = useState(Boolean(initialChallenge));
  const [ratingSaves, setRatingSaves] = useState<Record<string, RatingSave>>({});
  const [runningKey, setRunningKey] = useState<string | null>(null);
  const [feedbackKey, setFeedbackKey] = useState<string | null>(null);
  const { aiAccess, aiConsentState, refreshAiAccess } = useAiAccess();
  const aiBlocked = !aiAccess.aiAvailable;
  const blockers = aiAccessBlockers(aiAccess, aiConsentState);
  const unlockHref = blockers.needsKey ? "/settings#gemini-key" : "/settings#privacy";
  const runningRef = useRef(false);
  const feedbackRef = useRef(false);
  const activeKeyRef = useRef<string | null>(null);
  const solutionInFlightRef = useRef<Set<string>>(new Set());

  const profileChallenges = challenges.filter(
    (challenge) => challenge.careerProfileKey === profileFilter,
  );
  const languageOptions = [...new Set(profileChallenges.map((c) => c.language))];
  const difficultyOptions = [...new Set(profileChallenges.map((c) => c.difficulty))];
  const filteredChallenges = profileChallenges.filter(
    (challenge) =>
      (languageFilter === "all" || challenge.language === languageFilter) &&
      (difficultyFilter === "all" || challenge.difficulty === difficultyFilter),
  );
  const activeChallenge =
    filteredChallenges.find((challenge) => challenge.key === activeKey) ??
    filteredChallenges[0] ??
    null;
  // No match opens the selects. A later match leaves them open: one of them can have the focus.
  const hasMatch = filteredChallenges.length > 0;
  if (hasMatch !== hadMatch) {
    setHadMatch(hasMatch);
    if (!hasMatch) setControlsOpen(true);
  }
  const activeChallengeKey = activeChallenge?.key ?? null;
  activeKeyRef.current = activeChallengeKey;
  // Rises after a run and after an opened solution, because each can change the certificate state.
  const [certificateReload, setCertificateReload] = useState(0);
  const certificate = useCertificateTrack(
    activeChallenge?.careerProfileKey ?? null,
    certificateReload,
  );
  // The passing run that started while its track was known and not yet earned.
  const [earningAttemptId, setEarningAttemptId] = useState<string | null>(null);

  const loadSolution = useCallback(async (challengeKey: string) => {
    if (solutionInFlightRef.current.has(challengeKey)) return;
    solutionInFlightRef.current.add(challengeKey);
    setSolutionStatuses((current) => ({ ...current, [challengeKey]: "loading" }));
    try {
      const view = await loadChallengeSolution(challengeKey);
      if (activeKeyRef.current !== challengeKey) {
        setSolutionStatuses((current) => {
          if (current[challengeKey] !== "loading") return current;
          const next = { ...current };
          delete next[challengeKey];
          return next;
        });
        return;
      }
      setSolutionViews((current) => ({ ...current, [challengeKey]: view }));
      setSolutionStatuses((current) => {
        if (current[challengeKey] !== "loading") return current;
        const next = { ...current };
        delete next[challengeKey];
        return next;
      });
    } catch (caught) {
      if (activeKeyRef.current !== challengeKey) {
        setSolutionStatuses((current) => {
          if (current[challengeKey] !== "loading") return current;
          const next = { ...current };
          delete next[challengeKey];
          return next;
        });
        return;
      }
      if (isSolutionLockedError(caught)) {
        setSolutionLockedByServer((current) => ({ ...current, [challengeKey]: true }));
        setSolutionStatuses((current) => {
          if (current[challengeKey] !== "loading") return current;
          const next = { ...current };
          delete next[challengeKey];
          return next;
        });
        return;
      }
      setSolutionStatuses((current) => ({ ...current, [challengeKey]: "error" }));
    } finally {
      solutionInFlightRef.current.delete(challengeKey);
      // Also after a lost answer: the server can have recorded the view.
      setCertificateReload((current) => current + 1);
    }
  }, []);

  const retrySolution = (challengeKey: string) => {
    setSolutionStatuses((current) => {
      if (current[challengeKey] !== "error") return current;
      const next = { ...current };
      delete next[challengeKey];
      return next;
    });
    void loadSolution(challengeKey);
  };

  useEffect(() => {
    if (activeChallengeKey === null) return;
    if (solutionLockedByServer[activeChallengeKey]) return;
    if (solutionViews[activeChallengeKey] || solutionStatuses[activeChallengeKey]) return;
    const result = results[activeChallengeKey];
    const rows = history[activeChallengeKey] ?? [];
    const passed = result?.status === "passed" || rows.some((row) => row.status === "passed");
    if (!passed) return;
    void loadSolution(activeChallengeKey);
  }, [
    activeChallengeKey,
    history,
    loadSolution,
    results,
    solutionLockedByServer,
    solutionStatuses,
    solutionViews,
  ]);

  const changeProfile = (key: string) => {
    setProfileFilter(key);
    setLanguageFilter("all");
    setDifficultyFilter("all");
    const first = challenges.find((challenge) => challenge.careerProfileKey === key);
    setActiveKey(first?.key ?? null);
  };

  const openChallenge = (key: string) => {
    flushSync(() => setActiveKey(key));
    document.getElementById(`challenge-${key}`)?.scrollIntoView?.({ block: "start" });
    document.getElementById(`challenge-title-${key}`)?.focus({ preventScroll: true });
  };

  const run = async (challenge: CodingChallenge) => {
    if (feedbackRef.current || runningRef.current) return;
    const code = (drafts[challenge.key] ?? "").trim();
    if (code.length === 0 || code.length > maxCodeLength) return;
    runningRef.current = true;
    const runButton = document.getElementById(`run-tests-${challenge.key}`);
    const fromButton = runButton !== null && document.activeElement === runButton;
    // Disabling the button would drop focus to the body, so its row holds it during the run.
    if (fromButton) {
      document.getElementById(`run-tests-row-${challenge.key}`)?.focus({ preventScroll: true });
    }
    let ran = false;
    const stateBefore = certificate.track?.state;
    setRunningKey(challenge.key);
    setErrors((current) => ({ ...current, [challenge.key]: null }));
    setConsentErrors((current) => ({ ...current, [challenge.key]: false }));
    try {
      const attempt = await apiFetch<CodingAttemptView>("/api/v1/coding-attempts", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ challengeKey: challenge.key, code }),
      });
      ran = true;
      if (attempt.status === "passed" && stateBefore !== undefined && stateBefore !== "earned") {
        setEarningAttemptId(attempt.id);
      }
      setCertificateReload((current) => current + 1);
      setRecallKey((current) => (current === challenge.key ? null : current));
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
      // Flushed so the result exists and the button is enabled before focus moves.
      flushSync(() => setRunningKey(null));
      const active = document.activeElement;
      const row = document.getElementById(`run-tests-row-${challenge.key}`);
      // Leave focus alone if the learner moved on during the run.
      if (
        fromButton &&
        activeKeyRef.current === challenge.key &&
        (active === row || active === document.body)
      ) {
        const result = ran ? document.getElementById(`result-${challenge.key}`) : null;
        result?.scrollIntoView?.({ block: "start" });
        (result ?? runButton)?.focus({ preventScroll: result !== null });
      }
    }
  };

  const loadAttempt = (challenge: CodingChallenge, item: CodingAttemptHistoryView) => {
    if (runningRef.current || feedbackRef.current) return;
    setDrafts((current) => ({ ...current, [challenge.key]: item.code }));
    setResults((current) => ({ ...current, [challenge.key]: toAttemptView(item) }));
    setErrors((current) => ({ ...current, [challenge.key]: null }));
    setConsentErrors((current) => ({ ...current, [challenge.key]: false }));
  };

  const rateAttempt = async (challengeKey: string, attemptId: string, rating: CodingRating) => {
    const pressedButton = document.activeElement as HTMLElement | null;
    setRatingSaves((current) => ({ ...current, [attemptId]: { pending: true } }));
    let save: RatingSave;
    try {
      const saved = await apiFetch<CodingRatingView>(
        `/api/v1/coding-attempts/${attemptId}/rating`,
        {
          method: "PUT",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ rating }),
        },
      );
      setHistory((current) => ({
        ...current,
        [challengeKey]: (current[challengeKey] ?? []).map((row) =>
          row.id === attemptId ? { ...row, rating: saved.rating, ratedAt: saved.ratedAt } : row,
        ),
      }));
      save = { returns: reviewReturn(saved.nextReviewAt) };
    } catch (caught) {
      save = { error: userMessage(caught, "Couldn't save your rating. Try again.") };
    }
    // Flushed so the buttons are enabled again before focus moves.
    flushSync(() => setRatingSaves((current) => ({ ...current, [attemptId]: save })));
    // Disabling the pressed button can drop focus to the body. Leave it if the learner moved on.
    const active = document.activeElement;
    if (
      activeKeyRef.current === challengeKey &&
      (active === pressedButton || active === document.body)
    ) {
      const next = save.error
        ? null
        : (document.getElementById(`back-to-review-${challengeKey}`) ??
          document.getElementById(`next-challenge-${challengeKey}`));
      (next ?? pressedButton)?.focus();
    }
  };

  const getFeedback = async (challenge: CodingChallenge, attempt: CodingAttemptView) => {
    if (feedbackRef.current || runningRef.current || aiBlocked) return;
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
          [challenge.key]:
            "Prep brief context is no longer available. Get feedback again without it.",
        }));
        return;
      }
      if (isKeyStateError(caught)) void refreshAiAccess();
      setErrors((current) => ({
        ...current,
        [challenge.key]: aiErrorMessage(caught, "Couldn't get feedback. Try again."),
      }));
      if (caught instanceof ApiError && caught.code === "CONSENT_REQUIRED") {
        setConsentErrors((current) => ({ ...current, [challenge.key]: true }));
      }
    } finally {
      feedbackRef.current = false;
      setFeedbackKey(null);
    }
  };

  if (challenges.length === 0) {
    return (
      <Card>
        <CardContent className="pt-5">
          <p className="text-sm text-text-secondary">
            No Coding Lab challenges are published yet.
          </p>
        </CardContent>
      </Card>
    );
  }

  const selectedProfileName = profileDisplayName(profileFilter);
  const preparation = profilePresentation(profileFilter);
  const PreparationIcon = preparation.icon;
  const limitedNotice = aiBlocked ? (
    <AiUnavailableNotice
      feature="coding"
      actionVariant="outline"
      showAction={profileChallenges.length > 0}
      compact
    />
  ) : null;

  // Filters first, then the challenge they narrow. Below 2xl the Challenge select gets its
  // own full-width row so long titles and statuses aren't cut off.
  const selects = (
    <div className="grid grid-cols-2 gap-x-3 gap-y-2 sm:grid-cols-[minmax(0,1fr)_auto_auto] sm:items-end 2xl:grid-cols-[minmax(0,1fr)_auto_auto_minmax(0,1.5fr)]">
      <label className="col-span-2 flex min-w-0 flex-col gap-1 text-xs font-medium text-text-secondary sm:col-span-1">
        <span>Career Profile</span>
        <select
          id="coding-profile"
          aria-label="Career Profile"
          value={profileFilter}
          onChange={(event) => changeProfile(event.target.value)}
          className="field-input min-h-11 w-full py-0 text-sm"
        >
          {profileOrder.map((key) => (
            <option key={key} value={key}>
              {`${profileDisplayName(key)} (${challenges.filter((challenge) => challenge.careerProfileKey === key).length})`}
            </option>
          ))}
        </select>
      </label>
      <label className="flex min-w-0 flex-col gap-1 text-xs font-medium text-text-secondary">
        <span>Language</span>
        <select
          id="coding-language"
          aria-label="Language"
          value={languageFilter}
          onChange={(event) => setLanguageFilter(event.target.value)}
          disabled={profileChallenges.length === 0}
          className="field-input min-h-11 w-full py-0 text-sm sm:min-w-28"
        >
          <option value="all">All</option>
          {languageOptions.map((language) => (
            <option key={language} value={language}>
              {languageLabel(language)}
            </option>
          ))}
        </select>
      </label>
      <label className="flex min-w-0 flex-col gap-1 text-xs font-medium text-text-secondary">
        <span>Difficulty</span>
        <select
          id="coding-difficulty"
          aria-label="Difficulty"
          value={difficultyFilter}
          onChange={(event) => setDifficultyFilter(event.target.value)}
          disabled={profileChallenges.length === 0}
          className="field-input min-h-11 w-full py-0 text-sm sm:min-w-28"
        >
          <option value="all">All</option>
          {difficultyOptions.map((difficulty) => (
            <option key={difficulty} value={difficulty}>
              {difficultyLabel(difficulty)}
            </option>
          ))}
        </select>
      </label>
      <label className="col-span-2 flex min-w-0 flex-col gap-1 text-xs font-medium text-text-secondary sm:col-span-3 2xl:col-span-1">
        <span>Challenge</span>
        <select
          id="coding-challenge"
          aria-label="Challenge"
          value={activeChallenge?.key ?? ""}
          onChange={(event) => setActiveKey(event.target.value)}
          disabled={filteredChallenges.length === 0}
          className="field-input min-h-11 w-full py-0 text-sm"
        >
          {filteredChallenges.length === 0 && (
            <option value="">No challenges match</option>
          )}
          {filteredChallenges.map((challenge) => {
            const latest = results[challenge.key] ?? rowsFor(challenge.key)[0];
            const statusText = latest
              ? codingStatusSummary(latest.status, latest.passedTests, latest.totalTests)
              : "Not attempted";
            return (
              <option key={challenge.key} value={challenge.key}>
                {`${challenge.title} · ${difficultyLabel(challenge.difficulty)} · ${statusText}`}
              </option>
            );
          })}
        </select>
      </label>
    </div>
  );

  return (
    <div className="flex flex-col gap-5">
      {profileChallenges.length === 0 && limitedNotice}
      {activeJobContext && (
        <p className="flex min-w-0 flex-wrap items-center gap-1 rounded-tile border border-border p-3 text-sm text-text-secondary">
          <span className="font-medium text-text-primary">Coaching for:</span>{" "}
          <span className="min-w-0 break-words">{activeJobContext.jobDescriptionTitle}</span>
        </p>
      )}

      <div
        role="group"
        aria-label="Coding Lab controls"
        className="rounded-panel border border-border bg-surface p-3 shadow-[var(--shadow-low)]"
      >
        {/* Below xl the selects fold away so the brief starts on the first screen. CSS decides, so the page does not move after load. */}
        <button
          type="button"
          aria-expanded={controlsOpen}
          aria-controls="coding-controls"
          onClick={() => setControlsOpen((open) => !open)}
          className="flex min-h-11 w-full cursor-pointer items-center gap-2 rounded-field text-left text-sm font-medium text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] xl:hidden"
        >
          <ChevronRight
            aria-hidden
            className={cn("size-4 shrink-0 transition-transform", controlsOpen && "rotate-90")}
          />
          Change challenge
        </button>
        <div
          id="coding-controls"
          className={cn("pt-2 xl:block xl:pt-0", !controlsOpen && "hidden")}
        >
          {selects}
        </div>
      </div>

      {projectProfileKeys.includes(profileFilter) && (
        <Link
          href={projectHref(profileFilter)}
          className="inline-flex min-h-11 w-fit items-center rounded-field text-sm font-medium text-primary underline-offset-4 outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
        >
          Ready for something bigger? Build a real project.
        </Link>
      )}

      {profileChallenges.length === 0 ? (
        <Card>
          <CardContent className="flex flex-col gap-4 p-5 sm:flex-row sm:items-start sm:justify-between">
            <div className="flex min-w-0 items-start gap-3.5">
              <span
                data-profile-accent={preparation.accent}
                className="profile-icon grid size-11 shrink-0 place-items-center rounded-tile"
              >
                <PreparationIcon aria-hidden className="size-5" />
              </span>
              <div className="flex min-w-0 flex-col gap-1">
                <h2 className="font-heading text-lg font-semibold tracking-[-0.02em] text-text-primary">
                  {selectedProfileName} is an interview-only track
                </h2>
                <p className="max-w-xl text-sm leading-relaxed text-text-secondary">
                  Coding Lab covers the technical tracks with verified coding challenges. Switch
                  to a technical track above, or{" "}
                  {aiBlocked
                    ? blockers.needsKey
                      ? `add a Gemini API key to practice ${selectedProfileName} scenarios in an interview.`
                      : `review AI consent to practice ${selectedProfileName} scenarios in an interview.`
                    : `practice ${selectedProfileName} scenarios in an interview.`}
                </p>
              </div>
            </div>
            <div className="flex shrink-0 flex-wrap items-center gap-2">
              <LinkButton
                href={`/drills?profile=${encodeURIComponent(profileFilter)}`}
                variant={aiBlocked ? "default" : "outline"}
                size="sm"
                className="w-fit"
              >
                <Dumbbell aria-hidden className="size-4" />
                Open Interview Drills
              </LinkButton>
              <LinkButton
                href={
                  aiBlocked
                    ? unlockHref
                    : `/interviews/new?profile=${encodeURIComponent(profileFilter)}`
                }
                variant={aiBlocked ? "outline" : "default"}
                size="sm"
                className="w-fit"
              >
                {aiBlocked
                  ? blockers.needsKey
                    ? "Add Gemini API key to practice"
                    : "Review AI consent to practice"
                  : "Practice in an interview"}
              </LinkButton>
            </div>
          </CardContent>
        </Card>
      ) : filteredChallenges.length === 0 ? (
        <Card>
          <CardContent className="flex flex-col items-start gap-3 pt-5">
            <p className="text-sm text-text-secondary">
              No challenges match these filters for {selectedProfileName}.
            </p>
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => {
                setLanguageFilter("all");
                setDifficultyFilter("all");
              }}
            >
              Clear filters
            </Button>
          </CardContent>
        </Card>
      ) : (
        activeChallenge && (
          <Card
            id={`challenge-${activeChallenge.key}`}
            data-profile-accent={preparation.accent}
            className={cn(
              "min-w-0 scroll-mt-12 xl:scroll-mt-4",
              focusChallengeKey === activeChallenge.key ? "ring-2 ring-focus-ring" : undefined,
            )}
          >
            <CardContent className="grid min-w-0 gap-5 xl:grid-cols-2 xl:items-start">
              <div className="flex min-w-0 flex-col gap-4">
                <div className="flex flex-col gap-1.5">
                  <CardTitle
                    id={`challenge-title-${activeChallenge.key}`}
                    tabIndex={-1}
                    className="rounded-field outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]"
                  >
                    {activeChallenge.title}
                  </CardTitle>
                  <div className="flex flex-wrap items-center gap-2 text-xs text-text-secondary">
                    <span>{profileDisplayName(activeChallenge.careerProfileKey)}</span>
                    <span aria-hidden>·</span>
                    <span>{languageLabel(activeChallenge.language)}</span>
                    <span aria-hidden>·</span>
                    <span>{difficultyLabel(activeChallenge.difficulty)}</span>
                  </div>
                </div>
                {/* Below xl the editor sits under the whole problem. */}
                <a
                  href={`#code-editor-${activeChallenge.key}`}
                  onClick={(event) => {
                    event.preventDefault();
                    const editor = document.getElementById(`code-editor-${activeChallenge.key}`);
                    editor?.scrollIntoView?.({ block: "start" });
                    editor?.focus({ preventScroll: true });
                  }}
                  className="inline-flex min-h-11 w-fit items-center rounded-field text-sm font-medium text-primary underline-offset-4 outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background xl:hidden"
                >
                  Skip to editor
                </a>
                <ChallengeBrief description={activeChallenge.description} />
                <ChallengeExamples challenge={activeChallenge} />
                <ChallengeHints
                  challenge={activeChallenge}
                  revealedCount={revealedHintCounts[activeChallenge.key] ?? 0}
                  onReveal={() =>
                    setRevealedHintCounts((current) => ({
                      ...current,
                      [activeChallenge.key]: (current[activeChallenge.key] ?? 0) + 1,
                    }))
                  }
                />
                <ReportProblem
                  key={activeChallenge.key}
                  contentType="coding_challenge"
                  contentId={activeChallenge.key}
                />
              </div>
              <div className="flex min-w-0 flex-col gap-4">
                {(() => {
                  const challenge = activeChallenge;
                  const draft = drafts[challenge.key] ?? "";
                  const trimmedLength = draft.trim().length;
                  const overLimit = trimmedLength > maxCodeLength;
                  const empty = trimmedLength === 0;
                  const running = runningKey === challenge.key;
                  const result = results[challenge.key];
                  const passed = result?.status === "passed";
                  // Follows the Challenge list, so the learner's filters still apply.
                  const nextChallenge =
                    filteredChallenges[
                      filteredChallenges.findIndex((item) => item.key === challenge.key) + 1
                    ];
                  const error = errors[challenge.key];
                  const previous = result?.previousAttempt;
                  const historyRows = rowsFor(challenge.key);
                  const recalling = recallKey === challenge.key;
                  const examples = result?.examples ?? [];
                  const examplesPass = examples.length > 0 && examples.every((item) => item.passed);
                  const failureGuidance = result
                    ? codingFailureGuidance(result.status, examplesPass)
                    : null;
                  const debugChecklist = result
                    ? codingDebugChecklist(result.status, examplesPass)
                    : [];
                  const solutionView = solutionViews[challenge.key];
                  const solutionStatus = solutionStatuses[challenge.key];
                  const solutionLocked = solutionLockedByServer[challenge.key] === true;
                  const latest = history[challenge.key]?.[0];
                  const latestCode = latest?.code ?? "";
                  const compareId = `code-compare-${challenge.key}`;
                  // Only a passing latest attempt can be rated; its history row holds the rating.
                  const ratable =
                    result?.status === "passed" && latest?.id === result.id ? latest : null;
                  const ratingSave = ratable ? ratingSaves[ratable.id] : undefined;
                  const compareable =
                    !solutionLocked &&
                    solutionView !== undefined &&
                    latestCode.trim() !== "";
                  const confirmingSolution = confirmingSolutionKeys[challenge.key] === true;
                  const hasPassedAttempt =
                    result?.status === "passed" ||
                    historyRows.some((row) => row.status === "passed");
                  const hasAttempt = result !== undefined || historyRows.length > 0;
                  // The solution unlocks after a run of the learner's own code, not the stub.
                  const starter = normalizedCode(challenge.starterCode);
                  const triedOwnCode = historyRows.some(
                    (row) => normalizedCode(row.code) !== starter,
                  );
                  const hintsUsed =
                    (revealedHintCounts[challenge.key] ?? 0) >= challenge.hints.length;
                  // An opening that is still on its way can change the count of this warning.
                  // Only one of this track can, and only for a challenge with no pass.
                  const openingSolution = Object.entries(solutionStatuses).some(
                    ([key, status]) =>
                      status === "loading" &&
                      !certificate.track?.passedKeys.includes(key) &&
                      challenges.some(
                        (other) =>
                          other.key === key && other.careerProfileKey === challenge.careerProfileKey,
                      ),
                  );
                  const checkingCertificate =
                    certificate.status === "loading" ||
                    (certificate.status !== "off" && openingSolution);
                  const certificateWarning =
                    certificate.status === "failed"
                      ? "Opening it can also cost you the certificate for this track."
                      : certificate.status === "ready" && certificate.track
                        ? solutionWarning(certificate.track, challenge.key, solutionView !== undefined)
                        : null;
                  const earnedByThisRun =
                    result !== undefined &&
                    result.id === earningAttemptId &&
                    // The last known track: a later reload, also a failed one, does not hide the line.
                    certificate.track?.state === "earned";
                  const solutionConfirm = confirmingSolution ? (
                    <div
                      id={`solution-confirm-${challenge.key}`}
                      className="flex flex-col gap-2 rounded-tile border border-border p-3"
                    >
                      <p className="text-sm text-text-secondary">
                        {hintsUsed
                          ? "This shows one working answer."
                          : "This shows one working answer. Try the hints first: working it out yourself helps you remember it."}
                      </p>
                      <p className="text-sm text-text-secondary">
                        Opening the solution means this challenge can no longer earn Signal Points.
                      </p>
                      {/* Stays mounted, so that a screen reader hears the warning that replaces the check. */}
                      <p role="status" className="text-sm text-text-secondary empty:hidden">
                        {checkingCertificate ? "Checking your certificate…" : certificateWarning}
                      </p>
                      <div className="flex flex-wrap items-center gap-2">
                        <Button
                          type="button"
                          variant="outline"
                          className="min-h-11 aria-disabled:opacity-50"
                          aria-controls={`solution-code-${challenge.key}`}
                          aria-expanded={false}
                          aria-disabled={checkingCertificate}
                          onClick={() => {
                            // The warning must be on screen before the solution can open.
                            if (checkingCertificate) return;
                            setConfirmingSolutionKeys((current) => ({
                              ...current,
                              [challenge.key]: false,
                            }));
                            void loadSolution(challenge.key);
                          }}
                        >
                          Reveal solution
                        </Button>
                        <Button
                          type="button"
                          variant="ghost"
                          className="min-h-11"
                          onClick={() =>
                            setConfirmingSolutionKeys((current) => ({
                              ...current,
                              [challenge.key]: false,
                            }))
                          }
                        >
                          Cancel
                        </Button>
                      </div>
                    </div>
                  ) : null;
                  const failedHistoryLoad =
                    result === undefined &&
                    historyRows.length === 0 &&
                    historyLoadFailedKeys.includes(challenge.key);

                  return (
                    <>
                      <a
                        href={`#run-tests-${challenge.key}`}
                        onClick={(event) => {
                          event.preventDefault();
                          const button = document.getElementById(`run-tests-${challenge.key}`);
                          const row = document.getElementById(`run-tests-row-${challenge.key}`);
                          const target =
                            button instanceof HTMLButtonElement && !button.disabled ? button : row;
                          target?.scrollIntoView?.({ block: "nearest" });
                          target?.focus({ preventScroll: true });
                        }}
                        className="sr-only rounded-field text-sm font-medium text-primary underline-offset-4 outline-none hover:underline focus:not-sr-only focus:inline-flex focus:min-h-11 focus:w-fit focus:items-center focus:px-1 focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                      >
                        Skip to Run tests
                      </a>
                      {recalling && (
                        <p className="text-sm text-text-secondary">
                          Write it again from the starter code. Your earlier attempts and the
                          reference solution show after you run the tests.
                        </p>
                      )}
                      <div
                        id={`code-editor-${challenge.key}`}
                        tabIndex={-1}
                        className="min-w-0 scroll-mt-4 rounded-field outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                      >
                        <CodeEditor
                          value={draft}
                          onChange={(next) =>
                            setDrafts((current) => ({ ...current, [challenge.key]: next }))
                          }
                          label={`${challenge.title} code`}
                          language={challenge.language}
                          path={`coding/${challenge.key}.${challenge.language === "python" ? "py" : "cs"}`}
                          readOnly={runningKey !== null}
                          height="18rem"
                        />
                      </div>
                      <div
                        id={`run-tests-row-${challenge.key}`}
                        tabIndex={-1}
                        className="flex flex-wrap items-center justify-between gap-2 rounded-field outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                      >
                        <p className="text-xs text-text-muted">
                          {trimmedLength.toLocaleString("en-US")} /{" "}
                          {maxCodeLength.toLocaleString("en-US")} characters
                        </p>
                        <Button
                          id={`run-tests-${challenge.key}`}
                          type="button"
                          variant={passed ? "outline" : "default"}
                          disabled={
                            runningKey !== null || feedbackKey !== null || empty || overLimit
                          }
                          aria-busy={running}
                          aria-label={
                            running
                              ? `Running. ${challenge.title}`
                              : `Run tests for ${challenge.title}`
                          }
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
                              className="tap-link font-medium text-primary-hover hover:underline"
                            >
                              Open Privacy settings
                            </Link>
                          )}
                        </p>
                      )}
                      {result && (
                        <div
                          id={`result-${challenge.key}`}
                          tabIndex={-1}
                          role="status"
                          aria-live="polite"
                          className="flex scroll-mt-12 flex-col gap-3 rounded-tile border border-border p-3 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] xl:scroll-mt-4"
                        >
                          <p className="text-sm font-medium text-text-primary">
                            {codingStatusSummary(
                              result.status,
                              result.passedTests,
                              result.totalTests,
                            )}
                          </p>
                          {result.tests.length > 0 && (
                            <ul
                              aria-label="Test results"
                              className="flex flex-col gap-1.5 text-sm"
                            >
                              {result.tests.map((test) => (
                                <li key={test.name} className="flex flex-col gap-0.5">
                                  <span className="font-medium text-text-primary">
                                    {test.passed ? "Passed" : "Failed"} · {test.name}
                                  </span>
                                  {test.message && (
                                    <span className="text-sm text-text-secondary">
                                      {test.message}
                                    </span>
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
                              {`Previous attempt: ${codingStatusSummary(
                                previous.status,
                                previous.passedTests,
                                previous.totalTests,
                              )}`}
                            </p>
                          )}
                          {result.signalPoints && result.signalPoints.earned > 0 && (
                            <p className="text-sm font-medium text-success">
                              +{result.signalPoints.earned} Signal Points
                            </p>
                          )}
                          {result.signalPoints?.reason === "solution_opened" && (
                            <p className="text-sm text-text-secondary">
                              Points are not available for this challenge because you have already seen its
                              reference solution.
                            </p>
                          )}
                          {result.signalPoints?.newTier && (
                            <p className="text-sm text-text-primary">
                              You reached {result.signalPoints.newTier} on{" "}
                              {profileDisplayName(result.careerProfileKey)}.
                            </p>
                          )}
                          {earnedByThisRun && (
                            <p className="text-sm text-text-primary">
                              That was the last one. You can create your certificate.{" "}
                              <Link
                                href={`/progress?profile=${encodeURIComponent(result.careerProfileKey)}#certificates`}
                                className="tap-link font-medium text-primary-hover hover:underline"
                              >
                                Create my certificate
                              </Link>
                            </p>
                          )}
                        </div>
                      )}
                      {result && failureGuidance && (
                        <>
                          {examples.length > 0 && !examplesPass && (
                            <FailedExamples
                              examples={examples}
                              id={`failed-examples-${challenge.key}`}
                            />
                          )}
                          <p className="text-sm text-text-secondary">{failureGuidance}</p>
                          {debugChecklist.length > 0 && (
                            <div className="flex flex-col gap-1">
                              <h4
                                id={`debug-checklist-${challenge.key}`}
                                className="font-heading text-sm font-semibold text-text-primary"
                              >
                                Debugging checklist
                              </h4>
                              <ul
                                aria-labelledby={`debug-checklist-${challenge.key}`}
                                className="flex list-disc flex-col gap-1 pl-5 text-sm text-text-secondary"
                              >
                                {debugChecklist.map((item) => (
                                  <li key={item}>{item}</li>
                                ))}
                              </ul>
                            </div>
                          )}
                        </>
                      )}
                      {ratable && (
                        <section
                          aria-labelledby={`rating-${challenge.key}`}
                          className="flex flex-col gap-2"
                        >
                          <h3
                            id={`rating-${challenge.key}`}
                            className="font-heading text-sm font-semibold text-text-primary"
                          >
                            How did it go?
                          </h3>
                          <div className="flex flex-wrap items-center gap-2">
                            {ratingOptions.map((option) => (
                              <Button
                                key={option.value}
                                type="button"
                                variant="outline"
                                className="min-h-11 aria-pressed:border-primary aria-pressed:bg-primary-subtle aria-pressed:text-primary"
                                aria-pressed={ratable.rating === option.value}
                                disabled={ratingSave?.pending}
                                onClick={() => {
                                  // A rating from before this visit saves again, so a due item moves on.
                                  if (
                                    ratingSave?.returns !== undefined &&
                                    ratable.rating === option.value
                                  ) {
                                    return;
                                  }
                                  void rateAttempt(challenge.key, ratable.id, option.value);
                                }}
                              >
                                {option.label}
                              </Button>
                            ))}
                          </div>
                          {fromReview && ratingSave?.returns !== undefined && (
                            <LinkButton
                              id={`back-to-review-${challenge.key}`}
                              href="/review"
                              size="sm"
                              className="min-h-11 w-fit"
                            >
                              Back to today&apos;s review
                            </LinkButton>
                          )}
                          {ratingSave?.error && (
                            <p role="alert" className="text-sm text-danger">
                              {ratingSave.error}
                            </p>
                          )}
                          <div aria-live="polite" className="flex flex-col gap-1">
                            {ratingSave?.returns !== undefined && (
                              <p className="text-sm text-text-primary">
                                {`Saved. ${returnSentence(ratingSave.returns)}`.trim()}
                              </p>
                            )}
                            {ratable.rating === "needs-practice" && (
                              <p className="text-sm text-text-secondary">
                                Next time, write it again from a blank editor without hints.
                              </p>
                            )}
                          </div>
                        </section>
                      )}
                      {result && nextChallenge && (
                        <Button
                          id={`next-challenge-${challenge.key}`}
                          type="button"
                          variant={passed ? "outline" : "ghost"}
                          className="min-h-11 w-fit"
                          disabled={runningKey !== null}
                          onClick={() => openChallenge(nextChallenge.key)}
                        >
                          {passed ? "Next challenge" : "Skip to next challenge"}
                        </Button>
                      )}
                      {passed && !nextChallenge && (
                        <p className="text-sm text-text-secondary">
                          {filteredChallenges.length < profileChallenges.length
                            ? "That was the last challenge matching these filters. Change the Language or Difficulty filter to see more."
                            : `That was the last challenge for ${selectedProfileName}. Choose another challenge or Career Profile above.`}
                        </p>
                      )}
                      {result && (
                        <div className="flex flex-col gap-3">
                          <div>
                            <Button
                              type="button"
                              variant="outline"
                              disabled={feedbackKey !== null || runningKey !== null || aiBlocked}
                              aria-busy={feedbackKey === challenge.key}
                              aria-describedby={
                                aiBlocked ? `coding-feedback-key-reason-${challenge.key}` : undefined
                              }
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
                            {aiBlocked && (
                              <p
                                id={`coding-feedback-key-reason-${challenge.key}`}
                                className="mt-1.5 text-sm text-text-secondary"
                              >
                                {blockers.needsKey
                                  ? "Get feedback needs your own Gemini API key. Add one in Settings to use AI feedback."
                                  : "Get feedback needs your AI consent. Review AI consent in Settings to use AI feedback."}
                              </p>
                            )}
                            <p className="mt-1.5 text-sm text-text-muted">
                              Sends this code, its test results and any active Prep Brief context
                              to Google Gemini under your AI consent. It uses your monthly AI
                              budget.
                            </p>
                            {!aiBlocked && (
                              <div className="mt-2">
                                <AiTierNotice />
                              </div>
                            )}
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
                              <p className="text-sm text-text-primary">
                                {result.feedback.summary}
                              </p>
                              {result.feedback.rootCause.trim() !== "" && (
                                <p className="text-sm text-text-secondary">
                                  <span className="font-medium text-text-primary">
                                    Likely cause:
                                  </span>{" "}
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
                      {!recalling && rowsFor(challenge.key).length > 0 && (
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
                                      {codingStatusSummary(
                                        item.status,
                                        item.passedTests,
                                        item.totalTests,
                                      )}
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
                                    variant="outline"
                                    size="sm"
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
                      <section hidden={recalling} className={cn(!recalling && "flex flex-col gap-2")}>
                        <h3 className="font-heading text-sm font-semibold text-text-primary">
                          Reference solution
                        </h3>
                        {solutionLocked ? (
                          <p className="text-sm text-text-secondary">
                            Run tests at least once to unlock the reference solution.
                          </p>
                        ) : hasPassedAttempt ? (
                          solutionView ? (
                            <SolutionContent view={solutionView} />
                          ) : solutionStatus === "error" ? (
                            <div className="flex flex-col gap-2">
                              <p role="alert" className="text-sm text-danger">
                                Couldn&apos;t load the reference solution. Try again.
                              </p>
                              <Button
                                type="button"
                                variant="outline"
                                size="sm"
                                className="min-h-11 w-fit"
                                onClick={() => retrySolution(challenge.key)}
                              >
                                Retry
                              </Button>
                            </div>
                          ) : (
                            <p role="status" className="text-sm text-text-secondary">
                              Loading reference solution.
                            </p>
                          )
                        ) : hasAttempt && !triedOwnCode && !failedHistoryLoad &&
                          !solutionView && solutionStatus === undefined ? (
                          <div className="flex flex-col gap-2">
                            <p className="text-sm text-text-secondary">
                              Change the starter code and run the tests to unlock the reference
                              solution. Trying it yourself first helps you remember it.
                            </p>
                            {hintsUsed ? (
                              <Button
                                type="button"
                                variant="outline"
                                size="sm"
                                className="min-h-11 w-fit"
                                aria-controls={`solution-confirm-${challenge.key}`}
                                aria-expanded={confirmingSolution}
                                onClick={() =>
                                  setConfirmingSolutionKeys((current) => ({
                                    ...current,
                                    [challenge.key]: true,
                                  }))
                                }
                              >
                                I&apos;m stuck, show the reference solution
                              </Button>
                            ) : (
                              <p className="text-sm text-text-secondary">
                                Still stuck? Work through the hints first.
                              </p>
                            )}
                            {solutionConfirm}
                          </div>
                        ) : hasAttempt || failedHistoryLoad ? (
                          solutionView ? (
                            <SolutionContent view={solutionView} />
                          ) : solutionStatus === "error" ? (
                            <div className="flex flex-col gap-2">
                              <p role="alert" className="text-sm text-danger">
                                Couldn&apos;t load the reference solution. Try again.
                              </p>
                              <Button
                                type="button"
                                variant="outline"
                                size="sm"
                                className="min-h-11 w-fit"
                                onClick={() => retrySolution(challenge.key)}
                              >
                                Retry
                              </Button>
                            </div>
                          ) : solutionStatus === "loading" ? (
                            <p role="status" className="text-sm text-text-secondary">
                              Loading reference solution.
                            </p>
                          ) : (
                            <div className="flex flex-col gap-2">
                              <Button
                                type="button"
                                variant="outline"
                                size="sm"
                                className="min-h-11 w-fit"
                                aria-controls={`solution-confirm-${challenge.key}`}
                                aria-expanded={confirmingSolution}
                                onClick={() =>
                                  setConfirmingSolutionKeys((current) => ({
                                    ...current,
                                    [challenge.key]: true,
                                  }))
                                }
                              >
                                Reveal reference solution
                              </Button>
                              {solutionConfirm}
                            </div>
                          )
                        ) : (
                          <p className="text-sm text-text-secondary">
                            Change the starter code and run the tests to unlock the reference
                            solution.
                          </p>
                        )}
                        {compareable && (
                          <>
                            <Button
                              type="button"
                              variant="outline"
                              size="sm"
                              className="min-h-11 w-fit"
                              aria-expanded={compareOpen[challenge.key] === true}
                              aria-controls={compareId}
                              onClick={() =>
                                setCompareOpen((prev) => ({
                                  ...prev,
                                  [challenge.key]: !prev[challenge.key],
                                }))
                              }
                            >
                              Compare with reference
                            </Button>
                            {compareOpen[challenge.key] === true && solutionView && (
                              <CodeCompare
                                id={compareId}
                                attemptCode={latestCode}
                                referenceSolution={solutionView.referenceSolution}
                              />
                            )}
                          </>
                        )}
                      </section>
                    </>
                  );
                })()}
              </div>
            </CardContent>
          </Card>
        )
      )}
      {profileChallenges.length > 0 && limitedNotice}
    </div>
  );
}
