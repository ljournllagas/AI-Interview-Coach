"use client";

import { CheckCircle2 } from "lucide-react";
import Link from "next/link";
import { type ReactNode, useEffect, useRef, useState } from "react";

import { Button, LinkButton } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { apiFetch } from "@/lib/api/client";
import type { LearningLevel } from "@/lib/career-profiles/types";
import { formatManilaDate } from "@/lib/dates";
import {
  renderInlineCode,
  stripInlineCodeDelimiters,
} from "@/lib/glossary/inline-code";
import {
  formatReviewBreakdown,
  formatReviewDueLabel,
  formatReviewEmptyCopy,
  normalizeReviewQueue,
  reviewSourceLabel,
  type ReviewCompletionView,
  type ReviewItemView,
  type ReviewPracticeAccess,
  type ReviewQueueView,
} from "@/lib/review/types";

import { ReviewRecallCard } from "./review-recall-card";

function itemId(item: ReviewItemView): string {
  return `${item.source}:${item.itemKey}`;
}

function itemAriaSuffix(item: ReviewItemView): string {
  const identifier = item.quizQuestionId ?? item.explainBackPromptId;
  const base = stripInlineCodeDelimiters(identifier ? `${item.title} ${identifier}` : item.title);
  return item.source === "practice_drill" ? `${base} ${formatReviewDueLabel(item)}` : base;
}

function itemMeta(item: ReviewItemView): string {
  return [
    item.profileDisplayName,
    item.competencyDisplayName && item.competencyDisplayName !== item.title
      ? item.competencyDisplayName
      : null,
    formatReviewDueLabel(item),
  ]
    .filter((part): part is string => Boolean(part))
    .join(" · ");
}

