"use client";

import { Bookmark, BookmarkCheck, ChevronRight, ExternalLink, Lightbulb } from "lucide-react";
import { useEffect, useRef, useState, type Dispatch, type SetStateAction } from "react";

import { ReportProblem } from "@/components/content/report-problem";
import { AnswerCoachPanel } from "@/components/answer-coach/answer-coach-panel";
import { RevealRow, SkipToAnswer } from "@/components/drills/answer-first";
import {
  checklistSuggestion,
  KeyPointsChecklist,
  toggleChecklist,
  type ChecklistState,
} from "@/components/drills/key-points-checklist";
import { MissNote, missNoteText } from "@/components/drills/miss-note";
import { useAiAccess } from "@/components/ai/ai-access-provider";
import { FinishBlock } from "@/components/drills/finish-block";
import { GlossaryText } from "@/components/drills/glossary-text";
import { GroundedExplainer } from "@/components/explainer/grounded-explainer";
import { profileSampleLanguage } from "@/components/markdown/code-samples";
import { MarkdownView } from "@/components/markdown/markdown-view";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader } from "@/components/ui/card";
import { StatusPill } from "@/components/ui/status-pill";
import { aiErrorMessage, isKeyStateError } from "@/lib/api/ai-errors";
import { ApiError } from "@/lib/api/errors";
import { requestAnswerCoachFeedback } from "@/lib/answer-coach/client";
import { answerCoachEvaluationKey } from "@/lib/answer-coach/types";
import { useAnswerCoachEvaluations } from "@/lib/answer-coach/use-evaluations";
import { requestPrepBankExplainer } from "@/lib/explainer/client";
import {
  inlineCodeHeadingClassName,
  renderInlineCode,
  stripInlineCodeDelimiters,
} from "@/lib/glossary/inline-code";
import { nextPractice, returnSentence, reviewReturn } from "@/lib/drills/next-weak";
import { startItem } from "@/lib/drills/start-item";
import { loadPrepBankProgress, savePrepBankProgress } from "@/lib/prep-bank/progress";
import {
  EMPTY_PREP_BANK_PROGRESS_ENTRY,
  PrepBankDraftMaxLength,
  prepBankStatus,
  prepBankStatusLabel,
  prepBankStatusTone,
  type PrepBank,
  type PrepBankProgress,
  type PrepBankProgressEntry,
  type PrepBankProgressInput,
  type PrepBankRating,
  type PrepBankStatus,
} from "@/lib/prep-bank/types";
import { isLearningLevel } from "@/lib/career-profiles/types";
import { readDraft, writeDraft } from "@/lib/unsaved-drafts";
import { useUnsavedChanges } from "@/lib/use-unsaved-changes";
import { cn } from "@/lib/utils";

import { useWideLayout } from "./use-wide-layout";

const levelFilters = ["all", "junior", "mid", "senior", "architect"] as const;
type LevelFilter = (typeof levelFilters)[number];

function isLevelFilter(value: unknown): value is LevelFilter {
  return typeof value === "string" && (levelFilters as readonly string[]).includes(value);
}

function levelChoiceKey(accountKey: string): string {
  return `prep-bank-level:${accountKey}`;
}

const prepRatingLabels = ["Needs practice", "Got it"] as const;
const prepRatingValues: readonly PrepBankRating[] = ["needs-practice", "got-it"];

/**
 * Splits "Dimension names: sentence. Sentence." into the dimension label and the
 * sentences the interviewer listens for, which become the "I covered this" checklist.
 */
