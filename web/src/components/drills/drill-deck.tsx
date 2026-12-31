"use client";

import { ChevronRight, Lightbulb, RotateCcw } from "lucide-react";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useCallback, useEffect, useRef, useState } from "react";

import { ReportProblem } from "@/components/content/report-problem";
import { AnswerCoachPanel } from "@/components/answer-coach/answer-coach-panel";
import { RevealRow, SkipToAnswer } from "@/components/drills/answer-first";
import { useAiAccess } from "@/components/ai/ai-access-provider";
import { FinishBlock } from "@/components/drills/finish-block";
import { GlossaryText } from "@/components/drills/glossary-text";
import {
  checklistSuggestion,
  KeyPointsChecklist,
  toggleChecklist,
  type ChecklistState,
} from "@/components/drills/key-points-checklist";
import { otherLevelsText } from "@/components/drills/level-gap";
import { MissNote, missNoteText } from "@/components/drills/miss-note";
import { PrepBankPanel, type PrepDrafts } from "@/components/drills/prep-bank-panel";
import { profileSampleLanguage } from "@/components/markdown/code-samples";
import { MarkdownView } from "@/components/markdown/markdown-view";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { StatusPill } from "@/components/ui/status-pill";
import { aiErrorMessage, isKeyStateError } from "@/lib/api/ai-errors";
import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { requestAnswerCoachFeedback } from "@/lib/answer-coach/client";
import { answerCoachEvaluationKey } from "@/lib/answer-coach/types";
import { useAnswerCoachEvaluations } from "@/lib/answer-coach/use-evaluations";
import { prepBankQuestionHref } from "@/lib/career-profiles/links";
import { profilePresentation } from "@/lib/career-profiles/presentation";
import { isLearningLevel, learningLevels, type LearningLevel } from "@/lib/career-profiles/types";
import {
  clearLegacyDrillDraft,
  DrillDraftMaxLength,
  loadDrillDrafts,
  readLegacyDrillDrafts,
  saveDrillDraft,
  type DrillDrafts,
} from "@/lib/drills/drafts";
import { levelsForDrill } from "@/lib/drills/drill-levels";
import {
  drillRatingOption,
  drillRatingOptions,
  drillsForProfile,
  type DrillRating,
  type InterviewDrill,
} from "@/lib/drills/interview-drills";
import { nextPractice, returnSentence, reviewReturn } from "@/lib/drills/next-weak";
import {
  loadDrillProgress,
  resetDrillProfileProgress,
  saveDrillRating,
  type DrillProgress,
} from "@/lib/drills/progress";
import { inlineCodeHeadingClassName, renderInlineCode } from "@/lib/glossary/inline-code";
import type { PrepBank } from "@/lib/prep-bank/types";
import { readDraft, writeDraft } from "@/lib/unsaved-drafts";
import { useUnsavedChanges } from "@/lib/use-unsaved-changes";
import { cn } from "@/lib/utils";

import { useWideLayout } from "./use-wide-layout";

export type DrillView = "drills" | "prep-bank";

const levelFilters = ["all", "junior", "mid", "senior", "architect"] as const;
type LevelFilter = (typeof levelFilters)[number];

function isLevelFilter(value: unknown): value is LevelFilter {
  return typeof value === "string" && (levelFilters as readonly string[]).includes(value);
}

/** Tab-scoped memory of the learner's drill level choice, per account. */
function drillLevelChoiceKey(accountKey: string): string {
  return `drill-level:${accountKey}`;
}

function levelLabel(level: LearningLevel): string {
  return learningLevels.find((entry) => entry.value === level)?.label ?? level;
}

function drillLevelsText(drillId: string): string {
  return levelsForDrill(drillId).map(levelLabel).join(", ");
}

function drillSuitsLevel(drillId: string, level: LevelFilter): boolean {
  return level === "all" || levelsForDrill(drillId).includes(level);
}

/**
 * The level the drill list shows: an explicit choice when drills exist for it, else the
 * learner's default target level when drills exist for it, else all levels.
 */
function resolveLevelFilter(
  drills: readonly InterviewDrill[],
  levelChoice: LevelFilter | null,
  defaultLevel: string | null | undefined,
): { filter: LevelFilter; fromDefault: boolean } {
  const hasDrills = (level: LevelFilter) =>
    level === "all" || drills.some((drill) => drillSuitsLevel(drill.id, level));
  if (levelChoice !== null && hasDrills(levelChoice)) {
    return { filter: levelChoice, fromDefault: false };
  }
  const normalized = defaultLevel?.trim().toLowerCase() ?? null;
  if (isLevelFilter(normalized) && normalized !== "all" && hasDrills(normalized)) {
    return { filter: normalized, fromDefault: true };
  }
  return { filter: "all", fromDefault: false };
}

type PracticeNavigation = {
  profileKey: string;
  view: DrillView;
  requestedDrillId: string | null;
  competencyKey: string | null;
  questionId: string | null;
};

function resolvedProfileKey(
  profiles: { key: string; displayName: string }[],
  requestedProfileKey: string | null | undefined,
  fallbackProfileKey: string,
): string {
  if (requestedProfileKey && profiles.some((profile) => profile.key === requestedProfileKey)) {
    return requestedProfileKey;
  }
  if (profiles.some((profile) => profile.key === fallbackProfileKey)) return fallbackProfileKey;
  return profiles[0]?.key ?? "";
}

function resolvedDrillId(
  profileKey: string,
  requestedDrillId: string | null | undefined,
): string | null {
  const drills = drillsForProfile(profileKey);
  return (
    drills.find((drill) => drill.id === requestedDrillId)?.id ?? drills[0]?.id ?? null
  );
}

function navigationFromSearch(
  search: string,
  hash: string,
  profiles: { key: string; displayName: string }[],
  fallbackProfileKey: string,
): PracticeNavigation {
  const params = new URLSearchParams(search);
  const rawView = params.get("view")?.trim();
  const explicitView = rawView === "drills" || rawView === "prep-bank" ? rawView : null;
  const competencyKey = params.get("competency")?.trim() || null;
  const questionId = params.get("question")?.trim() || null;
  return {
    profileKey: resolvedProfileKey(profiles, params.get("profile"), fallbackProfileKey),
    view:
      explicitView ??
      (competencyKey || questionId || hash === "#prep-bank" ? "prep-bank" : "drills"),
    requestedDrillId: params.get("drill")?.trim() || null,
    competencyKey,
    questionId,
  };
}