export function ReviewQueueBoard({
  initialQueue,
  loadFailed,
  learningLevel,
  practiceAccess,
}: {
  initialQueue: ReviewQueueView | null;
  loadFailed: boolean;
  learningLevel: LearningLevel;
  practiceAccess: ReviewPracticeAccess;
}) {
  const [queue, setQueue] = useState<ReviewQueueView | null>(() =>
    loadFailed || !initialQueue ? null : normalizeReviewQueue(initialQueue),
  );
  const [loading, setLoading] = useState(false);
  const [completingKey, setCompletingKey] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [announcement, setAnnouncement] = useState("");
  const loadRequestRef = useRef(0);
  const completionRequestRef = useRef(0);
  const mountedRef = useRef(true);
  const listRef = useRef<HTMLUListElement | null>(null);
  const emptyRef = useRef<HTMLHeadingElement | null>(null);
  const alertRef = useRef<HTMLDivElement | null>(null);
  const actionErrorRef = useRef<HTMLParagraphElement | null>(null);
  const pendingFocusRef = useRef<{ itemIndex: number; failed: boolean } | null>(null);

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
      loadRequestRef.current += 1;
      completionRequestRef.current += 1;
    };
  }, []);

  useEffect(() => {
    if (!actionError) return;
    actionErrorRef.current?.focus();
  }, [actionError]);

  useEffect(() => {
    if (loading) return;
    const pending = pendingFocusRef.current;
    if (!pending) return;
    pendingFocusRef.current = null;
    const currentItems = queue?.items ?? [];
    if (pending.failed || queue === null) {
      alertRef.current?.focus();
    } else if (currentItems.length === 0) {
      emptyRef.current?.focus();
    } else {
      const index = Math.min(pending.itemIndex, currentItems.length - 1);
      listRef.current?.querySelectorAll<HTMLElement>("h2")[index]?.focus();
    }
  }, [loading, queue]);

  const retry = async () => {
    const requestId = ++loadRequestRef.current;
    setLoading(true);
    setActionError(null);
    try {
      const next = await apiFetch<ReviewQueueView>("/api/v1/review");
      if (!mountedRef.current || loadRequestRef.current !== requestId) return;
      pendingFocusRef.current = { itemIndex: 0, failed: false };
      setQueue(normalizeReviewQueue(next));
    } catch {
      if (!mountedRef.current || loadRequestRef.current !== requestId) return;
      pendingFocusRef.current = { itemIndex: 0, failed: true };
      setQueue(null);
    } finally {
      if (mountedRef.current && loadRequestRef.current === requestId) setLoading(false);
    }
  };

  const refreshQueue = async (removedIndex: number) => {
    const requestId = ++loadRequestRef.current;
    try {
      const next = await apiFetch<ReviewQueueView>("/api/v1/review");
      if (!mountedRef.current || loadRequestRef.current !== requestId) return;
      pendingFocusRef.current = { itemIndex: removedIndex, failed: false };
      setQueue(normalizeReviewQueue(next));
    } catch {
      if (!mountedRef.current || loadRequestRef.current !== requestId) return;
      pendingFocusRef.current = { itemIndex: removedIndex, failed: true };
      setQueue(null);
    }
  };

  const markReviewed = async (item: ReviewItemView, removedIndex: number) => {
    const key = itemId(item);
    const completionId = ++completionRequestRef.current;
    setCompletingKey(key);
    setActionError(null);
    try {
      const completion = await apiFetch<ReviewCompletionView>("/api/v1/review/complete", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ source: item.source, itemKey: item.itemKey }),
      });
      if (!mountedRef.current || completionRequestRef.current !== completionId) return;
      setAnnouncement(
        `Marked reviewed. Next review on ${formatManilaDate(completion.nextReviewAt)}.`,
      );
      const loadId = ++loadRequestRef.current;
      try {
        const next = await apiFetch<ReviewQueueView>("/api/v1/review");
        if (
          !mountedRef.current ||
          loadRequestRef.current !== loadId ||
          completionRequestRef.current !== completionId
        ) {
          return;
        }
        pendingFocusRef.current = { itemIndex: removedIndex, failed: false };
        setQueue(normalizeReviewQueue(next));
      } catch {
        if (
          !mountedRef.current ||
          loadRequestRef.current !== loadId ||
          completionRequestRef.current !== completionId
        ) {
          return;
        }
        pendingFocusRef.current = { itemIndex: removedIndex, failed: true };
        setQueue(null);
      }
    } catch {
      if (!mountedRef.current || completionRequestRef.current !== completionId) return;
      setActionError("Couldn't update this review item. Try again.");
    } finally {
      if (mountedRef.current && completionRequestRef.current === completionId) {
        setCompletingKey(null);
      }
    }
  };

  const items = queue?.items ?? [];

  return (
    <div className="flex flex-col gap-5">
      <p role="status" className="sr-only">
        {announcement}
      </p>
      {loading ? (
        <p role="status" className="text-sm text-text-secondary">
          {"Loading today's review…"}
        </p>
      ) : queue === null ? (
        <div
          ref={alertRef}
          role="alert"
          tabIndex={-1}
          className="flex flex-col items-start gap-3 rounded-field outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
        >
          <p className="text-sm text-text-secondary">
            {"Couldn't load today's review. Try again."}
          </p>
          <Button
            type="button"
            variant="outline"
            size="sm"
            className="min-h-11"
            onClick={retry}
          >
            Retry
          </Button>
        </div>
      ) : items.length === 0 ? (
        <EmptyState
          icon={CheckCircle2}
          title={formatReviewEmptyCopy(queue.nextReviewAt)}
          description="You're caught up for now. Keep the loop going with a drill or a study session."
          titleRef={emptyRef}
          titleTabIndex={-1}
          titleClassName="rounded-field outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
          action={
            <>
              <LinkButton
                href="/drills"
                variant="outline"
                size="sm"
                className="min-h-11 w-full justify-center sm:w-auto"
              >
                Open Interview Drills
              </LinkButton>
              <LinkButton
                href="/study"
                variant="outline"
                size="sm"
                className="min-h-11 w-full justify-center sm:w-auto"
              >
                Study next topic
              </LinkButton>
            </>
          }
        />
      ) : (
        <div className="flex flex-col gap-4">
          <div className="flex flex-col gap-1">
            <p className="font-medium text-text-primary">
              {items.length < queue.totalCount
                ? `${items.length} of ${queue.totalCount} due items shown`
                : `${queue.totalCount} due today`}
            </p>
            <p className="text-sm text-text-secondary">{formatReviewBreakdown(queue.counts)}</p>
          </div>
          {!practiceAccess.available && (
            <Link
              href={practiceAccess.href}
              className="tap-link inline-flex min-h-11 w-fit items-center text-sm font-medium text-primary hover:underline"
            >
              {practiceAccess.label}
            </Link>
          )}
          {actionError && (
            <p
              ref={actionErrorRef}
              role="alert"
              tabIndex={-1}
              className="rounded-field text-sm font-medium text-danger outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
            >
              {actionError}
            </p>
          )}
          <ul ref={listRef} aria-label="Due review items" className="flex flex-col gap-3">
            {items.map((item, index) => {
              const key = itemId(item);
              const saving = completingKey === key;
              const suffix = itemAriaSuffix(item);
              const actionVariant = index === 0 ? "default" : "outline";
              const actions: ReactNode[] = [];
              if (item.source === "learning_plan" && item.profileKey && item.competencyKey) {
                actions.push(
                  practiceAccess.available ? (
                    <LinkButton
                      key="practice"
                      href={`/interviews/new?profile=${encodeURIComponent(item.profileKey)}&level=${learningLevel}&mode=learning&competency=${encodeURIComponent(item.competencyKey)}`}
                      variant={actionVariant}
                      size="sm"
                      className="min-h-11 w-full justify-center sm:w-auto"
                      aria-label={`Practice ${suffix}`}
                    >
                      Practice
                    </LinkButton>
                  ) : (
                    <LinkButton
                      key="practice"
                      href={`/drills?view=prep-bank&profile=${encodeURIComponent(item.profileKey)}&competency=${encodeURIComponent(item.competencyKey)}`}
                      variant={actionVariant}
                      size="sm"
                      className="min-h-11 w-full justify-center sm:w-auto"
                      aria-label={`Practice questions ${suffix}`}
                    >
                      Practice questions
                    </LinkButton>
                  ),
                );
                actions.push(
                  <LinkButton
                    key="study"
                    href={`/study?profile=${encodeURIComponent(item.profileKey)}&competency=${encodeURIComponent(item.competencyKey)}`}
                    variant="outline"
                    size="sm"
                    className="min-h-11 w-full justify-center sm:w-auto"
                    aria-label={`Study ${suffix}`}
                  >
                    Study
                  </LinkButton>,
                );
              }
              if (
                (item.source === "quiz_miss" || item.source === "explain_back") &&
                item.studyWorkspaceId &&
                item.studyLessonId
              ) {
                actions.push(
                  <LinkButton
                    key="lesson"
                    href={`/study/${item.studyWorkspaceId}#study-lesson-${item.studyLessonId}`}
                    variant={actionVariant}
                    size="sm"
                    className="min-h-11 w-full justify-center sm:w-auto"
                    aria-label={`Open lesson ${suffix}`}
                  >
                    Open lesson
                  </LinkButton>,
                );
              }
              if (item.source === "prep_bank" && item.profileKey && item.competencyKey) {
                actions.push(
                  <LinkButton
                    key="prep-bank"
                    href={`/drills?profile=${encodeURIComponent(item.profileKey)}&competency=${encodeURIComponent(item.competencyKey)}&question=${encodeURIComponent(item.itemKey)}#prep-bank`}
                    variant={actionVariant}
                    size="sm"
                    className="min-h-11 w-full justify-center sm:w-auto"
                    aria-label={`Open question ${suffix}`}
                  >
                    Open question
                  </LinkButton>,
                );
              }
              if (item.source === "drill" && item.profileKey && item.drillId) {
                actions.push(
                  <LinkButton
                    key="drill"
                    href={`/drills?profile=${encodeURIComponent(item.profileKey)}&drill=${encodeURIComponent(item.drillId)}`}
                    variant={actionVariant}
                    size="sm"
                    className="min-h-11 w-full justify-center sm:w-auto"
                    aria-label={`Open drill ${suffix}`}
                  >
                    Open drill
                  </LinkButton>,
                );
              }
              if (item.source === "glossary") {
                actions.push(
                  <LinkButton
                    key="glossary"
                    href={`/glossary?practice=${encodeURIComponent(item.itemKey)}`}
                    variant={actionVariant}
                    size="sm"
                    className="min-h-11 w-full justify-center sm:w-auto"
                    aria-label={`Practice term ${suffix}`}
                  >
                    Practice term
                  </LinkButton>,
                );
              }
              if (item.source === "coding_attempt" && item.codingChallengeKey) {
                actions.push(
                  <LinkButton
                    key="coding"
                    href={`/coding?challenge=${encodeURIComponent(item.codingChallengeKey)}`}
                    variant={actionVariant}
                    size="sm"
                    className="min-h-11 w-full justify-center sm:w-auto"
                    aria-label={`Open challenge ${suffix}`}
                  >
                    Open challenge
                  </LinkButton>,
                );
              }
              if (item.source === "practice_drill") {
                if (item.practiceDrillId) {
                  actions.push(
                    <LinkButton
                      key="practice-drill"
                      href={`/practice/${item.practiceDrillId}`}
                      variant={actions.length === 0 ? actionVariant : "outline"}
                      size="sm"
                      className="min-h-11 w-full justify-center sm:w-auto"
                      aria-label={`Open practice drill ${suffix}`}
                    >
                      Open practice drill
                    </LinkButton>,
                  );
                }
                if (item.practiceDrillSourceInterviewId) {
                  actions.push(
                    <LinkButton
                      key="report"
                      href={`/interviews/${item.practiceDrillSourceInterviewId}#report-questions`}
                      variant={actions.length === 0 ? actionVariant : "outline"}
                      size="sm"
                      className="min-h-11 w-full justify-center sm:w-auto"
                      aria-label={`Open report ${suffix}`}
                    >
                      Open report
                    </LinkButton>,
                  );
                }
                if (item.practiceDrillSourceJobDescriptionId) {
                  actions.push(
                    <LinkButton
                      key="prep-brief"
                      href={`/job-descriptions/${item.practiceDrillSourceJobDescriptionId}#prep-brief`}
                      variant={actions.length === 0 ? actionVariant : "outline"}
                      size="sm"
                      className="min-h-11 w-full justify-center sm:w-auto"
                      aria-label={`Open prep brief ${suffix}`}
                    >
                      Open prep brief
                    </LinkButton>,
                  );
                }
              }
              return (
                <li
                  key={key}
                  className="flex flex-col gap-3 rounded-tile border border-border bg-surface p-4"
                >
                  <div className="flex flex-col gap-1">
                    <h2
                      tabIndex={-1}
                      className="rounded-field font-heading text-lg leading-snug font-semibold tracking-[-0.02em] text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                    >
                      {renderInlineCode(item.title)}
                    </h2>
                    <p className="text-sm leading-relaxed text-text-secondary">
                      {renderInlineCode(item.description)}
                    </p>
                    <div className="flex flex-wrap items-center gap-x-2 gap-y-1 text-xs text-text-muted">
                      <span className="rounded-full border border-border bg-background px-2 py-0.5 font-medium text-text-secondary">
                        {reviewSourceLabel(item.source)}
                      </span>
                      <span>{itemMeta(item)}</span>
                    </div>
                  </div>
                  <div className="flex flex-wrap items-center gap-2">
                    {actions}
                    <Button
                      type="button"
                      variant={index === 0 && actions.length === 0 ? "default" : "outline"}
                      size="sm"
                      className="min-h-11 w-full justify-center sm:w-auto"
                      disabled={completingKey !== null}
                      onClick={() => markReviewed(item, index)}
                      aria-label={`Mark reviewed ${suffix}`}
                    >
                      {saving ? "Saving…" : "Mark reviewed"}
                    </Button>
                  </div>
                  <ReviewRecallCard
                    key={`${key}:recall`}
                    item={item}
                    ariaSuffix={suffix}
                    onAnnounce={(message) => setAnnouncement(message)}
                    onItemChanged={() => {
                      void refreshQueue(index);
                    }}
                  />
                </li>
              );
            })}
          </ul>
        </div>
      )}
    </div>
  );
}
