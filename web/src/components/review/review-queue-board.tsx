"use client";

import { CheckCircle2, ListChecks } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { type ReactNode, useEffect, useId, useMemo, useRef, useState } from "react";
import { flushSync } from "react-dom";

import { Button, LinkButton } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { ScoreBar } from "@/components/ui/score-bar";
import { StatusPill } from "@/components/ui/status-pill";
import { apiFetch } from "@/lib/api/client";
import type { LearningLevel } from "@/lib/career-profiles/types";
import { formatManilaDate } from "@/lib/dates";
import { loadDrillProgress, type DrillProgress } from "@/lib/drills/progress";
import {
  renderInlineCode,
  stripInlineCodeDelimiters,
} from "@/lib/glossary/inline-code";
import { assignPlanDrills, manilaDayKey, planItemId } from "@/lib/review/plan-drills";
import {
  countReviewSources,
  estimateReviewMinutes,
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
import { cn } from "@/lib/utils";

import {
  ReviewRecallCard,
  reviewRecallAvailable,
  type ReviewRecallNext,
  type ReviewRecallResult,
} from "./review-recall-card";

const focusRing =
  "outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background";

const actionClassName = "min-h-11 w-full justify-center sm:w-auto";

/**
 * Secondary actions sit two to a row on phones, so long labels may wrap inside the button instead
 * of overflowing it. From `sm` they return to single-line, content-width buttons.
 */
const secondaryGridClassName =
  "grid grid-cols-2 gap-2 sm:flex sm:flex-wrap sm:items-center [&>*]:h-auto [&>*]:min-w-0 [&>*]:py-2 [&>*]:text-center [&>*]:whitespace-normal sm:[&>*]:h-11 sm:[&>*]:py-0 sm:[&>*]:whitespace-nowrap [&>*:last-child:nth-child(odd)]:col-span-2";

type DoneState = {
  kind: "reviewed" | "skipped" | "marked";
  message: string;
};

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

/** Links that take the learner to the full tool for this item, in their existing order. */
function itemLinks(
  item: ReviewItemView,
  suffix: string,
  learningLevel: LearningLevel,
  practiceAccess: ReviewPracticeAccess,
  firstVariant: "default" | "outline",
): ReactNode[] {
  const links: ReactNode[] = [];
  const variant = () => (links.length === 0 ? firstVariant : "outline");
  if (item.source === "learning_plan" && item.profileKey && item.competencyKey) {
    // Study leads when there's no in-place recall; a full mock interview is the costlier, secondary step.
    links.push(
      <LinkButton
        key="study"
        href={`/study?profile=${encodeURIComponent(item.profileKey)}&competency=${encodeURIComponent(item.competencyKey)}`}
        variant={variant()}
        size="sm"
        className={actionClassName}
        aria-label={`Study ${suffix}`}
      >
        Study
      </LinkButton>,
    );
    links.push(
      practiceAccess.available ? (
        <LinkButton
          key="practice"
          href={`/interviews/new?profile=${encodeURIComponent(item.profileKey)}&level=${learningLevel}&mode=learning&competency=${encodeURIComponent(item.competencyKey)}`}
          variant="outline"
          size="sm"
          className={actionClassName}
          aria-label={`Mock interview ${suffix}`}
        >
          Mock interview
        </LinkButton>
      ) : (
        <LinkButton
          key="practice"
          href={`/drills?view=prep-bank&profile=${encodeURIComponent(item.profileKey)}&competency=${encodeURIComponent(item.competencyKey)}`}
          variant="outline"
          size="sm"
          className={actionClassName}
          aria-label={`Practice questions ${suffix}`}
        >
          Practice questions
        </LinkButton>
      ),
    );
  }
  if (
    (item.source === "quiz_miss" || item.source === "explain_back") &&
    item.studyWorkspaceId &&
    item.studyLessonId
  ) {
    links.push(
      <LinkButton
        key="lesson"
        href={`/study/${item.studyWorkspaceId}#study-lesson-${item.studyLessonId}`}
        variant={variant()}
        size="sm"
        className={actionClassName}
        aria-label={`Open lesson ${suffix}`}
      >
        Open lesson
      </LinkButton>,
    );
  }
  if (item.source === "prep_bank" && item.profileKey && item.competencyKey) {
    links.push(
      <LinkButton
        key="prep-bank"
        href={`/drills?profile=${encodeURIComponent(item.profileKey)}&competency=${encodeURIComponent(item.competencyKey)}&question=${encodeURIComponent(item.itemKey)}#prep-bank`}
        variant={variant()}
        size="sm"
        className={actionClassName}
        aria-label={`Open question ${suffix}`}
      >
        Open question
      </LinkButton>,
    );
  }
  if (item.source === "drill" && item.profileKey && item.drillId) {
    links.push(
      <LinkButton
        key="drill"
        href={`/drills?profile=${encodeURIComponent(item.profileKey)}&drill=${encodeURIComponent(item.drillId)}`}
        variant={variant()}
        size="sm"
        className={actionClassName}
        aria-label={`Open drill ${suffix}`}
      >
        Open drill
      </LinkButton>,
    );
  }
  if (item.source === "glossary") {
    links.push(
      <LinkButton
        key="glossary"
        href={`/glossary?practice=${encodeURIComponent(item.itemKey)}`}
        variant={variant()}
        size="sm"
        className={actionClassName}
        aria-label={`Open in glossary ${suffix}`}
      >
        Open in glossary
      </LinkButton>,
    );
  }
  if (item.source === "coding_attempt" && item.codingChallengeKey) {
    links.push(
      <LinkButton
        key="coding"
        href={`/coding?challenge=${encodeURIComponent(item.codingChallengeKey)}&from=review`}
        variant={variant()}
        size="sm"
        className={actionClassName}
        aria-label={`Open challenge ${suffix}`}
      >
        Open challenge
      </LinkButton>,
    );
  }
  if (item.source === "practice_drill") {
    if (item.practiceDrillId) {
      links.push(
        <LinkButton
          key="practice-drill"
          href={`/practice/${item.practiceDrillId}`}
          variant={variant()}
          size="sm"
          className={actionClassName}
          aria-label={`Open practice drill ${suffix}`}
        >
          Open practice drill
        </LinkButton>,
      );
    }
    if (item.practiceDrillSourceInterviewId) {
      links.push(
        <LinkButton
          key="report"
          href={`/interviews/${item.practiceDrillSourceInterviewId}#report-questions`}
          variant={variant()}
          size="sm"
          className={actionClassName}
          aria-label={`Open report ${suffix}`}
        >
          Open report
        </LinkButton>,
      );
    }
    if (item.practiceDrillSourceJobDescriptionId) {
      links.push(
        <LinkButton
          key="prep-brief"
          href={`/job-descriptions/${item.practiceDrillSourceJobDescriptionId}#prep-brief`}
          variant={variant()}
          size="sm"
          className={actionClassName}
          aria-label={`Open prep brief ${suffix}`}
        >
          Open prep brief
        </LinkButton>,
      );
    }
  }
  return links;
}

function ReviewItemCard({
  item,
  current,
  done,
  learningLevel,
  practiceAccess,
  actionBusy,
  planDrillId,
  next,
  onSkip,
  onMarkReviewed,
  onReviewed,
  onAnnounce,
}: {
  item: ReviewItemView;
  current: boolean;
  done: DoneState | undefined;
  learningLevel: LearningLevel;
  practiceAccess: ReviewPracticeAccess;
  actionBusy: string | null;
  /** For a Learning Plan item, the drill picked for this session (null: none eligible). */
  planDrillId: string | null | undefined;
  next: ReviewRecallNext;
  onSkip: () => void;
  onMarkReviewed: () => void;
  onReviewed: (result: ReviewRecallResult) => void;
  onAnnounce: (message: string) => void;
}) {
  const [open, setOpen] = useState(false);
  // Once opened, the recall card stays mounted while hidden, so a typed answer isn't lost.
  const [opened, setOpened] = useState(false);
  // A finished card shrinks to one line once its panel is closed; "Show" brings it back.
  const [reopened, setReopened] = useState(false);
  const headingRef = useRef<HTMLHeadingElement | null>(null);
  const reopenRef = useRef<HTMLButtonElement | null>(null);
  const panelId = useId();
  const suffix = itemAriaSuffix(item);
  const key = itemId(item);
  const hasRecall = reviewRecallAvailable(item, planDrillId);
  const skipped = done?.kind === "skipped";
  const firstVariant = current && !done ? "default" : "outline";
  const saving = actionBusy === key;
  const busy = actionBusy !== null;
  const collapsed = done !== undefined && !open && !reopened;
  // Collapse before focus moves, so the browser scrolls against the final layout.
  const collapse = () =>
    flushSync(() => {
      setOpen(false);
      setReopened(false);
    });

  const actions: ReactNode[] = [];
  const practiceLabel = item.source === "glossary" ? "Practice term" : "Practice question";
  if (hasRecall && !skipped) {
    actions.push(
      <Button
        key="practice-question"
        type="button"
        variant={open ? "ghost" : firstVariant}
        size="sm"
        className={actionClassName}
        aria-label={`${open ? "Hide practice" : practiceLabel} ${suffix}`}
        aria-expanded={open}
        aria-controls={panelId}
        onClick={() => {
          if (open && done) {
            collapse();
            reopenRef.current?.focus();
          } else {
            setOpened(true);
            setOpen((value) => !value);
          }
        }}
      >
        {open ? "Hide practice" : practiceLabel}
      </Button>,
    );
  }
  if (!skipped) {
    actions.push(
      ...itemLinks(item, suffix, learningLevel, practiceAccess, hasRecall ? "outline" : firstVariant),
    );
  }
  if (!done) {
    const isPlan = item.source === "learning_plan";
    const label = isPlan ? "Mark reviewed" : "Skip for today";
    actions.push(
      <Button
        key="secondary"
        type="button"
        // Mark reviewed clears a plan item without recall, so it stays a quiet, text-style action.
        variant={isPlan ? "ghost" : "outline"}
        size="sm"
        className={cn(actionClassName, "aria-disabled:cursor-not-allowed")}
        aria-disabled={busy || undefined}
        onClick={() => {
          if (busy) return;
          if (isPlan) onMarkReviewed();
          else onSkip();
        }}
        aria-label={`${label} ${suffix}`}
      >
        {saving ? "Saving…" : label}
      </Button>,
    );
  }

  const heading = (
    <h2
      ref={headingRef}
      tabIndex={-1}
      className={cn(
        "rounded-field font-heading leading-snug font-semibold tracking-[-0.02em] text-text-primary",
        collapsed ? "text-base" : "text-lg",
        item.source === "prep_bank" && "line-clamp-2",
        focusRing,
      )}
    >
      {renderInlineCode(item.title)}
    </h2>
  );
  const status = done && (
    <StatusPill tone={skipped ? "neutral" : "success"}>{skipped ? "Skipped" : "Done"}</StatusPill>
  );

  if (collapsed) {
    return (
      <li className="flex flex-wrap items-center gap-x-3 gap-y-1 rounded-tile border border-border bg-surface px-4 py-2">
        {heading}
        {status}
        <p className="min-w-0 flex-1 text-sm text-text-secondary">{done.message}</p>
        {/* A skipped card has nothing left to open. */}
        {!skipped && (
          <Button
            ref={reopenRef}
            type="button"
            variant="ghost"
            size="sm"
            className="min-h-11"
            aria-label={`Show ${suffix}`}
            aria-expanded={false}
            onClick={() => {
              flushSync(() => setReopened(true));
              headingRef.current?.focus();
            }}
          >
            Show
          </Button>
        )}
      </li>
    );
  }

  return (
    <li
      className={cn(
        "flex flex-col gap-3 rounded-tile border bg-surface p-4",
        current && !done ? "border-primary/40" : "border-border",
      )}
    >
      <div className="flex flex-col gap-1">
        {heading}
        {!done && (
          <p className="text-sm leading-relaxed text-text-secondary">
            {renderInlineCode(item.description)}
          </p>
        )}
        <div className="flex flex-wrap items-center gap-x-2 gap-y-1 text-xs text-text-muted">
          <span className="rounded-full border border-border bg-background px-2 py-0.5 font-medium text-text-secondary">
            {reviewSourceLabel(item.source)}
          </span>
          {status}
          <span>{itemMeta(item)}</span>
        </div>
        {/* After a recall the open panel shows the saved rating; once closed, the card shows it here. */}
        {done && (done.kind !== "reviewed" || !open) && (
          <p className="text-sm text-text-secondary">{done.message}</p>
        )}
      </div>
      {actions.length > 0 && (
        <div
          data-review-actions=""
          className="flex flex-col gap-2 sm:flex-row sm:flex-wrap sm:items-center"
        >
          {actions[0]}
          {actions.length > 1 && <div className={secondaryGridClassName}>{actions.slice(1)}</div>}
        </div>
      )}
      {hasRecall && !skipped && (
        <div id={panelId} hidden={!open}>
          {(open || (opened && !done)) && (
            <ReviewRecallCard
              item={item}
              ariaSuffix={suffix}
              planDrillId={planDrillId}
              next={{
                label: next.label,
                onNext: () => {
                  collapse();
                  next.onNext();
                },
              }}
              onReviewed={onReviewed}
              onAnnounce={onAnnounce}
            />
          )}
        </div>
      )}
    </li>
  );
}

export function ReviewQueueBoard({
  initialQueue,
  loadFailed,
  learningLevel,
  practiceAccess,
  initialDrillProgress = null,
}: {
  initialQueue: ReviewQueueView | null;
  loadFailed: boolean;
  learningLevel: LearningLevel;
  practiceAccess: ReviewPracticeAccess;
  /** Saved drill ratings, used to pick each Learning Plan item's drill; null when unavailable. */
  initialDrillProgress?: DrillProgress | null;
}) {
  const router = useRouter();
  const [queue, setQueue] = useState<ReviewQueueView | null>(() =>
    loadFailed || !initialQueue ? null : normalizeReviewQueue(initialQueue),
  );
  const [drillProgress, setDrillProgress] = useState<DrillProgress | null>(initialDrillProgress);
  const [loading, setLoading] = useState(false);
  const [actionBusy, setActionBusy] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [announcement, setAnnouncement] = useState("");
  const [done, setDone] = useState<Record<string, DoneState>>({});
  const loadRequestRef = useRef(0);
  const actionRequestRef = useRef(0);
  const mountedRef = useRef(true);
  const listRef = useRef<HTMLUListElement | null>(null);
  const emptyRef = useRef<HTMLHeadingElement | null>(null);
  const alertRef = useRef<HTMLDivElement | null>(null);
  const completeRef = useRef<HTMLHeadingElement | null>(null);
  const actionErrorRef = useRef<HTMLParagraphElement | null>(null);
  const pendingFocusRef = useRef<
    { kind: "item"; index: number } | { kind: "complete" } | { kind: "reload"; failed: boolean } | null
  >(null);

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
      loadRequestRef.current += 1;
      actionRequestRef.current += 1;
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
    if (pending.kind === "complete") {
      completeRef.current?.focus();
      return;
    }
    if (pending.kind === "item") {
      listRef.current?.querySelectorAll<HTMLElement>("h2")[pending.index]?.focus();
      return;
    }
    if (pending.failed || queue === null) {
      alertRef.current?.focus();
    } else if ((queue.items ?? []).length === 0) {
      emptyRef.current?.focus();
    } else {
      listRef.current?.querySelectorAll<HTMLElement>("h2")[0]?.focus();
    }
  }, [loading, queue, done]);

  const reload = async () => {
    const requestId = ++loadRequestRef.current;
    actionRequestRef.current += 1;
    setLoading(true);
    setActionError(null);
    setActionBusy(null);
    try {
      const next = normalizeReviewQueue(await apiFetch<ReviewQueueView>("/api/v1/review"));
      // Fresh ratings for picking plan drills, so a drill rated earlier today isn't picked again.
      const progress = next.items.some((item) => item.source === "learning_plan")
        ? await loadDrillProgress().catch(() => null)
        : drillProgress;
      if (!mountedRef.current || loadRequestRef.current !== requestId) return;
      pendingFocusRef.current = { kind: "reload", failed: false };
      setDone({});
      setDrillProgress(progress);
      setQueue(next);
    } catch {
      if (!mountedRef.current || loadRequestRef.current !== requestId) return;
      pendingFocusRef.current = { kind: "reload", failed: true };
      setDone({});
      setQueue(null);
    } finally {
      if (mountedRef.current && loadRequestRef.current === requestId) setLoading(false);
    }
  };

  const items = useMemo(() => queue?.items ?? [], [queue]);
  const today = queue?.today || manilaDayKey(new Date()) || "";
  const planDrills = useMemo(
    () => assignPlanDrills(items, drillProgress, today, learningLevel),
    [items, drillProgress, today, learningLevel],
  );
  const planDrillFor = (item: ReviewItemView): string | null | undefined =>
    item.source === "learning_plan" ? (planDrills[planItemId(item)] ?? null) : undefined;

  /** Index of the next item still to do after `fromIndex`, wrapping to earlier items. */
  const nextPendingIndex = (doneAfter: Record<string, DoneState>, fromIndex: number): number | null => {
    for (let offset = 1; offset <= items.length; offset += 1) {
      const index = (fromIndex + offset) % items.length;
      if (!doneAfter[itemId(items[index])]) return index;
    }
    return null;
  };

  const markDone = (item: ReviewItemView, index: number, state: DoneState, moveFocus: boolean) => {
    setDone((previous) => {
      const nextDone = { ...previous, [itemId(item)]: state };
      if (moveFocus) {
        const nextIndex = nextPendingIndex(nextDone, index);
        pendingFocusRef.current =
          nextIndex === null ? { kind: "complete" } : { kind: "item", index: nextIndex };
      }
      return nextDone;
    });
    // Back restores the page as first loaded; this drops that copy. The list on screen stays put.
    router.refresh();
  };

  const postAction = async (
    item: ReviewItemView,
    index: number,
    body: Record<string, string>,
    kind: "skipped" | "marked",
  ) => {
    const key = itemId(item);
    const requestId = ++actionRequestRef.current;
    setActionBusy(key);
    setActionError(null);
    try {
      const completion = await apiFetch<ReviewCompletionView>("/api/v1/review/complete", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ source: item.source, itemKey: item.itemKey, ...body }),
      });
      if (!mountedRef.current || actionRequestRef.current !== requestId) return;
      const date = formatManilaDate(completion.nextReviewAt);
      const message =
        kind === "skipped"
          ? `Skipped for today. Back on ${date}.`
          : `Marked reviewed. Next review on ${date}.`;
      setAnnouncement(message);
      markDone(item, index, { kind, message }, true);
    } catch {
      if (!mountedRef.current || actionRequestRef.current !== requestId) return;
      setActionError("Couldn't update this review item. Try again.");
    } finally {
      if (mountedRef.current && actionRequestRef.current === requestId) setActionBusy(null);
    }
  };

  /** The "Next item" control: focus moves to the next open item's primary action, or to the summary. */
  const focusNextItem = (fromIndex: number) => {
    const nextIndex = nextPendingIndex(done, fromIndex);
    if (nextIndex === null) {
      completeRef.current?.focus();
      return;
    }
    const card = listRef.current?.children[nextIndex] as HTMLElement | undefined;
    const target =
      card?.querySelector<HTMLElement>("[data-review-actions] a, [data-review-actions] button") ??
      card?.querySelector<HTMLElement>("h2");
    target?.focus();
  };

  const handledCount = items.filter((item) => done[itemId(item)]).length;
  const ratedCount = items.filter((item) => done[itemId(item)]?.kind === "reviewed").length;
  const markedCount = items.filter((item) => done[itemId(item)]?.kind === "marked").length;
  const skippedCount = items.filter((item) => done[itemId(item)]?.kind === "skipped").length;
  const handledParts = [
    ratedCount > 0 ? `${ratedCount} rated` : null,
    markedCount > 0 ? `${markedCount} marked reviewed` : null,
    skippedCount > 0 ? `${skippedCount} skipped` : null,
  ].filter((part): part is string => part !== null);
  const allDone = items.length > 0 && handledCount === items.length;
  const currentIndex = items.findIndex((item) => !done[itemId(item)]);
  const pendingItems = items.filter((item) => !done[itemId(item)]);
  // A Learning Plan item with in-place recall is one drill recall.
  const estimate = pendingItems.every((item) => reviewRecallAvailable(item, planDrillFor(item)))
    ? estimateReviewMinutes(
        pendingItems.map((item) => (item.source === "learning_plan" ? { source: "drill" } : item)),
      )
    : null;
  const remainingDue = queue ? Math.max(queue.totalCount - items.length, 0) : 0;
  const dueLeft = queue ? Math.max(queue.totalCount - handledCount, 0) : 0;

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
          className={cn("flex flex-col items-start gap-3 rounded-field", focusRing)}
        >
          <p className="text-sm text-text-secondary">
            {"Couldn't load today's review. Try again."}
          </p>
          <Button
            type="button"
            variant="outline"
            size="sm"
            className="min-h-11"
            onClick={reload}
          >
            Retry
          </Button>
        </div>
      ) : items.length === 0 ? (
        queue.hasReviewHistory === false ? (
          <EmptyState
            icon={ListChecks}
            title="Start your review queue"
            description="Rate a drill, Prep Bank question or term to start your review queue. Items come back here on a spaced schedule."
            titleRef={emptyRef}
            titleTabIndex={-1}
            titleClassName={cn("rounded-field", focusRing)}
            action={
              <LinkButton
                href="/drills"
                size="sm"
                className="min-h-11 w-full justify-center sm:w-auto"
              >
                Open Interview Drills
              </LinkButton>
            }
          />
        ) : (
          <EmptyState
            icon={CheckCircle2}
            title={formatReviewEmptyCopy(queue.nextReviewAt)}
            description="You're caught up for now. Keep the loop going with a drill or a study session."
            titleRef={emptyRef}
            titleTabIndex={-1}
            titleClassName={cn("rounded-field", focusRing)}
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
        )
      ) : (
        <div className="flex flex-col gap-4">
          <div className="flex flex-col gap-2">
            <div className="flex flex-wrap items-baseline justify-between gap-x-3 gap-y-1">
              <p className="font-medium text-text-primary">
                {allDone
                  ? `All ${items.length} ${items.length === 1 ? "item" : "items"} handled`
                  : `${handledCount} of ${items.length} handled`}
                {handledParts.length > 0 && (
                  <span className="font-normal text-text-secondary">{` (${handledParts.join(" · ")})`}</span>
                )}
                {!allDone && estimate !== null && (
                  <span className="font-normal text-text-secondary">{` · about ${estimate} min left`}</span>
                )}
              </p>
              <p className="text-sm text-text-secondary">
                {remainingDue > 0
                  ? `${dueLeft} due today · showing ${items.length}`
                  : `${dueLeft} due today`}
              </p>
            </div>
            <ScoreBar value={handledCount} max={items.length} />
            {/* The breakdown describes the items shown, not every item due. */}
            <p className="text-sm text-text-secondary">
              {remainingDue > 0
                ? `This session: ${formatReviewBreakdown(countReviewSources(items))}`
                : formatReviewBreakdown(countReviewSources(items))}
            </p>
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
              className={cn("rounded-field text-sm font-medium text-danger", focusRing)}
            >
              {actionError}
            </p>
          )}
          {allDone && (
            <section
              aria-labelledby="review-session-complete"
              className="flex flex-col items-start gap-3 rounded-tile border border-success/30 bg-success/10 p-4"
            >
              <h2
                id="review-session-complete"
                ref={completeRef}
                tabIndex={-1}
                className={cn(
                  "rounded-field font-heading text-lg font-semibold tracking-[-0.02em] text-text-primary",
                  focusRing,
                )}
              >
                Review session done
              </h2>
              <p className="text-sm text-text-secondary">
                {remainingDue > 0
                  ? `${remainingDue} more ${remainingDue === 1 ? "item is" : "items are"} due today.`
                  : "Nothing else is due today. Rated items come back on their next review date."}
              </p>
              {remainingDue > 0 ? (
                <Button type="button" size="sm" className="min-h-11" onClick={reload}>
                  Load next items
                </Button>
              ) : (
                <LinkButton href="/drills" variant="outline" size="sm" className="min-h-11">
                  Open Interview Drills
                </LinkButton>
              )}
            </section>
          )}
          <ul ref={listRef} aria-label="Due review items" className="flex flex-col gap-3">
            {items.map((item, index) => {
              const key = itemId(item);
              return (
                <ReviewItemCard
                  key={key}
                  item={item}
                  current={index === currentIndex}
                  done={done[key]}
                  learningLevel={learningLevel}
                  practiceAccess={practiceAccess}
                  actionBusy={actionBusy}
                  planDrillId={planDrillFor(item)}
                  next={{
                    label: items.some(
                      (other, otherIndex) => otherIndex !== index && !done[itemId(other)],
                    )
                      ? "Next item"
                      : "Finish review",
                    onNext: () => focusNextItem(index),
                  }}
                  onSkip={() => {
                    void postAction(item, index, { outcome: "skip" }, "skipped");
                  }}
                  onMarkReviewed={() => {
                    void postAction(item, index, {}, "marked");
                  }}
                  onReviewed={(result) => {
                    markDone(item, index, { kind: "reviewed", message: result.message }, false);
                  }}
                  onAnnounce={setAnnouncement}
                />
              );
            })}
          </ul>
        </div>
      )}
    </div>
  );
}