export function rubricSignalParts(signal: string): { dimensions: string | null; points: string[] } {
  const colon = signal.indexOf(":");
  const dimensions = colon > 0 ? signal.slice(0, colon).trim() : null;
  const body = (colon > 0 ? signal.slice(colon + 1) : signal).trim();
  const points = body
    .split(/(?<=[.!?])\s+(?=[A-Z0-9`"(])/)
    .map((sentence) => sentence.trim())
    .filter((sentence) => sentence.length > 0);
  return { dimensions: dimensions || null, points };
}

const statusFilters: readonly ("all" | PrepBankStatus)[] = [
  "all",
  "not-practiced",
  "needs-review",
  "strong",
];

const statusFilterLabels: Record<"all" | PrepBankStatus, string> = {
  all: "All statuses",
  "not-practiced": "Not practiced",
  "needs-review": "Needs practice",
  strong: "Got it",
};

type ProgressState = "loading" | "ready" | "error";

/** Typed answers not yet saved, by Career Profile key, then question id. */
export type PrepDrafts = Record<string, Record<string, string>>;

type ActionSection = "draft" | "saved" | "rating";

type ActionError = {
  questionId: string;
  section: ActionSection;
  message: string;
};

const actionErrorMessages: Record<ActionSection, string> = {
  draft: "Couldn't save your draft. Try again.",
  saved: "Couldn't update your bookmarks. Try again.",
  rating: "Couldn't save your rating. Try again.",
};

function levelLabel(level: string): string {
  const normalized = level.toLowerCase();
  if (isLearningLevel(normalized)) {
    return normalized[0].toUpperCase() + normalized.slice(1);
  }
  return level;
}

function resolveInitialPrefill(
  bank: PrepBank,
  competencyKey: string | null,
  questionId: string | null,
): { competency: string; selectedId: string | null } {
  const competencyKeys = bank.items.map((item) => item.competencyKey);
  const competency = competencyKey && competencyKeys.includes(competencyKey) ? competencyKey : "all";
  const matching = bank.items.filter(
    (item) => competency === "all" || item.competencyKey === competency,
  );
  const selectedId =
    questionId && matching.some((item) => item.id === questionId) ? questionId : null;
  return { competency, selectedId };
}

export function PrepBankPanel({
  profileName,
  bank,
  loading,
  error,
  onRetry,
  initialCompetencyKey = null,
  initialQuestionId = null,
  onInitialPrefillApplied,
  defaultLevel = null,
  accountKey = null,
  draftStore,
}: {
  profileName: string;
  bank: PrepBank | null;
  loading: boolean;
  error: string | null;
  onRetry: () => void;
  initialCompetencyKey?: string | null;
  initialQuestionId?: string | null;
  onInitialPrefillApplied?: () => void;
  /** The learner's default target level; the level filter starts there when it has questions. */
  defaultLevel?: string | null;
  /** Scopes the remembered level choice to the signed-in account for this tab. */
  accountKey?: string | null;
  /** Lets typed answers outlive this panel, which is remounted on a profile switch. */
  draftStore?: {
    profileKey: string;
    drafts: PrepDrafts;
    setDrafts: Dispatch<SetStateAction<PrepDrafts>>;
  };
}) {
  const initialPending =
    initialCompetencyKey || initialQuestionId
      ? { competencyKey: initialCompetencyKey, questionId: initialQuestionId }
      : null;
  const initialResolved =
    bank && initialPending
      ? resolveInitialPrefill(bank, initialPending.competencyKey, initialPending.questionId)
      : null;
  const prefillTargetKey =
    initialCompetencyKey || initialQuestionId
      ? `${initialCompetencyKey ?? ""}\0${initialQuestionId ?? ""}`
      : null;
  const lastPrefillTargetRef = useRef(prefillTargetKey);
  const [ownDrafts, setOwnDrafts] = useState<PrepDrafts>({});
  const allDrafts = draftStore?.drafts ?? ownDrafts;
  const setAllDrafts = draftStore?.setDrafts ?? setOwnDrafts;
  const draftProfileKey = draftStore?.profileKey ?? bank?.profileKey ?? "";
  const drafts = allDrafts[draftProfileKey] ?? {};
  const wideLayout = useWideLayout();
  const [filtersOpen, setFiltersOpen] = useState(false);
  const [listOpen, setListOpen] = useState(false);
  // null until the learner (or a deep link) picks a level; the default level applies until then.
  const [levelChoice, setLevelChoice] = useState<LevelFilter | null>(() =>
    initialResolved ? "all" : null,
  );
  const [checklists, setChecklists] = useState<Record<string, ChecklistState>>({});
  const [competencyFilter, setCompetencyFilter] = useState(initialResolved?.competency ?? "all");
  const [statusFilter, setStatusFilter] = useState<"all" | PrepBankStatus>("all");
  const [savedOnly, setSavedOnly] = useState(false);
  const [selectedId, setSelectedId] = useState<string | null>(initialResolved?.selectedId ?? null);
  // True until the start rule has chosen a question, or the learner has.
  const [starting, setStarting] = useState(true);
  const [revealedId, setRevealedId] = useState<string | null>(null);
  const [pendingPrefill, setPendingPrefill] = useState(
    initialResolved || !initialPending ? null : initialPending,
  );
  const [mountPrefillResolved] = useState(initialResolved !== null);
  const [openedFromDeepLink] = useState(initialPending !== null);
  const notifiedMountPrefill = useRef(false);
  const [progress, setProgress] = useState<PrepBankProgress>({});
  const [progressState, setProgressState] = useState<ProgressState>("loading");
  const [progressReloadToken, setProgressReloadToken] = useState(0);
  const [pendingIds, setPendingIds] = useState<ReadonlySet<string>>(() => new Set());
  const [actionError, setActionError] = useState<ActionError | null>(null);
  const [announcement, setAnnouncement] = useState<string | null>(null);
  const coach = useAnswerCoachEvaluations();
  const { refreshAiAccess } = useAiAccess();
  const [coachPendingKey, setCoachPendingKey] = useState<string | null>(null);
  const [coachError, setCoachError] = useState<{ questionId: string; message: string } | null>(null);
  const coachAttemptsRef = useRef<Record<string, { answerText: string; answerId: string }>>({});
  const selectedIdRef = useRef<string | null>(null);
  const revealedHeadingRef = useRef<HTMLHeadingElement>(null);
  const revealButtonRef = useRef<HTMLButtonElement>(null);
  const pendingRevealFocusRef = useRef<"revealed-heading" | "reveal-button" | null>(null);
  const questionHeadingRef = useRef<HTMLHeadingElement>(null);
  const pendingQuestionFocusRef = useRef(false);
  const mountedRef = useRef(true);
  // The rating saved since the answer was last revealed; it ends this practice loop.
  const [attempt, setAttempt] = useState<{
    id: string;
    rating: PrepBankRating;
    returns: string | null;
  } | null>(null);
  const [ratedThisVisit, setRatedThisVisit] = useState<ReadonlySet<string>>(() => new Set());
  const ratingSectionRef = useRef<HTMLElement>(null);
  const nextFocusRef = useRef<HTMLElement>(null);
  const ratedFromRef = useRef<Element | null>(null);
  const needsPracticeRef = useRef<HTMLButtonElement>(null);
  const clearedFromRef = useRef<Element | null>(null);

  const items = bank?.items ?? [];
  const ready = progressState === "ready";
  const levelHasItems = (level: LevelFilter) =>
    level === "all" || items.some((item) => item.level === level);
  const normalizedDefaultLevel = defaultLevel?.trim().toLowerCase() ?? null;
  const defaultLevelFilter: LevelFilter | null =
    isLevelFilter(normalizedDefaultLevel) &&
    normalizedDefaultLevel !== "all" &&
    levelHasItems(normalizedDefaultLevel)
      ? normalizedDefaultLevel
      : null;
  const levelFilter: LevelFilter =
    levelChoice !== null && levelHasItems(levelChoice)
      ? levelChoice
      : (defaultLevelFilter ?? "all");
  const levelFromDefault = levelChoice === null && defaultLevelFilter !== null;

  const entryFor = (questionId: string): PrepBankProgressEntry =>
    (bank ? (progress[bank.profileKey]?.[questionId] ?? EMPTY_PREP_BANK_PROGRESS_ENTRY) : EMPTY_PREP_BANK_PROGRESS_ENTRY);

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
    };
  }, []);

  // An explicit level choice from earlier in this tab wins over the default level, unless a
  // deep link opened the panel on a specific competency or question.
  useEffect(() => {
    if (!accountKey || openedFromDeepLink) return;
    const stored = readDraft<unknown>(levelChoiceKey(accountKey));
    if (!isLevelFilter(stored)) return;
    let cancelled = false;
    queueMicrotask(() => {
      if (!cancelled) setLevelChoice((current) => current ?? stored);
    });
    return () => {
      cancelled = true;
    };
  }, [accountKey, openedFromDeepLink]);

  useEffect(() => {
    if (prefillTargetKey === lastPrefillTargetRef.current) return;
    lastPrefillTargetRef.current = prefillTargetKey;
    setPendingPrefill(
      initialCompetencyKey || initialQuestionId
        ? { competencyKey: initialCompetencyKey, questionId: initialQuestionId }
        : null,
    );
  }, [initialCompetencyKey, initialQuestionId, prefillTargetKey]);

  useEffect(() => {
    if (!mountPrefillResolved || notifiedMountPrefill.current) return;
    notifiedMountPrefill.current = true;
    onInitialPrefillApplied?.();
  }, [mountPrefillResolved, onInitialPrefillApplied]);

  useEffect(() => {
    if (!pendingPrefill || !bank) return;
    let cancelled = false;
    queueMicrotask(() => {
      if (cancelled) return;
      const resolved = resolveInitialPrefill(
        bank,
        pendingPrefill.competencyKey,
        pendingPrefill.questionId,
      );
      setLevelChoice("all");
      setCompetencyFilter(resolved.competency);
      setSelectedId(resolved.selectedId);
      setStarting(true);
      setRevealedId(null);
      setPendingPrefill(null);
      onInitialPrefillApplied?.();
    });

    return () => {
      cancelled = true;
    };
  }, [bank, pendingPrefill, onInitialPrefillApplied]);

  useEffect(() => {
    let cancelled = false;
    loadPrepBankProgress()
      .then((loaded) => {
        if (cancelled) return;
        setProgress(loaded);
        setProgressState("ready");
      })
      .catch(() => {
        if (cancelled) return;
        setProgressState("error");
      });

    return () => {
      cancelled = true;
    };
  }, [progressReloadToken]);

  const competencyOptions = items.reduce<{ key: string; displayName: string }[]>((options, item) => {
    if (!options.some((option) => option.key === item.competencyKey)) {
      options.push({
        key: item.competencyKey,
        displayName: item.competencyDisplayName || item.competencyKey,
      });
    }
    return options;
  }, []);
  const hasArchitect = items.some((item) => item.level === "architect");
  const scopedItems = items.filter(
    (item) =>
      (levelFilter === "all" || item.level === levelFilter) &&
      (competencyFilter === "all" || item.competencyKey === competencyFilter),
  );
  const savedScopedItems = scopedItems.filter((item) => !savedOnly || entryFor(item.id).saved);
  const statusCounts: Record<"all" | PrepBankStatus, number> = {
    all: savedScopedItems.length,
    "not-practiced": 0,
    "needs-review": 0,
    strong: 0,
  };
  for (const item of savedScopedItems) {
    statusCounts[prepBankStatus(entryFor(item.id).rating)] += 1;
  }
  // The question just rated stays listed, so a status filter cannot pull away its finish block.
  const filteredItems = savedScopedItems.filter(
    (item) =>
      statusFilter === "all" ||
      item.id === attempt?.id ||
      prepBankStatus(entryFor(item.id).rating) === statusFilter,
  );
  // The question typed in last, so its answer is in view.
  const lastTypedId = Object.keys(drafts).at(-1);
  const selected = starting
    ? startItem(filteredItems, {
        openId: selectedId,
        hasDraft: (questionId) => questionId === lastTypedId,
        ratingOf: ready ? (questionId) => entryFor(questionId).rating : null,
      })
    : (filteredItems.find((item) => item.id === selectedId) ?? filteredItems[0] ?? null);
  const select = (questionId: string | null) => {
    setStarting(false);
    setSelectedId(questionId);
  };
  if (starting && bank && !pendingPrefill && progressState !== "loading") {
    select(selected?.id ?? null);
  }
  const selectedPosition = selected
    ? filteredItems.findIndex((item) => item.id === selected.id)
    : -1;
  const bankProfileKey = bank?.profileKey ?? null;
  const revealed = selected !== null && revealedId === selected.id;
  const selectedEntry = selected ? entryFor(selected.id) : EMPTY_PREP_BANK_PROGRESS_ENTRY;
  const selectedPending = selected ? pendingIds.has(selected.id) : false;
  const selectedError =
    selected && actionError?.questionId === selected.id ? actionError : null;
  const draftText = selected
    ? (drafts[selected.id] ?? selectedEntry.answerDraft ?? "")
    : "";
  const draftUnchanged = draftText.trim() === (selectedEntry.answerDraft ?? "");
  const selectedCoachKey =
    bank && selected ? answerCoachEvaluationKey("prep_bank", bank.profileKey, selected.id) : null;
  const selectedEvaluation =
    bank && selected
      ? (coach.evaluations[answerCoachEvaluationKey("prep_bank", bank.profileKey, selected.id)] ??
        null)
      : null;
  const savedDraft = selected ? (selectedEntry.answerDraft?.trim() ?? "") : "";
  const signalParts = selected ? rubricSignalParts(selected.rubricSignal) : { dimensions: null, points: [] };
  const selectedChecklist = selected ? checklists[selected.id] : undefined;
  const suggestedPrepIndex = checklistSuggestion(
    selectedChecklist,
    signalParts.points.length,
    prepRatingValues.length,
  );
  const suggestedPrepRating = suggestedPrepIndex === null ? null : prepRatingValues[suggestedPrepIndex];
  const suggestedPrepRatingId = selected ? `prep-suggested-rating-${selected.id}` : undefined;
  const draftReady = savedDraft.length > 0 && draftUnchanged;
  const coachPending = selectedCoachKey !== null && coachPendingKey === selectedCoachKey;
  const coachRequestDisabled =
    !ready ||
    selectedPending ||
    coach.state !== "ready" ||
    !draftReady ||
    coachPendingKey !== null;
  const coachRequestError =
    selected && coachError?.questionId === selected.id ? coachError.message : null;
  const coachHelperText = draftReady
    ? "Feedback uses your saved draft. Your draft and rating stay the same."
    : "Save your draft, then get AI feedback.";

  const currentAttempt = selected && attempt?.id === selected.id ? attempt : null;
  const next =
    selected && currentAttempt
      ? nextPractice(
          scopedItems,
          selected,
          (item) => entryFor(item.id).rating === "needs-practice",
          (item) => ratedThisVisit.has(item.id),
        )
      : null;
  useUnsavedChanges(
    Object.entries(allDrafts).some(([profileKey, group]) =>
      Object.entries(group).some(
        ([questionId, text]) =>
          text.trim() !== (progress[profileKey]?.[questionId]?.answerDraft ?? ""),
      ),
    ),
  );

  useEffect(() => {
    selectedIdRef.current = selected?.id ?? null;
  }, [selected?.id]);

  // Rating is a button press, so move on to the next button unless the learner has since moved
  // focus elsewhere. Saving disables the pressed button, which can drop focus to the body.
  useEffect(() => {
    if (!attempt) return;
    const active = document.activeElement;
    if (
      active === ratedFromRef.current ||
      active === document.body ||
      ratingSectionRef.current?.contains(active)
    ) {
      nextFocusRef.current?.focus();
    }
  }, [attempt]);

  // "Clear rating" goes away once cleared. A status filter can also move the question away, which
  // takes the rating buttons with it; the question heading is the fallback.
  useEffect(() => {
    const from = clearedFromRef.current;
    if (!from) return;
    clearedFromRef.current = null;
    const active = document.activeElement;
    if (active === from || active === document.body) {
      (needsPracticeRef.current ?? questionHeadingRef.current)?.focus();
    }
  }, [progress]);

  useEffect(() => {
    if (!pendingQuestionFocusRef.current) return;
    const heading = questionHeadingRef.current;
    if (!heading) return;
    pendingQuestionFocusRef.current = false;
    heading.scrollIntoView?.({ block: "start" });
    heading.focus({ preventScroll: true });
  }, [selected?.id, listOpen]);

  useEffect(() => {
    const target = pendingRevealFocusRef.current;
    if (!target) return;
    if (target === "revealed-heading" && revealed) {
      pendingRevealFocusRef.current = null;
      revealedHeadingRef.current?.focus();
    } else if (target === "reveal-button" && !revealed) {
      pendingRevealFocusRef.current = null;
      revealButtonRef.current?.focus();
    }
  }, [revealed, selected?.id]);

  const clearActionFeedback = () => {
    setActionError(null);
    setAnnouncement(null);
    setCoachError(null);
  };

  const resetSelection = () => {
    setAttempt(null);
    setSelectedId(null);
    setRevealedId(null);
    clearActionFeedback();
  };

  const performSave = async (
    questionId: string,
    section: ActionSection,
    input: PrepBankProgressInput,
    successMessage: string,
    onSuccess?: (savedEntry: PrepBankProgressEntry) => void,
  ) => {
    if (!bank) return;
    setActionError(null);
    setAnnouncement(null);
    setPendingIds((previous) => new Set(previous).add(questionId));
    try {
      const savedEntry = await savePrepBankProgress(bank.profileKey, questionId, input);
      setProgress((previous) => ({
        ...previous,
        [bank.profileKey]: {
          ...(previous[bank.profileKey] ?? {}),
          [questionId]: savedEntry,
        },
      }));
      setAnnouncement(successMessage);
      onSuccess?.(savedEntry);
    } catch {
      setActionError({
        questionId,
        section,
        message: actionErrorMessages[section],
      });
    } finally {
      setPendingIds((previous) => {
        const next = new Set(previous);
        next.delete(questionId);
        return next;
      });
    }
  };

  const handleSaveDraft = async () => {
    if (!selected || !ready || selectedPending) return;
    const entry = entryFor(selected.id);
    await performSave(
      selected.id,
      "draft",
      { rating: entry.rating, answerDraft: draftText, saved: entry.saved },
      "Draft answer saved.",
      () =>
        setAllDrafts((previous) => {
          const group = { ...previous[draftProfileKey] };
          // A remounted panel can be typed in while this save runs; keep that text.
          if (group[selected.id] !== draftText) return previous;
          delete group[selected.id];
          return { ...previous, [draftProfileKey]: group };
        }),
    );
  };

  const handleToggleSaved = async () => {
    if (!selected || !ready || selectedPending) return;
    const entry = entryFor(selected.id);
    await performSave(
      selected.id,
      "saved",
      { rating: entry.rating, answerDraft: entry.answerDraft, saved: !entry.saved },
      entry.saved ? "Bookmark removed." : "Question bookmarked.",
    );
  };

  const handleRating = async (rating: PrepBankRating) => {
    // Last time's rating saves again; only a repeat within this attempt is ignored.
    if (!selected || !ready || selectedPending || currentAttempt?.rating === rating) return;
    const questionId = selected.id;
    const entry = entryFor(questionId);
    const message = `Saved rating: ${prepBankStatusLabel(rating)}.`;
    ratedFromRef.current = document.activeElement;
    await performSave(
      questionId,
      "rating",
      { rating, answerDraft: entry.answerDraft, saved: entry.saved, rated: true },
      message,
      (savedEntry) => {
        const returns = reviewReturn(savedEntry.nextReviewAt);
        setRatedThisVisit((previous) => new Set(previous).add(questionId));
        const missText =
          rating === "needs-practice"
            ? missNoteText(signalParts.points, checklists[questionId]?.checked)
            : "";
        setAnnouncement([message, returnSentence(returns), missText].filter(Boolean).join(" "));
        if (selectedIdRef.current === questionId) {
          // Keep it selected even when the rating moves it out of the status filter.
          setSelectedId(questionId);
          setAttempt({ id: questionId, rating, returns });
        }
      },
    );
  };

  const handleClearRating = async () => {
    if (!selected || !ready || selectedPending) return;
    const entry = entryFor(selected.id);
    const from = document.activeElement;
    await performSave(
      selected.id,
      "rating",
      { rating: null, answerDraft: entry.answerDraft, saved: entry.saved },
      "Rating cleared. Status: Not practiced.",
      () => {
        clearedFromRef.current = from;
        setAttempt(null);
      },
    );
  };

  const handleRequestCoachFeedback = async () => {
    if (
      !selected ||
      !bank ||
      !draftReady ||
      !ready ||
      coachPendingKey !== null ||
      coach.state !== "ready"
    ) {
      return;
    }

    const questionId = selected.id;
    const key = answerCoachEvaluationKey("prep_bank", bank.profileKey, questionId);
    const answer = savedDraft;
    const attempt = coachAttemptsRef.current[questionId];
    const answerId =
      attempt && attempt.answerText === answer ? attempt.answerId : crypto.randomUUID();
    coachAttemptsRef.current = {
      ...coachAttemptsRef.current,
      [questionId]: { answerText: answer, answerId },
    };
    setCoachError(null);
    setAnnouncement(null);
    setActionError(null);
    setCoachPendingKey(key);
    try {
      const evaluation = await requestAnswerCoachFeedback("prep_bank", bank.profileKey, questionId, {
        answerId,
        answer,
      });
      if (!mountedRef.current) return;
      coach.setEvaluation(evaluation);
      const nextAttempts = { ...coachAttemptsRef.current };
      delete nextAttempts[questionId];
      coachAttemptsRef.current = nextAttempts;
      setCoachPendingKey((current) => (current === key ? null : current));
      if (selectedIdRef.current === questionId) {
        setCoachError(null);
        setAnnouncement("AI feedback ready.");
      }
    } catch (caught) {
      if (!mountedRef.current) return;
      const sourceGone =
        caught instanceof ApiError &&
        ((caught.status === 404 && caught.code === "CAREER_PROFILE_NOT_FOUND") ||
          (caught.status === 400 && Boolean(caught.fieldErrors?.questionId?.length)));
      const message = sourceGone
        ? "This Prep Bank question is no longer available for AI feedback. Your draft and rating are unchanged."
        : aiErrorMessage(caught, "Couldn't get AI feedback. Try again.");
      if (isKeyStateError(caught) || (caught instanceof ApiError && caught.code === "CONSENT_REQUIRED")) {
        void refreshAiAccess();
      }

      setCoachPendingKey((current) => (current === key ? null : current));
      if (selectedIdRef.current === questionId) {
        setCoachError({ questionId, message });
      }
    }
  };

  const activeFilterCount =
    (levelFilter !== "all" ? 1 : 0) +
    (competencyFilter !== "all" ? 1 : 0) +
    (statusFilter !== "all" ? 1 : 0) +
    (savedOnly ? 1 : 0);
  const filtersLabel =
    activeFilterCount > 0 ? `Filters (${activeFilterCount} active)` : "Filters";

  const chooseLevel = (level: LevelFilter) => {
    setLevelChoice(level);
    if (accountKey) writeDraft(levelChoiceKey(accountKey), level);
    resetSelection();
  };

  const pickQuestion = (itemId: string) => {
    setAttempt(null);
    pendingRevealFocusRef.current = null;
    if (!wideLayout) {
      setListOpen(false);
      pendingQuestionFocusRef.current = true;
    }
    select(itemId);
    setRevealedId(null);
    clearActionFeedback();
  };

  const openNext = (itemId: string) => {
    // A status or bookmark filter would hide the next question, so drop them for it.
    const listed = savedScopedItems.some(
      (item) =>
        item.id === itemId &&
        (statusFilter === "all" || prepBankStatus(entryFor(item.id).rating) === statusFilter),
    );
    if (!listed) {
      setStatusFilter("all");
      setSavedOnly(false);
    }
    pickQuestion(itemId);
    pendingQuestionFocusRef.current = true;
  };

  const filterControls = (
    <>
      <div className="flex min-w-[9.5rem] flex-1 flex-col gap-1 sm:max-w-[12rem]">
        <label
          htmlFor={`prep-level-${bank?.profileKey ?? ""}`}
          className="text-sm font-medium text-text-primary"
        >
          Level
        </label>
        <select
          id={`prep-level-${bank?.profileKey ?? ""}`}
          value={levelFilter}
          onChange={(event) => chooseLevel(event.target.value as LevelFilter)}
          className="field-input min-h-11 text-sm"
        >
          {levelFilters.map((level) => {
            const count =
              level === "all" ? items.length : items.filter((item) => item.level === level).length;
            if (level === "architect" && !hasArchitect) return null;
            return (
              <option key={level} value={level}>
                {level === "all" ? "All levels" : levelLabel(level)} ({count})
              </option>
            );
          })}
        </select>
      </div>

      <div className="flex min-w-[11rem] flex-1 flex-col gap-1 sm:max-w-[16rem]">
        <label
          htmlFor={`prep-competency-${bank?.profileKey ?? ""}`}
          className="text-sm font-medium text-text-primary"
        >
          Competency
        </label>
        <select
          id={`prep-competency-${bank?.profileKey ?? ""}`}
          value={competencyFilter}
          onChange={(event) => {
            setCompetencyFilter(event.target.value);
            resetSelection();
          }}
          className="field-input min-h-11 text-sm"
        >
          <option value="all">All competencies ({competencyOptions.length})</option>
          {competencyOptions.map((option) => (
            <option key={option.key} value={option.key}>
              {option.displayName}
            </option>
          ))}
        </select>
      </div>

      {ready && (
        <>
          <div className="flex min-w-[10rem] flex-1 flex-col gap-1 sm:max-w-[13rem]">
            <label
              htmlFor={`prep-status-${bank?.profileKey ?? ""}`}
              className="text-sm font-medium text-text-primary"
            >
              Status
            </label>
            <select
              id={`prep-status-${bank?.profileKey ?? ""}`}
              value={statusFilter}
              onChange={(event) => {
                setStatusFilter(event.target.value as "all" | PrepBankStatus);
                resetSelection();
              }}
              className="field-input min-h-11 text-sm"
            >
              {statusFilters.map((status) => (
                <option key={status} value={status}>
                  {statusFilterLabels[status]} ({statusCounts[status]})
                </option>
              ))}
            </select>
          </div>
          <button
            type="button"
            aria-pressed={savedOnly}
            onClick={() => {
              setSavedOnly((value) => !value);
              resetSelection();
            }}
            className={cn(
              "inline-flex min-h-11 items-center gap-1 rounded-field border px-3.5 py-1.5 text-sm font-medium transition-colors outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background",
              savedOnly
                ? "border-primary bg-primary-subtle text-primary shadow-[inset_0_0_0_1px_var(--color-primary)]"
                : "border-border-control bg-surface text-text-primary hover:border-primary/45 hover:bg-primary-subtle",
            )}
          >
            Bookmarked only
          </button>
        </>
      )}
    </>
  );

  const questionList = (
    <ol className="flex flex-col gap-2">
      {filteredItems.map((item, index) => {
        const current = selected !== null && item.id === selected.id;
        const itemEntry = entryFor(item.id);
        return (
          <li key={item.id}>
            <button
              type="button"
              aria-pressed={current}
              onClick={() => pickQuestion(item.id)}
              className={cn(
                "flex min-h-11 w-full flex-col gap-1.5 rounded-tile border p-3 text-left transition-colors outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background",
                current
                  ? "border-primary bg-primary-subtle shadow-[inset_0_0_0_1px_var(--color-primary)]"
                  : "border-border bg-surface hover:border-border-strong hover:bg-background",
              )}
            >
              <span className="flex items-start justify-between gap-2">
                <span className="line-clamp-2 text-sm leading-snug font-medium text-text-primary">
                  {index + 1}. {renderInlineCode(item.question)}
                </span>
              </span>
              <span className="flex flex-wrap items-center gap-2">
                <StatusPill tone="neutral">{levelLabel(item.level)}</StatusPill>
                <span className="text-xs leading-relaxed text-text-secondary">
                  {item.competencyDisplayName || item.competencyKey}
                </span>
                {ready && itemEntry.rating !== null && (
                  <StatusPill tone={prepBankStatusTone(itemEntry.rating)}>
                    {prepBankStatusLabel(itemEntry.rating)}
                  </StatusPill>
                )}
                {ready && itemEntry.saved && (
                  <span className="text-xs font-medium text-text-secondary">Bookmarked</span>
                )}
              </span>
            </button>
          </li>
        );
      })}
    </ol>
  );

  return (
    <section
      id="prep-bank"
      tabIndex={-1}
      aria-label="Interview Prep Bank"
      className="flex scroll-mt-12 flex-col gap-2 border-t border-border pt-2 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] sm:pt-3"
    >
      {/* On phones the heading and count would push the answer box off the first screen. */}
      <div className="flex flex-col gap-1 max-sm:sr-only">
        <h2 className="font-heading text-xl leading-snug font-semibold tracking-[-0.03em] text-text-primary sm:text-2xl">
          Interview Prep Bank <span className="hidden sm:inline">for {profileName}</span>
        </h2>
        <p className="max-w-2xl text-sm leading-relaxed text-text-secondary">
          {loading ? (
            "Loading prep questions for this Career Profile."
          ) : error ? (
            "The prep bank could not be loaded for this Career Profile."
          ) : bank && items.length > 0 ? (
            `${items.length} questions across ${competencyOptions.length} competencies and ${hasArchitect ? "junior, mid, senior and architect" : "junior, mid and senior"} levels.`
          ) : (
            "No prep questions are available for this Career Profile yet."
          )}
        </p>
      </div>

      {progressState === "loading" && (
        <p role="status" className="text-sm text-text-secondary">
          Loading saved practice progress.
        </p>
      )}
      {progressState === "error" && (
        <div className="flex flex-wrap items-center gap-3">
          <p role="alert" className="text-sm text-danger">
            Couldn&apos;t load saved practice progress. Try again.
          </p>
          <Button
            type="button"
            variant="outline"
            className="min-h-11"
            onClick={() => {
              setProgressState("loading");
              setProgressReloadToken((token) => token + 1);
            }}
          >
            Retry prep practice progress
          </Button>
        </div>
      )}
      {ready && (
        <p
          role="status"
          aria-live="polite"
          aria-label="Prep Bank practice updates"
          className="sr-only"
        >
          {announcement}
        </p>
      )}

      {error && !bank ? (
        <Card>
          <CardContent className="flex flex-col items-start gap-3 pt-5">
            <p role="alert" className="text-sm text-danger">
              {error}
            </p>
            <Button type="button" variant="outline" onClick={onRetry}>
              Retry prep bank
            </Button>
          </CardContent>
        </Card>
      ) : loading && !bank ? (
        <Card>
          <CardContent className="pt-5">
            <p aria-busy="true" className="text-sm text-text-secondary">
              Loading prep questions...
            </p>
          </CardContent>
        </Card>
      ) : bank && items.length > 0 ? (
        <>
          {/* On phones "Show all levels" sits beside the closed filters. */}
          <div className="flex flex-wrap items-start gap-2">
          {wideLayout ? (
            <div
              role="group"
              aria-label="Filter prep questions"
              className="flex basis-full flex-wrap items-end gap-2.5"
            >
              {filterControls}
            </div>
          ) : (
            <details
              className="group min-w-0 flex-1 rounded-tile border border-border bg-surface open:basis-full sm:basis-full"
              open={filtersOpen}
            >
              <summary
                onClick={(event) => {
                  event.preventDefault();
                  setFiltersOpen((open) => !open);
                }}
                className="flex min-h-11 cursor-pointer list-none items-center justify-between gap-2 px-3 py-2 text-sm font-medium text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
              >
                <span>{filtersLabel}</span>
                <ChevronRight
                  aria-hidden
                  className="size-4 shrink-0 transition-transform group-open:rotate-90"
                />
              </summary>
              <div
                role="group"
                aria-label="Filter prep questions"
                className="flex flex-wrap items-end gap-2.5 border-t border-border p-3"
              >
                {filterControls}
              </div>
            </details>
          )}

          <div className="flex flex-wrap items-center gap-x-2 sm:basis-full">
            <p className="max-w-[60ch] text-sm text-text-secondary max-sm:sr-only">
              Showing {filteredItems.length} of {items.length} questions for {profileName}
              {levelFromDefault ? `, starting at your target level: ${levelLabel(levelFilter)}.` : "."}
            </p>
            {levelFromDefault && (
              <Button type="button" variant="link" size="sm" onClick={() => chooseLevel("all")}>
                Show all levels
              </Button>
            )}
          </div>
          </div>

          {selected ? (
            <div className="grid gap-5 xl:grid-cols-[22rem_minmax(0,1fr)] xl:items-start">
              {wideLayout ? (
                <aside
                  aria-label="Prep question list"
                  className="flex max-h-80 min-w-0 flex-col gap-2 overflow-y-auto pr-1 xl:sticky xl:top-24 xl:max-h-[44rem]"
                >
                  {questionList}
                </aside>
              ) : (
                <details
                  className="group rounded-tile border border-border bg-surface"
                  open={listOpen}
                >
                  <summary
                    onClick={(event) => {
                      event.preventDefault();
                      setListOpen((open) => !open);
                    }}
                    className="flex min-h-11 cursor-pointer list-none items-center justify-between gap-2 px-3 py-2 text-sm font-medium text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                  >
                    <span className="line-clamp-1">
                      {listOpen ? (
                        "Choose another question"
                      ) : (
                        <>
                          {`Question ${selectedPosition + 1} of ${filteredItems.length}: `}
                          {renderInlineCode(selected.question)}
                        </>
                      )}
                    </span>
                    <ChevronRight
                      aria-hidden
                      className="size-4 shrink-0 transition-transform group-open:rotate-90"
                    />
                  </summary>
                  <aside
                    aria-label="Prep question list"
                    className="max-h-80 min-w-0 overflow-y-auto border-t border-border p-3"
                  >
                    {questionList}
                  </aside>
                </details>
              )}

              <Card className="min-w-0 [--card-spacing:--spacing(4)]">
                <CardHeader>
                  <div className="flex flex-wrap items-center gap-2">
                    <StatusPill tone="neutral">{levelLabel(selected.level)}</StatusPill>
                    <span className="text-xs text-text-secondary">
                      {selected.competencyDisplayName || selected.competencyKey}
                    </span>
                    {ready && (
                      <>
                        <StatusPill tone={prepBankStatusTone(selectedEntry.rating)}>
                          {prepBankStatusLabel(selectedEntry.rating)}
                        </StatusPill>
                        {selectedEntry.saved && (
                          <span className="text-xs font-medium text-text-secondary">Bookmarked</span>
                        )}
                      </>
                    )}
                  </div>
                </CardHeader>
                <CardContent className="flex min-w-0 flex-col gap-3">
                  <div className="rounded-tile border border-border bg-background/50 p-3.5">
                    <div className="flex flex-wrap items-center gap-x-3">
                      <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase max-sm:sr-only">
                        Interview question
                      </p>
                      <span className="ml-auto">
                        <SkipToAnswer targetId={`prep-bank-draft-${selected.id}`} />
                      </span>
                    </div>
                    <h3
                      ref={questionHeadingRef}
                      tabIndex={-1}
                      className="max-w-[54ch] scroll-mt-4 font-heading text-lg leading-relaxed font-semibold tracking-[-0.02em] text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background sm:mt-1.5 sm:text-xl"
                    >
                      <GlossaryText
                        text={selected.question}
                        codeClassName={inlineCodeHeadingClassName}
                      />
                    </h3>
                  </div>

                  <div className="flex flex-col gap-1.5">
                    <label
                      htmlFor={`prep-bank-draft-${selected.id}`}
                      className="text-sm font-medium text-text-primary"
                    >
                      Write your answer first (optional)
                    </label>
                    <textarea
                      id={`prep-bank-draft-${selected.id}`}
                      value={draftText}
                      onChange={(event) => {
                        const text = event.target.value;
                        setAllDrafts((previous) => {
                          const group = { ...previous[draftProfileKey] };
                          delete group[selected.id]; // re-added last: the latest typed question
                          group[selected.id] = text;
                          return { ...previous, [draftProfileKey]: group };
                        });
                      }}
                      maxLength={PrepBankDraftMaxLength}
                      disabled={!ready || selectedPending}
                      rows={4}
                      className="field-textarea scroll-mt-12"
                    />
                    <p className="text-sm leading-relaxed text-text-muted">
                      Saved to your account so you can compare it with the model answer.
                    </p>
                    <div className="flex flex-wrap items-center gap-2">
                      <Button
                        type="button"
                        variant="outline"
                        className="min-h-11 data-[disabled]:pointer-events-none data-[disabled]:opacity-50"
                        disabled={!ready || selectedPending || draftUnchanged}
                        focusableWhenDisabled
                        onClick={handleSaveDraft}
                      >
                        {selectedPending ? "Saving…" : "Save draft"}
                      </Button>
                      <Button
                        type="button"
                        variant="outline"
                        className="min-h-11 data-[disabled]:pointer-events-none data-[disabled]:opacity-50"
                        aria-pressed={selectedEntry.saved}
                        disabled={!ready || selectedPending}
                        focusableWhenDisabled
                        onClick={handleToggleSaved}
                      >
                        {/* A bookmark, named apart from Save draft so it never reads as a second save. */}
                        {selectedEntry.saved ? (
                          <BookmarkCheck aria-hidden className="size-4" />
                        ) : (
                          <Bookmark aria-hidden className="size-4" />
                        )}
                        {selectedEntry.saved ? "Bookmarked" : "Bookmark"}
                      </Button>
                    </div>
                    {selectedError?.section === "draft" && (
                      <p role="alert" className="text-sm text-danger">
                        {selectedError.message}
                      </p>
                    )}
                    {selectedError?.section === "saved" && (
                      <p role="alert" className="text-sm text-danger">
                        {selectedError.message}
                      </p>
                    )}
                  </div>

                  {!revealed ? (
                    <>
                      <p className="text-sm leading-relaxed text-text-secondary">
                        Draft your answer out loud or in notes before revealing the model answer and
                        rubric signal.
                      </p>
                      <RevealRow>
                        <Button
                          ref={revealButtonRef}
                          data-reveal
                          type="button"
                          onClick={() => {
                            pendingRevealFocusRef.current = "revealed-heading";
                            setAttempt(null);
                            select(selected.id);
                            setRevealedId(selected.id);
                          }}
                        >
                          <Lightbulb aria-hidden />
                          Reveal model answer
                        </Button>
                      </RevealRow>
                    </>
                  ) : (
                    <div className="flex flex-col gap-4">
                      <section
                        aria-label="Model answer"
                        className="flex flex-col gap-1.5 rounded-tile border border-primary/20 bg-primary-subtle/50 p-3.5"
                      >
                        <h4
                          ref={revealedHeadingRef}
                          tabIndex={-1}
                          className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                        >
                          Model answer
                        </h4>
                        <MarkdownView
                          markdown={selected.modelAnswer}
                          preferredSampleLanguage={profileSampleLanguage(bankProfileKey)}
                        />
                      </section>

                      <section
                        aria-label="Rubric signal"
                        className="flex flex-col gap-1.5 rounded-tile border border-border bg-surface p-3.5"
                      >
                        <h4 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                          Rubric signal
                        </h4>
                        {signalParts.points.length > 0 ? (
                          <>
                            {signalParts.dimensions && (
                              <p className="max-w-[60ch] text-sm leading-relaxed text-text-secondary">
                                {renderInlineCode(signalParts.dimensions)}
                              </p>
                            )}
                            <KeyPointsChecklist
                              idPrefix={`prep-${selected.id}`}
                              points={signalParts.points.map((point) => renderInlineCode(point))}
                              checked={selectedChecklist?.checked ?? []}
                              touched={selectedChecklist?.touched ?? false}
                              ratingLabels={prepRatingLabels}
                              onCheckedChange={(index, value) =>
                                setChecklists((previous) => ({
                                  ...previous,
                                  [selected.id]: toggleChecklist(previous[selected.id], index, value),
                                }))
                              }
                            />
                          </>
                        ) : (
                          <p className="max-w-[60ch] text-sm leading-relaxed text-text-secondary">
                            {renderInlineCode(selected.rubricSignal)}
                          </p>
                        )}
                      </section>

                      <section
                        ref={ratingSectionRef}
                        aria-label="Rate this answer"
                        className="flex flex-col gap-2 border-t border-border pt-4"
                      >
                        <h4 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                          How did your answer compare?
                        </h4>
                        {selectedEntry.rating !== null && !currentAttempt && (
                          <p className="text-sm leading-relaxed text-text-secondary">
                            Last time: {prepBankStatusLabel(selectedEntry.rating)}
                          </p>
                        )}
                        <div className="flex flex-wrap items-center gap-2">
                          <Button
                            ref={needsPracticeRef}
                            type="button"
                            variant="outline"
                            className="min-h-11 data-[disabled]:pointer-events-none data-[disabled]:opacity-50"
                            focusableWhenDisabled
                            aria-pressed={currentAttempt?.rating === "needs-practice"}
                            aria-describedby={
                              suggestedPrepRating === "needs-practice" ? suggestedPrepRatingId : undefined
                            }
                            disabled={!ready || selectedPending}
                            onClick={() => handleRating("needs-practice")}
                          >
                            Needs practice
                            {suggestedPrepRating === "needs-practice" && (
                              <span aria-hidden>
                                <StatusPill tone="primary" className="ml-0.5">
                                  <span id={suggestedPrepRatingId}>Suggested</span>
                                </StatusPill>
                              </span>
                            )}
                          </Button>
                          <Button
                            type="button"
                            variant="outline"
                            className="min-h-11 data-[disabled]:pointer-events-none data-[disabled]:opacity-50"
                            focusableWhenDisabled
                            aria-pressed={currentAttempt?.rating === "got-it"}
                            aria-describedby={
                              suggestedPrepRating === "got-it" ? suggestedPrepRatingId : undefined
                            }
                            disabled={!ready || selectedPending}
                            onClick={() => handleRating("got-it")}
                          >
                            Got it
                            {suggestedPrepRating === "got-it" && (
                              <span aria-hidden>
                                <StatusPill tone="primary" className="ml-0.5">
                                  <span id={suggestedPrepRatingId}>Suggested</span>
                                </StatusPill>
                              </span>
                            )}
                          </Button>
                          {selectedEntry.rating !== null && (
                            <Button
                              type="button"
                              variant="ghost"
                              className="min-h-11 data-[disabled]:pointer-events-none data-[disabled]:opacity-50"
                              disabled={!ready || selectedPending}
                              focusableWhenDisabled
                              onClick={handleClearRating}
                            >
                              Clear rating
                            </Button>
                          )}
                        </div>
                        {selectedError?.section === "rating" && (
                          <p role="alert" className="text-sm text-danger">
                            {selectedError.message}
                          </p>
                        )}
                        {currentAttempt && (
                          <FinishBlock
                            returns={currentAttempt.returns}
                            nextLabel={
                              next ? (next.weak ? "Next weak question" : "Next question") : null
                            }
                            onNext={() => {
                              if (next) openNext(next.item.id);
                            }}
                            focusRef={nextFocusRef}
                            unsavedAnswer={drafts[selected.id] !== undefined && !draftUnchanged}
                            note={
                              currentAttempt.rating === "needs-practice" && (
                                <MissNote
                                  points={signalParts.points}
                                  checked={selectedChecklist?.checked}
                                />
                              )
                            }
                          />
                        )}
                      </section>

                      {bankProfileKey !== null ? (
                        <GroundedExplainer
                          key={selected.id}
                          sourceLabel={`Prep Bank: ${stripInlineCodeDelimiters(selected.question)}`}
                          request={({ mode }) => requestPrepBankExplainer(bankProfileKey, selected.id, mode)}
                        />
                      ) : null}

                      <section
                        aria-label="Source"
                        className="flex flex-col gap-1.5 border-t border-border pt-4"
                      >
                        <h4 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                          Source
                        </h4>
                        <a
                          href={selected.source.url}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="inline-flex min-h-11 max-w-[60ch] items-center gap-1.5 text-sm font-medium text-primary underline-offset-4 hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                        >
                          {selected.source.title}
                          <ExternalLink aria-hidden className="size-4 shrink-0" />
                          <span className="sr-only"> (opens in a new tab)</span>
                        </a>
                        <p className="text-xs text-text-muted">{selected.source.publisher}</p>
                      </section>

                      <ReportProblem
                        key={`${bank.profileKey}:${selected.id}`}
                        contentType="prep_bank"
                        contentId={`${bank.profileKey}:${selected.id}`}
                      />

                      <div>
                        <Button
                          type="button"
                          variant="outline"
                          onClick={() => {
                            pendingRevealFocusRef.current = "reveal-button";
                            setAttempt(null);
                            setRevealedId(null);
                            setActionError(null);
                            setChecklists((previous) => {
                              if (!(selected.id in previous)) return previous;
                              const next = { ...previous };
                              delete next[selected.id];
                              return next;
                            });
                          }}
                        >
                          Hide answer
                        </Button>
                      </div>
                    </div>
                  )}

                  <AnswerCoachPanel
                    evaluation={selectedEvaluation}
                    loadState={coach.state}
                    onRetryLoad={coach.retry}
                    pending={coachPending}
                    requestError={coachRequestError}
                    requestDisabled={coachRequestDisabled}
                    // After reveal "Explain this" already says how to add a key.
                    hideKeyNotice={revealed}
                    helperId={`prep-bank-answer-coach-helper-${selected.id}`}
                    helperText={coachHelperText}
                    onRequest={() => void handleRequestCoachFeedback()}
                  />
                </CardContent>
              </Card>
            </div>
          ) : (
            <Card>
              <CardContent className="pt-5">
                <p className="text-sm text-text-secondary">
                  No prep questions match these filters. Choose another level, competency or status
                  filter.
                </p>
              </CardContent>
            </Card>
          )}
        </>
      ) : (
        <Card>
          <CardContent className="pt-5">
            <p className="text-sm text-text-secondary">
              No prep questions are published for {profileName} yet.
            </p>
          </CardContent>
        </Card>
      )}
    </section>
  );
}