export function DrillDeck({
  profiles,
  initialProfileKey,
  initialPrepBank = null,
  initialView = "drills",
  initialDrillId = null,
  initialCompetencyKey = null,
  initialQuestionId = null,
  accountKey = null,
  defaultLevel = null,
}: {
  profiles: { key: string; displayName: string }[];
  initialProfileKey: string;
  initialPrepBank?: PrepBank | null;
  initialView?: DrillView;
  initialDrillId?: string | null;
  initialCompetencyKey?: string | null;
  initialQuestionId?: string | null;
  /** Scopes tab-kept level choices (and drafts from earlier versions) to the signed-in account. */
  accountKey?: string | null;
  /** The learner's default target level from the Developer Profile; drills open at it when they can. */
  defaultLevel?: string | null;
}) {
  const startingProfileKey = profiles.some((profile) => profile.key === initialProfileKey)
    ? initialProfileKey
    : (profiles[0]?.key ?? "");
  const startingDrillId = resolvedDrillId(startingProfileKey, initialDrillId);
  // A deep link to a drill opens it whatever its level.
  const deepLinkedDrill =
    initialDrillId !== null &&
    drillsForProfile(startingProfileKey).some((drill) => drill.id === initialDrillId);
  const [levelChoice, setLevelChoice] = useState<LevelFilter | null>(() =>
    deepLinkedDrill &&
    !drillSuitsLevel(
      initialDrillId ?? "",
      resolveLevelFilter(drillsForProfile(startingProfileKey), null, defaultLevel).filter,
    )
      ? "all"
      : null,
  );
  const [openedFromDeepLink] = useState(deepLinkedDrill);
  const levelChoiceRef = useRef(levelChoice);
  const levelSelectRef = useRef<HTMLSelectElement>(null);
  const [savedDrafts, setSavedDrafts] = useState<DrillDrafts>({});
  const [draftsState, setDraftsState] = useState<"loading" | "ready" | "error">("loading");
  const [draftsReloadToken, setDraftsReloadToken] = useState(0);
  const [draftSavingKey, setDraftSavingKey] = useState<string | null>(null);
  const [draftError, setDraftError] = useState<{ key: string; message: string } | null>(null);
  const [activeProfileKey, setActiveProfileKey] = useState(startingProfileKey);
  const [view, setView] = useState<DrillView>(initialView);
  const searchString = useSearchParams().toString();
  const wideLayout = useWideLayout();
  const [listOpen, setListOpen] = useState(false);
  const activeProfileKeyRef = useRef(startingProfileKey);
  const pendingPrepBankScrollRef = useRef(false);
  const focusPrepBankRef = useRef(false);
  const [pendingPrepFocus, setPendingPrepFocus] = useState<{
    profileKey: string;
    competencyKey: string | null;
    questionId: string | null;
  } | null>(() =>
    initialCompetencyKey || initialQuestionId
      ? {
          profileKey: startingProfileKey,
          competencyKey: initialCompetencyKey,
          questionId: initialQuestionId,
        }
      : null,
  );
  const clearPendingPrepFocus = useCallback(() => setPendingPrepFocus(null), []);
  const [progress, setProgress] = useState<DrillProgress>({});
  const [progressState, setProgressState] = useState<"loading" | "ready" | "error">("loading");
  const [progressReloadToken, setProgressReloadToken] = useState(0);
  const [savingKeys, setSavingKeys] = useState<Set<string>>(() => new Set());
  // The rating picked since the key points were last revealed; null until then.
  const [attempt, setAttempt] = useState<{
    key: string;
    rating: DrillRating;
    saved: boolean;
    returns: string | null;
  } | null>(null);
  const [ratedThisVisit, setRatedThisVisit] = useState<ReadonlySet<string>>(() => new Set());
  const [pickersOpen, setPickersOpen] = useState(false);
  const pointerPickRef = useRef(false);
  // Arrow keys check every radio they pass, so such a pick is saved only once the user confirms it.
  const arrowPickRef = useRef(false);
  const [pending, setPending] = useState<{ key: string; rating: DrillRating } | null>(null);
  const focusNextRef = useRef<{ key: string; from: Element | null } | null>(null);
  const ratingGroupRef = useRef<HTMLFieldSetElement>(null);
  const nextFocusRef = useRef<HTMLElement>(null);
  const [resetting, setResetting] = useState(false);
  const [saveError, setSaveError] = useState(false);
  const [resetError, setResetError] = useState(false);
  const [resetCount, setResetCount] = useState(0);
  const resettingRef = useRef(false);
  const prepCacheRef = useRef<Record<string, PrepBank>>(
    initialPrepBank ? { [initialPrepBank.profileKey]: initialPrepBank } : {},
  );
  const [prepState, setPrepState] = useState<{
    profileKey: string;
    bank: PrepBank | null;
    loading: boolean;
    error: string | null;
  }>(() => ({
    profileKey: startingProfileKey,
    bank: initialPrepBank?.profileKey === startingProfileKey ? initialPrepBank : null,
    loading: initialPrepBank?.profileKey !== startingProfileKey,
    error: null,
  }));
  const [prepReloadToken, setPrepReloadToken] = useState(0);
  const [prepDrafts, setPrepDrafts] = useState<PrepDrafts>({});
  const [activeDrillId, setActiveDrillId] = useState<string | null>(startingDrillId);
  const [revealedFor, setRevealedFor] = useState<string | null>(null);
  const [confirmingReset, setConfirmingReset] = useState(false);
  const [announcement, setAnnouncement] = useState("");
  const coach = useAnswerCoachEvaluations();
  const { refreshAiAccess } = useAiAccess();
  const [drillAnswerDrafts, setDrillAnswerDrafts] = useState<Record<string, string>>({});
  const [checklists, setChecklists] = useState<Record<string, ChecklistState>>({});
  const [coachPendingKey, setCoachPendingKey] = useState<string | null>(null);
  const [coachError, setCoachError] = useState<{ key: string; message: string } | null>(null);
  const coachAttemptsRef = useRef<Record<string, { answerSignature: string; answerId: string }>>({});
  const activeKeyRef = useRef("");
  const mountedRef = useRef(true);
  const keepProgressRef = useRef<HTMLButtonElement>(null);
  const resetTriggerRef = useRef<HTMLButtonElement>(null);
  const confirmResetButtonRef = useRef<HTMLButtonElement>(null);
  const progressStatusRef = useRef<HTMLParagraphElement>(null);
  const drillTitleRef = useRef<HTMLHeadingElement>(null);
  const pendingDrillTitleFocusRef = useRef(false);
  const revealButtonRef = useRef<HTMLButtonElement>(null);
  const revealedHeadingRef = useRef<HTMLHeadingElement>(null);
  const pendingRevealFocusRef = useRef<"revealed-heading" | "reveal-button" | null>(null);
  const pendingResetFocus = useRef<"keep" | "confirm" | "trigger" | "progress" | null>(null);
  const activeDrillIdRef = useRef<string | null>(startingDrillId);
  const lastSearchStringRef = useRef(searchString);

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
    };
  }, []);

  useEffect(() => {
    activeProfileKeyRef.current = activeProfileKey;
  }, [activeProfileKey]);

  useEffect(() => {
    activeDrillIdRef.current = activeDrillId;
  }, [activeDrillId]);

  useEffect(() => {
    levelChoiceRef.current = levelChoice;
  }, [levelChoice]);

  // An explicit level choice from earlier in this tab wins over the default level, unless a
  // deep link opened a specific drill.
  useEffect(() => {
    if (!accountKey || openedFromDeepLink) return;
    const stored = readDraft<unknown>(drillLevelChoiceKey(accountKey));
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
    let cancelled = false;
    void loadDrillDrafts()
      .then((loaded) => {
        if (cancelled) return;
        setSavedDrafts(loaded);
        setDraftsState("ready");
      })
      .catch(() => {
        if (cancelled) return;
        setDraftsState("error");
      });
    return () => {
      cancelled = true;
    };
  }, [draftsReloadToken]);

  // Drafts that earlier versions kept in this tab move to the account once. A draft the
  // account already has wins; the tab copy is then dropped.
  const legacyMigrationStartedRef = useRef(false);
  useEffect(() => {
    if (draftsState !== "ready" || !accountKey || legacyMigrationStartedRef.current) return;
    legacyMigrationStartedRef.current = true;
    for (const legacy of readLegacyDrillDrafts(accountKey)) {
      const { profileKey, drillId, text } = legacy;
      if (savedDrafts[profileKey]?.[drillId]) {
        clearLegacyDrillDraft(accountKey, profileKey, drillId);
        continue;
      }
      void saveDrillDraft(profileKey, drillId, text.slice(0, DrillDraftMaxLength))
        .then((saved) => {
          clearLegacyDrillDraft(accountKey, profileKey, drillId);
          if (!mountedRef.current || saved === null) return;
          setSavedDrafts((previous) => ({
            ...previous,
            [profileKey]: { ...(previous[profileKey] ?? {}), [drillId]: saved },
          }));
        })
        .catch(() => {
          // Keep the tab copy for the next visit, and show it now so it can be saved by hand.
          if (!mountedRef.current) return;
          const key = `${profileKey}:${drillId}`;
          setDrillAnswerDrafts((previous) =>
            Object.prototype.hasOwnProperty.call(previous, key)
              ? previous
              : { ...previous, [key]: text },
          );
        });
    }
  }, [accountKey, draftsState, savedDrafts]);

  useEffect(() => {
    if (searchString === lastSearchStringRef.current) return;
    lastSearchStringRef.current = searchString;
    const next = navigationFromSearch(
      searchString,
      window.location.hash,
      profiles,
      initialProfileKey,
    );
    const previousProfile = activeProfileKeyRef.current;
    const previousDrill = activeDrillIdRef.current;
    const profileChanged = next.profileKey !== previousProfile;
    const drills = drillsForProfile(next.profileKey);
    const nextDrillId = next.requestedDrillId
      ? resolvedDrillId(next.profileKey, next.requestedDrillId)
      : previousDrill && drills.some((drill) => drill.id === previousDrill)
        ? previousDrill
        : (drills[0]?.id ?? null);
    // A link to a drill outside the level shown opens it, with all levels listed.
    if (
      next.requestedDrillId &&
      nextDrillId === next.requestedDrillId &&
      !drillSuitsLevel(
        nextDrillId,
        resolveLevelFilter(drills, levelChoiceRef.current, defaultLevel).filter,
      )
    ) {
      levelChoiceRef.current = "all";
      setLevelChoice("all");
    }
    activeProfileKeyRef.current = next.profileKey;
    activeDrillIdRef.current = nextDrillId;
    activeKeyRef.current = nextDrillId ? `${next.profileKey}:${nextDrillId}` : "";
    setActiveProfileKey(next.profileKey);
    setView(next.view);
    setActiveDrillId(nextDrillId);
    const hasFocus = Boolean(next.competencyKey || next.questionId);
    setPendingPrepFocus(
      hasFocus
        ? {
            profileKey: next.profileKey,
            competencyKey: next.competencyKey,
            questionId: next.questionId,
          }
        : null,
    );
    if (next.view === "prep-bank" && window.location.hash === "#prep-bank") {
      pendingPrepBankScrollRef.current = true;
    }
    const drillChanged = nextDrillId !== previousDrill;
    if (profileChanged || drillChanged) {
      pendingRevealFocusRef.current = null;
      setRevealedFor(null);
      setConfirmingReset(false);
      setSaveError(false);
      setResetError(false);
      setCoachError(null);
    }
    if (profileChanged) {
      const nextProfile = profiles.find((entry) => entry.key === next.profileKey);
      setAnnouncement(`Switched to ${nextProfile?.displayName ?? next.profileKey} drills.`);
    }
  }, [searchString, profiles, initialProfileKey, defaultLevel]);

  useEffect(() => {
    const applyHash = () => {
      if (window.location.hash !== "#prep-bank") return;
      const requested = new URLSearchParams(window.location.search).get("view");
      if (requested === "drills") return;
      pendingPrepBankScrollRef.current = true;
      setView("prep-bank");
    };
    applyHash();
    window.addEventListener("hashchange", applyHash);
    return () => window.removeEventListener("hashchange", applyHash);
  }, []);

  useEffect(() => {
    if (view !== "prep-bank" || !pendingPrepBankScrollRef.current) return;
    pendingPrepBankScrollRef.current = false;
    const section = document.getElementById("prep-bank");
    section?.scrollIntoView?.({ block: "start" });
    if (!focusPrepBankRef.current) return;
    focusPrepBankRef.current = false;
    section?.focus({ preventScroll: true });
  }, [view]);

  useEffect(() => {
    let cancelled = false;
    void loadDrillProgress()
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

  useEffect(() => {
    const cached = prepCacheRef.current[activeProfileKey];
    if (cached) {
      setPrepState({ profileKey: activeProfileKey, bank: cached, loading: false, error: null });
      return;
    }

    let cancelled = false;
    setPrepState({ profileKey: activeProfileKey, bank: null, loading: true, error: null });
    void apiFetch<PrepBank>(`/api/v1/interview-prep/${encodeURIComponent(activeProfileKey)}`)
      .then((bank) => {
        if (cancelled) return;
        prepCacheRef.current[activeProfileKey] = bank;
        setPrepState({ profileKey: activeProfileKey, bank, loading: false, error: null });
      })
      .catch(() => {
        if (cancelled) return;
        setPrepState({
          profileKey: activeProfileKey,
          bank: null,
          loading: false,
          error: "Couldn't load the prep bank. Try again.",
        });
      });

    return () => {
      cancelled = true;
    };
  }, [activeProfileKey, prepReloadToken]);

  useEffect(() => {
    if (resetting) return;
    const target = pendingResetFocus.current;
    if (target === "keep" && confirmingReset) {
      pendingResetFocus.current = null;
      keepProgressRef.current?.focus();
      return;
    }
    if (target === "confirm" && confirmingReset) {
      pendingResetFocus.current = null;
      confirmResetButtonRef.current?.focus();
      return;
    }
    pendingResetFocus.current = null;
    if (target === "trigger") resetTriggerRef.current?.focus();
    if (target === "progress") progressStatusRef.current?.focus();
  }, [confirmingReset, resetting]);

  const profile = profiles.find((entry) => entry.key === activeProfileKey) ?? profiles[0];
  const profileName = profile?.displayName ?? "Career Profile";
  const presentation = profilePresentation(activeProfileKey);
  const ProfileIcon = presentation.icon;
  const drills = drillsForProfile(activeProfileKey);
  const { filter: levelFilter, fromDefault: levelFromDefault } = resolveLevelFilter(
    drills,
    levelChoice,
    defaultLevel,
  );
  const visibleDrills = drills.filter((drill) => drillSuitsLevel(drill.id, levelFilter));
  const profileProgress = progress[activeProfileKey] ?? {};
  const drilledCount = drills.filter((drill) => profileProgress[drill.id]).length;
  const firstUnrated = visibleDrills.find((drill) => !profileProgress[drill.id]);
  const currentDrill =
    visibleDrills.find((drill) => drill.id === activeDrillId) ?? visibleDrills[0] ?? null;
  const currentIndex = currentDrill ? visibleDrills.indexOf(currentDrill) : -1;
  const currentKey = currentDrill ? `${activeProfileKey}:${currentDrill.id}` : "";
  const targetLevel = defaultLevel?.trim().toLowerCase() ?? "";
  // Only when no drill of the competency is written for the target level.
  const levelGap =
    currentDrill &&
    isLearningLevel(targetLevel) &&
    !drills.some(
      (drill) =>
        drill.competencyKey === currentDrill.competencyKey && drillSuitsLevel(drill.id, targetLevel),
    )
      ? otherLevelsText(currentDrill.id, targetLevel)
      : null;
  // The Prep Bank may cover the target level where the drills do not.
  const levelQuestion =
    levelGap && currentDrill && prepState.profileKey === activeProfileKey
      ? prepState.bank?.items.find(
          (item) =>
            item.competencyKey === currentDrill.competencyKey && item.level === targetLevel,
        )
      : undefined;
  const revealed = currentKey !== "" && revealedFor === currentKey;
  const storedRating = currentDrill ? (profileProgress[currentDrill.id]?.rating ?? null) : null;
  // Radios, coaching and the finish block speak for this attempt only, so the same rating saves again.
  const currentAttempt = attempt?.key === currentKey ? attempt : null;
  const pendingRating = pending?.key === currentKey ? pending.rating : null;
  const ratingCopy = currentAttempt ? drillRatingOption(currentAttempt.rating) : null;
  const next =
    currentDrill && currentAttempt?.saved
      ? nextPractice(
          visibleDrills,
          currentDrill,
          (drill) => profileProgress[drill.id]?.rating === "needs-practice",
          (drill) => ratedThisVisit.has(`${activeProfileKey}:${drill.id}`),
        )
      : null;
  const unsavedDraft = Object.entries(drillAnswerDrafts).some(([key, text]) => {
    const [profileKey, drillId] = key.split(":");
    return text.trim() !== (savedDrafts[profileKey]?.[drillId] ?? "");
  });
  useUnsavedChanges(unsavedDraft);
  const currentSaving = savingKeys.has(currentKey);
  // Saving keeps the radios enabled (aria-disabled) so focus stays on the chosen rating.
  const ratingsDisabled = progressState !== "ready" || resetting || confirmingReset;
  const currentChecklist = currentKey ? checklists[currentKey] : undefined;
  const suggestedIndex = currentDrill
    ? checklistSuggestion(currentChecklist, currentDrill.keyPoints.length, drillRatingOptions.length)
    : null;
  const suggestedRating = suggestedIndex === null ? null : drillRatingOptions[suggestedIndex].value;
  const currentEvaluation =
    currentKey && currentDrill
      ? (coach.evaluations[
          answerCoachEvaluationKey("interview_drill", activeProfileKey, currentDrill.id)
        ] ?? null)
      : null;
  const hasLocalDraft =
    currentKey !== "" && Object.prototype.hasOwnProperty.call(drillAnswerDrafts, currentKey);
  const savedDraft = currentDrill ? (savedDrafts[activeProfileKey]?.[currentDrill.id] ?? null) : null;
  const effectiveDraft = hasLocalDraft
    ? (drillAnswerDrafts[currentKey] ?? "")
    : (savedDraft ?? currentEvaluation?.answer ?? "");
  const draftUnchanged = effectiveDraft.trim() === (savedDraft ?? "");
  const draftSaving = draftSavingKey !== null && draftSavingKey === currentKey;
  const draftErrorMessage = draftError?.key === currentKey ? draftError.message : null;
  const coachPending = coachPendingKey !== null && coachPendingKey === currentKey;
  const coachRequestError = coachError?.key === currentKey ? coachError.message : null;
  const coachRequestDisabled =
    coach.state !== "ready" ||
    effectiveDraft.trim().length === 0 ||
    coachPendingKey !== null ||
    !currentDrill;
  const coachHelperText =
    effectiveDraft.trim().length === 0
      ? "Write your answer to get AI feedback."
      : "Requesting feedback saves your answer and feedback to your account. Your rating stays the same.";

  useEffect(() => {
    activeKeyRef.current = currentKey;
  }, [currentKey]);

  // The list can fall back to another drill when the level changes; keep the ref on the shown one.
  const currentDrillId = currentDrill?.id ?? null;
  useEffect(() => {
    activeDrillIdRef.current = currentDrillId;
  }, [currentDrillId]);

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
  }, [revealed, currentKey]);

  useEffect(() => {
    if (!pendingDrillTitleFocusRef.current) return;
    pendingDrillTitleFocusRef.current = false;
    const title = drillTitleRef.current;
    if (!title) return;
    title.scrollIntoView?.({ block: "start" });
    title.focus({ preventScroll: true });
  }, [activeDrillId, activeProfileKey, listOpen]);

  useEffect(() => {
    const pick = focusNextRef.current;
    if (!attempt?.saved || pick?.key !== attempt.key) return;
    focusNextRef.current = null;
    const active = document.activeElement;
    // Never pull focus back from something the learner moved to while the save ran.
    if (active === pick.from || active === document.body || ratingGroupRef.current?.contains(active)) {
      nextFocusRef.current?.focus();
    }
  }, [attempt]);

  // The leave guard asks before any link to another URL. The view links keep every draft, so
  // claim their clicks on window, which runs before the guard's document listener.
  useEffect(() => {
    const keepInPage = (event: MouseEvent) => {
      if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) {
        return;
      }
      if ((event.target as Element).closest?.("[data-keeps-drafts]")) event.preventDefault();
    };
    window.addEventListener("click", keepInPage, true);
    return () => window.removeEventListener("click", keepInPage, true);
  }, []);

  const viewHref = (target: DrillView) =>
    `/drills?view=${target}&profile=${encodeURIComponent(activeProfileKey)}`;

  // Stays on this page, so typed drafts survive. False when the browser keeps the click.
  const openInPage = (event: React.MouseEvent<HTMLAnchorElement>, href: string) => {
    if (
      event.button !== 0 ||
      event.metaKey ||
      event.ctrlKey ||
      event.shiftKey ||
      event.altKey
    ) {
      return false;
    }
    event.preventDefault();
    if (`${window.location.pathname}${window.location.search}` !== href) {
      window.history.pushState(null, "", href);
    }
    return true;
  };

  const switchProfile = (key: string) => {
    if (resettingRef.current || key === activeProfileKey) return;
    const nextProfile = profiles.find((entry) => entry.key === key);
    const nextProgress = progress[key] ?? {};
    const allNextDrills = drillsForProfile(key);
    const nextLevel = resolveLevelFilter(allNextDrills, levelChoice, defaultLevel).filter;
    const nextDrills = allNextDrills.filter((drill) => drillSuitsLevel(drill.id, nextLevel));
    // A drill holding an unsaved answer comes first, so the learner finds the text again.
    const drafted = nextDrills.find((drill) => {
      const text = drillAnswerDrafts[`${key}:${drill.id}`];
      return text !== undefined && text.trim() !== (savedDrafts[key]?.[drill.id] ?? "");
    });
    const nextDrill =
      drafted ?? nextDrills.find((drill) => !nextProgress[drill.id]) ?? nextDrills[0];
    pendingRevealFocusRef.current = null;
    activeProfileKeyRef.current = key;
    activeDrillIdRef.current = nextDrill?.id ?? null;
    setActiveProfileKey(key);
    setPendingPrepFocus(null);
    setActiveDrillId(nextDrill?.id ?? null);
    activeKeyRef.current = nextDrill ? `${key}:${nextDrill.id}` : "";
    setRevealedFor(null);
    setConfirmingReset(false);
    setSaveError(false);
    setResetError(false);
    setCoachError(null);
    setAnnouncement(`Switched to ${nextProfile?.displayName ?? key} drills.`);
    const url = new URL(window.location.href);
    url.searchParams.set("view", view);
    url.searchParams.set("profile", key);
    url.searchParams.delete("drill");
    url.searchParams.delete("competency");
    url.searchParams.delete("question");
    window.history.replaceState(null, "", `${url.pathname}${url.search}${url.hash}`);
  };

  const openDrill = (drillId: string, title?: string, focusTitle = false) => {
    if (resettingRef.current) return;
    pendingRevealFocusRef.current = null;
    pendingDrillTitleFocusRef.current = focusTitle;
    setActiveDrillId(drillId);
    activeKeyRef.current = `${activeProfileKey}:${drillId}`;
    setRevealedFor(null);
    setConfirmingReset(false);
    setCoachError(null);
    const drill = drillsForProfile(activeProfileKey).find((entry) => entry.id === drillId);
    setAnnouncement(`Opened drill: ${title ?? drill?.title ?? drillId}.`);
  };

  const chooseLevel = (level: LevelFilter, focusSelect = false) => {
    if (resettingRef.current) return;
    levelChoiceRef.current = level;
    setLevelChoice(level);
    if (accountKey) writeDraft(drillLevelChoiceKey(accountKey), level);
    const nextVisible = drills.filter((drill) => drillSuitsLevel(drill.id, level));
    if (currentDrill && !nextVisible.some((drill) => drill.id === currentDrill.id)) {
      const nextDrill =
        nextVisible.find((drill) => !profileProgress[drill.id]) ?? nextVisible[0] ?? null;
      pendingRevealFocusRef.current = null;
      setActiveDrillId(nextDrill?.id ?? null);
      activeKeyRef.current = nextDrill ? `${activeProfileKey}:${nextDrill.id}` : "";
      setRevealedFor(null);
      setConfirmingReset(false);
      setCoachError(null);
    }
    setAnnouncement(
      level === "all"
        ? `Showing all ${drills.length} drills.`
        : `Showing ${nextVisible.length} of ${drills.length} drills at ${levelLabel(level)} level.`,
    );
    if (focusSelect) levelSelectRef.current?.focus();
  };

  const handleSaveDraft = () => {
    if (!currentDrill || draftsState !== "ready" || draftSavingKey !== null || draftUnchanged) {
      return;
    }
    const key = currentKey;
    const profileKey = activeProfileKey;
    const drillId = currentDrill.id;
    const text = effectiveDraft;
    setDraftError(null);
    setAnnouncement("");
    setDraftSavingKey(key);
    void saveDrillDraft(profileKey, drillId, text)
      .then((saved) => {
        if (!mountedRef.current) return;
        setSavedDrafts((previous) => {
          const group = { ...(previous[profileKey] ?? {}) };
          if (saved === null) {
            delete group[drillId];
          } else {
            group[drillId] = saved;
          }
          return { ...previous, [profileKey]: group };
        });
        // Keep the text in the box as written, so clearing it never brings back older text.
        setDrillAnswerDrafts((previous) =>
          Object.prototype.hasOwnProperty.call(previous, key)
            ? previous
            : { ...previous, [key]: text },
        );
        setDraftSavingKey((current) => (current === key ? null : current));
        if (activeKeyRef.current === key) {
          setAnnouncement(saved === null ? "Draft answer cleared." : "Draft answer saved.");
        }
      })
      .catch(() => {
        if (!mountedRef.current) return;
        setDraftSavingKey((current) => (current === key ? null : current));
        if (activeKeyRef.current === key) {
          setDraftError({ key, message: "Couldn't save your draft. Try again." });
        }
      });
  };

  const retryDrafts = () => {
    setDraftsState("loading");
    setDraftsReloadToken((token) => token + 1);
    // The retry control goes away while drafts load, so keep focus on the answer box.
    if (currentDrill) {
      document.getElementById(`drill-answer-${activeProfileKey}-${currentDrill.id}`)?.focus();
    }
  };

  const reveal = () => {
    if (!currentDrill) return;
    setAttempt(null);
    setPending(null);
    pointerPickRef.current = false;
    focusNextRef.current = null;
    pendingRevealFocusRef.current = "revealed-heading";
    setRevealedFor(currentKey);
    setAnnouncement("Key points revealed. Compare your answer, then rate it.");
  };

  const replay = () => {
    pendingRevealFocusRef.current = "reveal-button";
    setRevealedFor(null);
    setAttempt(null);
    setChecklists((previous) => {
      if (!(currentKey in previous)) return previous;
      const next = { ...previous };
      delete next[currentKey];
      return next;
    });
    setAnnouncement("Key points hidden. Replay the drill when you are ready.");
  };

  const rate = (drillId: string, rating: DrillRating) => {
    const profileKey = activeProfileKey;
    const key = `${profileKey}:${drillId}`;
    if (
      progressState !== "ready" ||
      resettingRef.current ||
      confirmingReset ||
      savingKeys.has(key)
    ) {
      return;
    }

    setPending(null);
    const previousEntry = progress[profileKey]?.[drillId];
    const optimisticEntry = {
      rating,
      updatedAt: previousEntry?.updatedAt ?? new Date().toISOString(),
    };
    setProgress((previous) => ({
      ...previous,
      [profileKey]: {
        ...(previous[profileKey] ?? {}),
        [drillId]: optimisticEntry,
      },
    }));
    setSavingKeys((previous) => new Set(previous).add(key));
    setSaveError(false);
    const previousAttempt = attempt?.key === key ? attempt : null;
    setAttempt({ key, rating, saved: false, returns: null });
    // A pointer pick moves on to the next button. Arrow keys stay in the radio group.
    focusNextRef.current = pointerPickRef.current ? { key, from: document.activeElement } : null;

    const points = drills.find((drill) => drill.id === drillId)?.keyPoints ?? [];
    const missText =
      rating === "needs-practice" ? missNoteText(points, checklists[key]?.checked) : "";

    void saveDrillRating(profileKey, drillId, rating)
      .then((response) => {
        setProgress((previous) => ({
          ...previous,
          [profileKey]: {
            ...(previous[profileKey] ?? {}),
            [drillId]: { rating: response.rating, updatedAt: response.updatedAt },
          },
        }));
        const returns = reviewReturn(response.nextReviewAt);
        setRatedThisVisit((previous) => new Set(previous).add(key));
        setAttempt((current) =>
          current?.key === key ? { key, rating: response.rating, saved: true, returns } : current,
        );
        setSavingKeys((previous) => {
          const next = new Set(previous);
          next.delete(key);
          return next;
        });
        if (activeProfileKeyRef.current === profileKey) {
          setSaveError(false);
          const option = drillRatingOption(response.rating);
          setAnnouncement(
            [`Saved rating: ${option.label}. ${option.coaching}`, returnSentence(returns), missText]
              .filter(Boolean)
              .join(" "),
          );
        }
      })
      .catch(() => {
        setAttempt((current) => (current?.key === key ? previousAttempt : current));
        setProgress((previous) => {
          const next = { ...previous };
          const group = { ...(previous[profileKey] ?? {}) };
          if (previousEntry) {
            group[drillId] = previousEntry;
          } else {
            delete group[drillId];
          }
          if (Object.keys(group).length === 0) {
            delete next[profileKey];
          } else {
            next[profileKey] = group;
          }
          return next;
        });
        setSavingKeys((previous) => {
          const next = new Set(previous);
          next.delete(key);
          return next;
        });
        if (activeProfileKeyRef.current === profileKey) {
          setSaveError(true);
        }
      });
  };

  const openResetConfirm = () => {
    if (savingKeys.size > 0) return;
    const count = drilledCount;
    setResetCount(count);
    setConfirmingReset(true);
    setSaveError(false);
    pendingResetFocus.current = "keep";
    setAnnouncement(
      `Reset ${count} saved ${count === 1 ? "rating" : "ratings"} for ${profileName}? Choose Keep progress to cancel or Reset progress to confirm.`,
    );
  };

  const cancelReset = () => {
    if (resettingRef.current) return;
    pendingResetFocus.current = "trigger";
    setConfirmingReset(false);
    setResetError(false);
    setSaveError(false);
    setAnnouncement("Reset cancelled. Saved progress kept.");
  };

  const resetProgress = () => {
    if (resettingRef.current) return;
    const profileKey = activeProfileKey;
    const count = resetCount;
    const profileNameSnapshot = profileName;
    resettingRef.current = true;
    setResetError(false);
    setResetting(true);
    void resetDrillProfileProgress(profileKey)
      .then(() => {
        resettingRef.current = false;
        setProgress((previous) => {
          if (!(profileKey in previous)) return previous;
          const next = { ...previous };
          delete next[profileKey];
          return next;
        });
        setResetting(false);
        setConfirmingReset(false);
        setRevealedFor(null);
        setRatedThisVisit(
          (previous) => new Set([...previous].filter((key) => !key.startsWith(`${profileKey}:`))),
        );
        const firstDrillId = drillsForProfile(profileKey)[0]?.id ?? null;
        setActiveDrillId(firstDrillId);
        activeKeyRef.current = firstDrillId ? `${profileKey}:${firstDrillId}` : "";
        pendingResetFocus.current = "progress";
        setAnnouncement(
          `Reset ${count} saved ${count === 1 ? "rating" : "ratings"} for ${profileNameSnapshot}.`,
        );
      })
      .catch(() => {
        resettingRef.current = false;
        setResetting(false);
        pendingResetFocus.current = "confirm";
        setResetError(true);
      });
  };

  const retryProgress = () => {
    setProgressState("loading");
    setProgressReloadToken((token) => token + 1);
  };

  const retryPrepBank = () => {
    delete prepCacheRef.current[activeProfileKey];
    setPrepReloadToken((token) => token + 1);
  };

  const handleRequestCoachFeedback = async () => {
    if (
      !currentDrill ||
      coach.state !== "ready" ||
      coachPendingKey !== null ||
      effectiveDraft.trim().length === 0
    ) {
      return;
    }

    const key = currentKey;
    const profileKey = activeProfileKey;
    const drillId = currentDrill.id;
    const answer = effectiveDraft;
    const question = currentDrill.prompt;
    const answerSignature = `${answer}\0${question}`;
    const attempt = coachAttemptsRef.current[key];
    const answerId =
      attempt && attempt.answerSignature === answerSignature
        ? attempt.answerId
        : crypto.randomUUID();
    coachAttemptsRef.current = {
      ...coachAttemptsRef.current,
      [key]: { answerSignature, answerId },
    };
    setCoachError(null);
    setAnnouncement("");
    setCoachPendingKey(key);
    try {
      const evaluation = await requestAnswerCoachFeedback("interview_drill", profileKey, drillId, {
        answerId,
        answer,
        question,
      });
      if (!mountedRef.current) return;
      coach.setEvaluation(evaluation);
      const nextAttempts = { ...coachAttemptsRef.current };
      delete nextAttempts[key];
      coachAttemptsRef.current = nextAttempts;
      setCoachPendingKey((current) => (current === key ? null : current));
      // The box then shows the answer that got feedback, unless an account draft differs from it.
      const accountDraft = savedDrafts[profileKey]?.[drillId] ?? null;
      setDrillAnswerDrafts((previous) => {
        if (!Object.prototype.hasOwnProperty.call(previous, key)) return previous;
        if (previous[key] !== answer) return previous;
        if (accountDraft !== null && accountDraft !== answer.trim()) return previous;
        const next = { ...previous };
        delete next[key];
        return next;
      });
      if (activeKeyRef.current === key) {
        setCoachError(null);
        setAnnouncement("AI feedback ready.");
      }
    } catch (caught) {
      if (!mountedRef.current) return;
      const sourceGone =
        caught instanceof ApiError &&
        ((caught.status === 404 && caught.code === "CAREER_PROFILE_NOT_FOUND") ||
          (caught.status === 400 && Boolean(caught.fieldErrors?.drillId?.length)));
      const message = sourceGone
        ? "This Interview Drill is no longer available for AI feedback. Your answer draft and rating are unchanged."
        : aiErrorMessage(caught, "Couldn't get AI feedback. Try again.");
      if (isKeyStateError(caught) || (caught instanceof ApiError && caught.code === "CONSENT_REQUIRED")) {
        void refreshAiAccess();
      }

      setCoachPendingKey((current) => (current === key ? null : current));
      if (activeKeyRef.current === key) {
        setCoachError({ key, message });
      }
    }
  };

  const pickDrill = (drillId: string) => {
    if (wideLayout) {
      openDrill(drillId);
      return;
    }
    setListOpen(false);
    openDrill(drillId, undefined, true);
  };

  const levelFilterControls = (
    <div
      className={wideLayout ? "flex flex-col gap-1.5" : "flex flex-wrap items-end gap-x-3 gap-y-2"}
    >
      <div
        className={
          wideLayout ? "flex flex-col gap-1" : "flex min-w-[9.5rem] flex-col gap-1 sm:max-w-[12rem]"
        }
      >
        <label htmlFor="drills-level" className="text-sm font-medium text-text-primary">
          Level
        </label>
        <select
          ref={levelSelectRef}
          id="drills-level"
          value={levelFilter}
          disabled={resetting}
          onChange={(event) => chooseLevel(event.target.value as LevelFilter)}
          className="field-input min-h-11 text-sm"
        >
          {levelFilters.map((level) => {
            const count =
              level === "all"
                ? drills.length
                : drills.filter((drill) => drillSuitsLevel(drill.id, level)).length;
            if (level !== "all" && count === 0) return null;
            return (
              <option key={level} value={level}>
                {level === "all" ? "All levels" : levelLabel(level)} ({count})
              </option>
            );
          })}
        </select>
      </div>
      <div
        className={
          wideLayout
            ? "flex flex-wrap items-center gap-x-2"
            : "flex min-h-11 flex-wrap items-center gap-x-2"
        }
      >
        <p className="text-sm text-text-secondary">
          Showing {visibleDrills.length} of {drills.length} drills
          {levelFilter === "all"
            ? "."
            : levelFromDefault
              ? `, starting at your target level: ${levelLabel(levelFilter)}.`
              : ` at ${levelLabel(levelFilter)} level.`}
        </p>
        {levelFromDefault && (
          <Button
            type="button"
            variant="link"
            size="sm"
            // In the narrow list column the link wraps under the line; keep its text aligned.
            className={wideLayout ? "-ml-3.5" : undefined}
            onClick={() => chooseLevel("all", true)}
          >
            Show all levels
          </Button>
        )}
      </div>
    </div>
  );

  const drillList = (
    <ol className="flex flex-col gap-2">
      {visibleDrills.map((drill, index) => {
        const current = drill.id === currentDrill.id;
        const entry = profileProgress[drill.id];
        const statusText = entry
          ? `Rated: ${drillRatingOption(entry.rating).label}`
          : drill.id === firstUnrated?.id
            ? "Up next"
            : "Not started";

        return (
          <li key={drill.id}>
            <button
              type="button"
              aria-pressed={current}
              onClick={() => pickDrill(drill.id)}
              className={cn(
                "flex min-h-11 w-full flex-col gap-1 rounded-tile border p-3 text-left transition-colors outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background",
                current
                  ? "border-primary bg-primary-subtle shadow-[inset_0_0_0_1px_var(--color-primary)]"
                  : "border-border bg-surface hover:border-border-strong hover:bg-background",
              )}
            >
              <span className="flex items-start justify-between gap-2">
                <span className="text-sm leading-snug font-medium text-text-primary">
                  {index + 1}. {drill.title}
                </span>
              </span>
              <span className="flex flex-wrap items-center gap-x-2 gap-y-1">
                <StatusPill tone="neutral">
                  <span className="sr-only">Levels: </span>
                  {drillLevelsText(drill.id)}
                </StatusPill>
                <span className="text-xs leading-relaxed text-text-secondary">
                  {drill.competencyName}
                </span>
              </span>
              {progressState === "ready" && (
                <span
                  className={cn(
                    "text-xs",
                    entry && entry.rating !== "needs-practice"
                      ? "text-success"
                      : "text-text-muted",
                  )}
                >
                  {statusText}
                </span>
              )}
            </button>
          </li>
        );
      })}
    </ol>
  );

  const profilePicker = (
    <div className="flex min-w-0 flex-col gap-1.5 sm:flex-row sm:items-center sm:gap-3">
      <label
        htmlFor="drills-career-profile"
        className="text-sm font-medium text-text-primary"
      >
        Career Profile
      </label>
      <select
        id="drills-career-profile"
        value={activeProfileKey}
        disabled={resetting}
        onChange={(event) => switchProfile(event.target.value)}
        className="field-input min-h-11 w-full text-sm sm:w-64"
      >
        {profiles.map((entry) => (
          <option key={entry.key} value={entry.key}>
            {entry.displayName}
          </option>
        ))}
      </select>
    </div>
  );

  return (
    <div className="flex flex-col gap-3">
      <nav aria-label="Practice type" className="flex flex-wrap items-center gap-2">
        {(
          [
            { value: "drills", label: "Practice drills" },
            { value: "prep-bank", label: "Prep Bank" },
          ] as const
        ).map((option) => {
          const active = view === option.value;
          return (
            <Link
              key={option.value}
              href={viewHref(option.value)}
              aria-current={active ? "page" : undefined}
              data-keeps-drafts
              onClick={(event) => openInPage(event, viewHref(option.value))}
              className={cn(
                "inline-flex min-h-11 items-center rounded-full border px-3.5 py-2 text-sm font-medium transition-colors outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background",
                active
                  ? "border-primary bg-primary-subtle text-primary shadow-[inset_0_0_0_1px_var(--color-primary)]"
                  : "border-border bg-background/40 text-text-secondary hover:border-border-strong hover:text-text-primary",
              )}
            >
              {option.label}
            </Link>
          );
        })}
      </nav>

      <section
        aria-label="Career Profile and drill progress"
        className="flex flex-col gap-2 rounded-panel border border-border bg-surface p-3 shadow-[var(--shadow-low)] sm:flex-row sm:items-center sm:justify-between sm:gap-4 sm:p-3.5"
      >
        {wideLayout ? (
          profilePicker
        ) : (
          // Below xl both pickers fold away so the prompt and answer box start on the first screen.
          <details className="group min-w-0" open={pickersOpen}>
            <summary
              onClick={(event) => {
                event.preventDefault();
                setPickersOpen((open) => !open);
              }}
              className="flex min-h-11 cursor-pointer list-none items-center justify-between gap-2 rounded-field text-sm font-medium text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]"
            >
              <span>
                <span className="sr-only">Career Profile and level: </span>
                {profileName}
                {view === "drills" && drills.length > 0
                  ? ` · ${levelFilter === "all" ? "All levels" : levelLabel(levelFilter)}`
                  : ""}
              </span>
              <ChevronRight
                aria-hidden
                className="size-4 shrink-0 transition-transform group-open:rotate-90"
              />
            </summary>
            <div className="flex flex-col gap-3 pt-2">
              {profilePicker}
              {view === "drills" && currentDrill && levelFilterControls}
            </div>
          </details>
        )}

        {view === "drills" && drills.length > 0 && (
          <div className="flex flex-wrap items-center justify-between gap-2 border-t border-border pt-2 sm:flex-1 sm:justify-end sm:border-t-0 sm:pt-0">
            <p
              ref={progressStatusRef}
              tabIndex={-1}
              className="text-sm text-text-secondary outline-none"
            >
              {progressState === "ready" ? (
                <>
                  <span className="font-medium text-text-primary">
                    {drilledCount} of {drills.length} drilled
                  </span>{" "}
                  for {profileName}
                  {drilledCount === drills.length ? " · all drills rated" : ""}
                </>
              ) : progressState === "loading" ? (
                "Loading saved drill progress."
              ) : (
                "Saved drill progress unavailable."
              )}
            </p>
            {progressState === "error" && (
              <div className="flex flex-wrap items-center justify-end gap-2">
                <p role="alert" className="text-sm text-danger">
                  Couldn&apos;t load saved drill progress. Try again.
                </p>
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  className="min-h-11"
                  onClick={retryProgress}
                >
                  Retry progress
                </Button>
              </div>
            )}
          </div>
        )}
        {view === "drills" && saveError && (
          <p role="alert" className="text-sm text-danger">
            Couldn&apos;t save your rating. Try again.
          </p>
        )}
        <p role="status" aria-live="polite" className="sr-only">
          {announcement}
        </p>
      </section>

      <div hidden={view !== "drills"}>
        {!currentDrill ? (
          <Card>
            <CardContent className="flex flex-col items-start gap-2 pt-5">
              <p className="text-sm text-text-secondary">
                No Interview Drills are published for {profileName} yet. Switch to another Career
                Profile above.
              </p>
            </CardContent>
          </Card>
        ) : (
          <>
            <h2 className="sr-only">Drills for {profileName}</h2>
            {wideLayout && (
              <a
                href="#current-drill"
                onClick={(event) => {
                  event.preventDefault();
                  const title = drillTitleRef.current;
                  if (!title) return;
                  title.scrollIntoView?.({ block: "start" });
                  title.focus({ preventScroll: true });
                }}
                className="sr-only rounded-field text-sm font-medium text-primary underline-offset-4 outline-none hover:underline focus:not-sr-only focus:mb-2 focus:inline-flex focus:min-h-11 focus:items-center focus:px-1 focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
              >
                Skip to current drill
              </a>
            )}
            <div className="grid gap-5 xl:grid-cols-[19rem_minmax(0,1fr)] xl:items-start">
              {wideLayout ? (
                // The level filter tops the list column so the prompt, answer field and
                // Reveal key points stay in the first screen at 1280 and 1440 wide.
                <div className="flex min-w-0 flex-col gap-3 xl:sticky xl:top-24">
                  {levelFilterControls}
                  <aside
                    aria-label="Drill list"
                    data-profile-accent={presentation.accent}
                    className="flex min-w-0 flex-col gap-2"
                  >
                    {drillList}
                  </aside>
                </div>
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
                      {listOpen
                        ? "Choose another question"
                        : `Question ${currentIndex + 1} of ${visibleDrills.length}: ${currentDrill.title}`}
                    </span>
                    <ChevronRight
                      aria-hidden
                      className="size-4 shrink-0 transition-transform group-open:rotate-90"
                    />
                  </summary>
                  <aside
                    aria-label="Drill list"
                    data-profile-accent={presentation.accent}
                    className="max-h-80 min-w-0 overflow-y-auto border-t border-border p-3"
                  >
                    {drillList}
                  </aside>
                </details>
              )}

            <Card
              data-profile-accent={presentation.accent}
              className="min-w-0 [--card-spacing:--spacing(4)]"
            >
              <CardHeader>
                <CardTitle
                  ref={drillTitleRef}
                  id="current-drill"
                  tabIndex={-1}
                  className="scroll-mt-4 text-xl outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background sm:text-2xl"
                >
                  {currentDrill.title}
                </CardTitle>
                <div className="flex flex-wrap items-center gap-2 text-xs text-text-secondary">
                  <span className="profile-icon grid size-6 shrink-0 place-items-center rounded-field">
                    <ProfileIcon aria-hidden className="size-3.5" />
                  </span>
                  <span>{currentDrill.competencyName}</span>
                  <span aria-hidden>·</span>
                  <span>Rubric focus: {currentDrill.rubricFocus}</span>
                  {!levelGap && (
                    <>
                      <span aria-hidden>·</span>
                      <span>Levels: {drillLevelsText(currentDrill.id)}</span>
                    </>
                  )}
                </div>
                {levelGap && isLearningLevel(targetLevel) && (
                  <p className="text-sm text-text-secondary">
                    {`There is no ${levelLabel(targetLevel)} drill for this competency. This one is written for ${levelGap}.`}
                    {levelQuestion && (
                      <>
                        {" "}
                        <Link
                          href={prepBankQuestionHref(
                            activeProfileKey,
                            levelQuestion.competencyKey,
                            levelQuestion.id,
                          )}
                          data-keeps-drafts
                          onClick={(event) => {
                            const href = event.currentTarget.getAttribute("href")!;
                            if (openInPage(event, href)) focusPrepBankRef.current = true;
                          }}
                          className="rounded-field font-medium text-primary underline underline-offset-4 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]"
                        >
                          {`${levelLabel(targetLevel)} question`}
                        </Link>
                      </>
                    )}
                  </p>
                )}
              </CardHeader>
              <CardContent className="flex min-w-0 flex-col gap-3">
                <div className="rounded-tile border border-border bg-background/50 p-3.5">
                  <div className="flex flex-wrap items-center justify-between gap-x-3">
                    <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
                      Interview prompt
                    </p>
                    <SkipToAnswer targetId={`drill-answer-${activeProfileKey}-${currentDrill.id}`} />
                  </div>
                  <p className="mt-1.5 max-w-[60ch] text-base leading-relaxed text-text-primary">
                    <GlossaryText
                      text={currentDrill.prompt}
                      codeClassName={inlineCodeHeadingClassName}
                    />
                  </p>
                </div>

                <section aria-label="Answer draft" className="flex flex-col gap-1.5">
                  <h3 className="font-heading text-lg font-semibold tracking-[-0.02em] text-text-primary">
                    <label htmlFor={`drill-answer-${activeProfileKey}-${currentDrill.id}`}>
                      Write your answer (optional)
                    </label>
                  </h3>
                  <textarea
                    id={`drill-answer-${activeProfileKey}-${currentDrill.id}`}
                    value={effectiveDraft}
                    onChange={(event) => {
                      const text = event.target.value;
                      setDrillAnswerDrafts((previous) => ({
                        ...previous,
                        [currentKey]: text,
                      }));
                    }}
                    maxLength={DrillDraftMaxLength}
                    rows={4}
                    className="field-textarea scroll-mt-12"
                  />
                  {/* One compact row keeps Reveal key points in the first screen on desktop. */}
                  <div className="flex flex-wrap items-center gap-x-3 gap-y-1.5">
                    {/* Stays focusable when it turns disabled after a save, so focus is not lost. */}
                    <Button
                      type="button"
                      variant="outline"
                      className="min-h-11 data-[disabled]:pointer-events-none data-[disabled]:opacity-50"
                      disabled={draftsState !== "ready" || draftSavingKey !== null || draftUnchanged}
                      focusableWhenDisabled
                      onClick={handleSaveDraft}
                    >
                      {draftSaving ? "Saving…" : "Save draft"}
                    </Button>
                    <p className="max-w-[60ch] text-sm leading-relaxed text-text-muted">
                      Saved to your account so you can compare it with the model answer.
                    </p>
                  </div>
                  {draftErrorMessage && (
                    <p role="alert" className="text-sm text-danger">
                      {draftErrorMessage}
                    </p>
                  )}
                  {draftsState === "error" && (
                    <div className="flex flex-wrap items-center gap-2">
                      <p role="alert" className="text-sm text-danger">
                        Couldn&apos;t load your saved drafts. Try again.
                      </p>
                      <Button
                        type="button"
                        variant="outline"
                        size="sm"
                        className="min-h-11"
                        onClick={retryDrafts}
                      >
                        Retry drafts
                      </Button>
                    </div>
                  )}
                </section>

                {!revealed ? (
                  <>
                    <p className="max-w-[60ch] text-sm leading-relaxed text-text-secondary">
                      Plan your answer out loud or in notes before you reveal the key points.
                    </p>
                    <RevealRow>
                      <Button ref={revealButtonRef} data-reveal type="button" onClick={reveal}>
                        <Lightbulb aria-hidden />
                        Reveal key points
                      </Button>
                    </RevealRow>
                  </>
                ) : (
                  <div className="flex flex-col gap-4">
                    <section aria-label="Key points" className="flex flex-col gap-2">
                      <h3
                        ref={revealedHeadingRef}
                        tabIndex={-1}
                        className="font-heading text-lg font-semibold tracking-[-0.02em] text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                      >
                        Key points
                      </h3>
                      <KeyPointsChecklist
                        idPrefix={`drill-${activeProfileKey}-${currentDrill.id}`}
                        points={currentDrill.keyPoints.map((point) => renderInlineCode(point))}
                        checked={currentChecklist?.checked ?? []}
                        touched={currentChecklist?.touched ?? false}
                        ratingLabels={drillRatingOptions.map((option) => option.label)}
                        onCheckedChange={(index, value) =>
                          setChecklists((previous) => ({
                            ...previous,
                            [currentKey]: toggleChecklist(previous[currentKey], index, value),
                          }))
                        }
                      />
                    </section>

                    <section
                      aria-label="Model answer outline"
                      className="flex flex-col gap-1.5 rounded-tile border border-primary/20 bg-primary-subtle/50 p-3.5"
                    >
                      <h3 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                        Model answer outline
                      </h3>
                      <MarkdownView
                        markdown={currentDrill.modelAnswer}
                        preferredSampleLanguage={profileSampleLanguage(activeProfileKey)}
                      />
                    </section>

                    {currentDrill.sources.length > 0 && (
                      <section aria-label="Sources" className="flex flex-col gap-1.5">
                        <h3 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                          Sources
                        </h3>
                        <ul className="flex flex-col gap-1.5">
                          {currentDrill.sources.map((source) => (
                            <li key={source.url} className="max-w-[60ch] text-sm leading-relaxed text-text-secondary">
                              <a
                                href={source.url}
                                target="_blank"
                                rel="noopener noreferrer"
                                className="font-medium text-primary underline-offset-4 hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                              >
                                {source.title}
                                <span className="sr-only"> (opens in a new tab)</span>
                              </a>{" "}
                              <span className="text-xs text-text-muted">{source.publisher}</span>
                            </li>
                          ))}
                        </ul>
                      </section>
                    )}

                    <ReportProblem key={currentKey} contentType="interview_drill" contentId={currentKey} />

                    {currentDrill.followUp && (
                      <section aria-label="Follow-up probe" className="flex flex-col gap-1">
                        <h3 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                          Follow-up probe
                        </h3>
                        <p className="max-w-[60ch] text-sm leading-relaxed text-text-secondary">
                          {renderInlineCode(currentDrill.followUp)}
                        </p>
                      </section>
                    )}

                    <fieldset
                      ref={ratingGroupRef}
                      onKeyDown={(event) => {
                        pointerPickRef.current = false;
                        arrowPickRef.current = event.key.startsWith("Arrow");
                        // Tab saves too, so tabbing on never drops the pick. A click elsewhere leaves it
                        // waiting: saving on blur moved the page under the pointer.
                        if (pendingRating && ["Enter", " ", "Tab"].includes(event.key)) {
                          if (event.key !== "Tab") event.preventDefault();
                          rate(currentDrill.id, pendingRating);
                        }
                      }}
                      className="flex flex-col gap-2 border-t border-border pt-4"
                      disabled={ratingsDisabled}
                      aria-busy={currentSaving ? "true" : undefined}
                    >
                      <legend className="font-heading text-lg font-semibold tracking-[-0.02em] text-text-primary">
                        How did that answer compare?
                      </legend>
                      <p className="max-w-[60ch] text-sm leading-relaxed text-text-muted">
                        {suggestedRating
                          ? "The suggested rating comes from the points you ticked. Pick the closest match to save it and see your next step."
                          : "Pick the closest match to save it and see your next step."}
                      </p>
                      {storedRating && !currentAttempt && (
                        <p className="max-w-[60ch] text-sm leading-relaxed text-text-secondary">
                          Last time: {drillRatingOption(storedRating).label}
                        </p>
                      )}
                      <div className="flex flex-col gap-2">
                        {drillRatingOptions.map((option) => {
                          const checked = (pendingRating ?? currentAttempt?.rating) === option.value;
                          const descriptionId = `${currentDrill.id}-rating-${option.value}-desc`;
                          const suggested = suggestedRating === option.value;
                          const suggestedId = `${descriptionId}-suggested`;

                          return (
                            <label
                              key={option.value}
                              onPointerDown={() => {
                                pointerPickRef.current = true;
                                arrowPickRef.current = false;
                              }}
                              className={cn(
                                "flex min-h-11 cursor-pointer items-start gap-3 rounded-field border p-3 text-sm transition-colors has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-[var(--color-focus-ring)] has-[:focus-visible]:ring-offset-2 has-[:focus-visible]:ring-offset-surface",
                                checked
                                  ? "border-primary bg-primary-subtle shadow-[inset_0_0_0_1px_var(--color-primary)]"
                                  : "border-border bg-background/40 hover:border-border-strong hover:bg-background",
                              )}
                            >
                              <input
                                type="radio"
                                name={`rating-${currentDrill.id}`}
                                value={option.value}
                                className="radio mt-0.5"
                                aria-label={option.label}
                                aria-describedby={
                                  suggested ? `${suggestedId} ${descriptionId}` : descriptionId
                                }
                                aria-disabled={currentSaving ? "true" : undefined}
                                checked={checked}
                                disabled={ratingsDisabled}
                                onChange={() => {
                                  const arrowed = arrowPickRef.current;
                                  arrowPickRef.current = false;
                                  if (!arrowed) rate(currentDrill.id, option.value);
                                  // While a save runs, a pick is ignored, as a click is.
                                  else if (!currentSaving) {
                                    setPending({ key: currentKey, rating: option.value });
                                  }
                                }}
                                // A click on the radio the arrows chose fires no change event.
                                onClick={() => {
                                  if (pendingRating === option.value) rate(currentDrill.id, option.value);
                                }}
                              />
                              <span className="flex min-w-0 flex-col gap-0.5">
                                <span className="flex flex-wrap items-center gap-2">
                                  <span className="font-medium text-text-primary">{option.label}</span>
                                  {suggested && (
                                    <StatusPill tone="primary">
                                      <span id={suggestedId}>Suggested</span>
                                    </StatusPill>
                                  )}
                                </span>
                                <span
                                  id={descriptionId}
                                  className="max-w-[60ch] text-sm leading-relaxed text-text-secondary"
                                >
                                  {option.definition}
                                </span>
                              </span>
                            </label>
                          );
                        })}
                      </div>
                      <p aria-live="polite" className="text-sm text-text-secondary">
                        {pendingRating ? "Press Enter or Space to save this rating." : ""}
                      </p>
                    </fieldset>

                    {currentAttempt?.saved && (
                      <FinishBlock
                        returns={currentAttempt.returns}
                        nextLabel={next ? (next.weak ? "Next weak drill" : "Next drill") : null}
                        onNext={() => {
                          if (next) openDrill(next.item.id, undefined, true);
                        }}
                        focusRef={nextFocusRef}
                        unsavedAnswer={hasLocalDraft && !draftUnchanged}
                        note={
                          currentAttempt.rating === "needs-practice" && (
                            <MissNote
                              points={currentDrill.keyPoints}
                              checked={currentChecklist?.checked}
                            />
                          )
                        }
                      />
                    )}

                    {/* After a miss the "Next time" note says what to do; no second card. */}
                    {ratingCopy && currentAttempt?.rating !== "needs-practice" && (
                      <section
                        aria-label="Coaching feedback"
                        className="flex flex-col gap-1 rounded-tile border border-border bg-surface p-3.5"
                      >
                        <h3 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                          Next step
                        </h3>
                        <p className="max-w-[60ch] text-sm leading-relaxed text-text-secondary">
                          {ratingCopy.coaching} Keep the rubric focus in mind:{" "}
                          <span className="font-medium text-text-primary">
                            {currentDrill.rubricFocus}
                          </span>
                          .
                        </p>
                      </section>
                    )}

                    <div className="flex flex-wrap items-center gap-2">
                      <Button type="button" variant="outline" onClick={replay}>
                        <RotateCcw aria-hidden className="size-4" />
                        Replay drill
                      </Button>
                    </div>
                  </div>
                )}

                <AnswerCoachPanel
                  evaluation={currentEvaluation}
                  loadState={coach.state}
                  onRetryLoad={coach.retry}
                  pending={coachPending}
                  requestError={coachRequestError}
                  requestDisabled={coachRequestDisabled}
                  helperId={`drill-answer-coach-helper-${activeProfileKey}-${currentDrill.id}`}
                  helperText={coachHelperText}
                  onRequest={() => void handleRequestCoachFeedback()}
                />
              </CardContent>
            </Card>
            </div>
            {/* Below the drill task, so it never pushes the prompt and answer box down. */}
            <div className="mt-3 flex flex-col items-start gap-2">
              {progressState === "ready" &&
                drilledCount > 0 &&
                (confirmingReset ? (
                  <div
                    role="group"
                    aria-label="Confirm reset progress"
                    onKeyDown={(event) => {
                      if (event.key === "Escape") {
                        event.preventDefault();
                        cancelReset();
                      }
                    }}
                    className="flex flex-wrap items-center gap-2"
                  >
                    <span className="text-xs text-text-secondary">
                      Reset {resetCount} saved {resetCount === 1 ? "rating" : "ratings"} for{" "}
                      {profileName}?
                    </span>
                    <Button
                      ref={keepProgressRef}
                      type="button"
                      variant="outline"
                      size="sm"
                      onClick={cancelReset}
                      disabled={resetting}
                    >
                      Keep progress
                    </Button>
                    <Button
                      ref={confirmResetButtonRef}
                      type="button"
                      variant="destructiveOutline"
                      size="sm"
                      onClick={resetProgress}
                      disabled={resetting || savingKeys.size > 0}
                    >
                      Reset progress
                    </Button>
                  </div>
                ) : (
                  <Button
                    ref={resetTriggerRef}
                    type="button"
                    variant="outline"
                    size="sm"
                    onClick={openResetConfirm}
                    disabled={savingKeys.size > 0}
                  >
                    <RotateCcw aria-hidden className="size-4" />
                    Reset progress
                  </Button>
                ))}
              {resetError && (
                <p role="alert" className="text-sm text-danger">
                  Couldn&apos;t reset progress. Try again.
                </p>
              )}
            </div>
          </>
        )}
      </div>

      <div hidden={view !== "prep-bank"}>
        <PrepBankPanel
          key={activeProfileKey}
          profileName={profileName}
          bank={prepState.profileKey === activeProfileKey ? prepState.bank : null}
          loading={prepState.profileKey === activeProfileKey ? prepState.loading : true}
          error={prepState.profileKey === activeProfileKey ? prepState.error : null}
          onRetry={retryPrepBank}
          initialCompetencyKey={
            pendingPrepFocus?.profileKey === activeProfileKey
              ? pendingPrepFocus.competencyKey
              : null
          }
          initialQuestionId={
            pendingPrepFocus?.profileKey === activeProfileKey
              ? pendingPrepFocus.questionId
              : null
          }
          onInitialPrefillApplied={
            pendingPrepFocus?.profileKey === activeProfileKey
              ? clearPendingPrepFocus
              : undefined
          }
          defaultLevel={defaultLevel}
          accountKey={accountKey}
          draftStore={{
            profileKey: activeProfileKey,
            drafts: prepDrafts,
            setDrafts: setPrepDrafts,
          }}
        />
      </div>
    </div>
  );
}
