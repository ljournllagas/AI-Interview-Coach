"use client";

import { ArrowRight } from "lucide-react";
import { type ReactNode, type RefObject, useEffect, useId, useRef, useState } from "react";

import {
  checklistSuggestion,
  EMPTY_CHECKLIST,
  KeyPointsChecklist,
  toggleChecklist,
  type ChecklistState,
} from "@/components/drills/key-points-checklist";
import { rubricSignalParts } from "@/components/drills/prep-bank-panel";
import {
  glossaryRecallLegend,
  glossaryRecallPoints,
} from "@/components/glossary/glossary-recall-points";
import { MarkdownView } from "@/components/markdown/markdown-view";
import { QuizOptionRationales } from "@/components/study/quiz-option-rationales";
import { Button } from "@/components/ui/button";
import { StatusPill } from "@/components/ui/status-pill";
import { apiFetch } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import { formatManilaDate } from "@/lib/dates";
import {
  drillRatingOptions,
  drillsForProfile,
  type DrillRating,
  type InterviewDrill,
} from "@/lib/drills/interview-drills";
import { loadDrillProgress, saveDrillRating, type DrillProgressEntry } from "@/lib/drills/progress";
import {
  renderInlineCode,
  stripInlineCodeDelimiters,
} from "@/lib/glossary/inline-code";
import { loadPrepBankProgress, savePrepBankProgress } from "@/lib/prep-bank/progress";
import {
  EMPTY_PREP_BANK_PROGRESS_ENTRY,
  PrepBankDraftMaxLength,
  type PrepBankProgressEntry,
  type PrepBankRating,
} from "@/lib/prep-bank/types";
import { learningLevels } from "@/lib/career-profiles/types";
import { manilaDayKey, ratedOnDay } from "@/lib/review/plan-drills";
import type { PlanPrepBankQuestion } from "@/lib/review/plan-prep-bank";
import {
  reviewRatingLabel,
  type ReviewCompletionRequest,
  type ReviewCompletionView,
  type ReviewExplainBackContent,
  type ReviewGlossaryContent,
  type ReviewItemView,
  type ReviewPrepBankContent,
  type ReviewQuizQuestion,
} from "@/lib/review/types";
import type { StudyQuizAnswerResultView } from "@/lib/study/types";

/** What the board shows after an in-place recall is recorded. */
export type ReviewRecallResult = {
  /** Short visible and announced summary, e.g. "Saved rating: Solid. Next review on Jan 3, 2027." */
  message: string;
  nextReviewAt: string;
};

/** The board's "Next item" control, shown in the item once its recall is saved. */
export type ReviewRecallNext = {
  label: string;
  onNext: () => void;
};

type RatingChoice<T extends string> = { value: T; label: string };

type TwoLevelRating = "needs-practice" | "got-it";

const twoLevelRatings: RatingChoice<TwoLevelRating>[] = [
  { value: "needs-practice", label: "Needs practice" },
  { value: "got-it", label: "Got it" },
];

const twoLevelLabels = twoLevelRatings.map((option) => option.label);

/** Interview Drill ratings with Today's review's canonical labels; stored values are unchanged. */
const drillRatings: RatingChoice<DrillRating>[] = drillRatingOptions.map((option) => ({
  value: option.value,
  label: reviewRatingLabel(option.value),
}));

const drillRatingLabels = drillRatings.map((option) => option.label);

const headingClassName =
  "rounded-field font-heading text-base font-semibold tracking-[-0.02em] text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background";

function twoLevelLabel(value: TwoLevelRating): string {
  return reviewRatingLabel(value);
}

/** Checklist ticks for one recall visit; the list only suggests a rating and never saves one. */
function useChecklist() {
  const [state, setState] = useState<ChecklistState>(EMPTY_CHECKLIST);
  const idPrefix = `review-${useId().replace(/[^a-zA-Z0-9_-]/g, "")}`;
  return {
    idPrefix,
    checked: state.checked,
    touched: state.touched,
    onCheckedChange: (index: number, value: boolean) =>
      setState((previous) => toggleChecklist(previous, index, value)),
    /** The rating the ticks suggest, from the same rule as the checklist's own line. */
    suggest: <T extends string>(options: readonly RatingChoice<T>[], total: number): T | null => {
      const index = checklistSuggestion(state, total, options.length);
      return index === null ? null : (options[index]?.value ?? null);
    },
  };
}

function nonEmpty(value: string | null | undefined): string | null {
  if (typeof value !== "string") return null;
  const trimmed = value.trim();
  return trimmed.length > 0 ? trimmed : null;
}

function validQuizQuestion(value: ReviewQuizQuestion | null | undefined): ReviewQuizQuestion | null {
  if (!value || typeof value !== "object") return null;
  const prompt = nonEmpty(value.prompt);
  if (!prompt) return null;
  if (!Array.isArray(value.options) || value.options.length < 2) return null;
  if (value.options.some((option) => nonEmpty(option) === null)) return null;
  return value;
}

function validPrepBankContent(
  value: ReviewPrepBankContent | null | undefined,
): ReviewPrepBankContent | null {
  if (!value || typeof value !== "object") return null;
  if (!nonEmpty(value.modelAnswer) || !nonEmpty(value.rubricSignal)) return null;
  const source = value.source;
  if (!source || typeof source !== "object") return null;
  if (!nonEmpty(source.title) || !nonEmpty(source.publisher) || !nonEmpty(source.url)) return null;
  return value;
}

function validGlossaryContent(
  value: ReviewGlossaryContent | null | undefined,
): ReviewGlossaryContent | null {
  if (!value || typeof value !== "object") return null;
  const definition = nonEmpty(value.definition);
  if (!definition) return null;
  return { definition, example: nonEmpty(value.example) };
}

function validExplainBackContent(
  value: ReviewExplainBackContent | null | undefined,
): ReviewExplainBackContent | null {
  if (!value || typeof value !== "object") return null;
  const prompt = nonEmpty(value.prompt);
  const modelAnswer = nonEmpty(value.modelAnswer);
  if (!prompt || !modelAnswer) return null;
  if (!Array.isArray(value.keyPoints)) return null;
  const keyPoints: string[] = [];
  for (const rawPoint of value.keyPoints) {
    const point = nonEmpty(rawPoint);
    if (!point) continue;
    keyPoints.push(point);
    if (keyPoints.length === 5) break;
  }
  if (keyPoints.length < 2) return null;
  return { prompt, keyPoints, modelAnswer };
}

/**
 * The drill an item recalls. A Learning Plan item recalls the drill of its competency that the board
 * picked for this session (`planDrillId`; null when none is eligible). Without a pick it falls back
 * to the first drill of the competency.
 */
function findDrill(item: ReviewItemView, planDrillId?: string | null): InterviewDrill | null {
  const profileKey = nonEmpty(item.profileKey);
  if (!profileKey) return null;
  if (item.source === "learning_plan") {
    const competencyKey = nonEmpty(item.competencyKey);
    if (!competencyKey || planDrillId === null) return null;
    return (
      drillsForProfile(profileKey).find(
        (row) =>
          row.competencyKey === competencyKey &&
          (planDrillId === undefined || row.id === planDrillId),
      ) ?? null
    );
  }
  const drillId = nonEmpty(item.drillId);
  if (!drillId) return null;
  return drillsForProfile(profileKey).find((row) => row.id === drillId) ?? null;
}

/** The Prep Bank content of a plan item's fallback question, or null when it can't be recalled. */
function planQuestionContent(
  item: ReviewItemView,
  question: PlanPrepBankQuestion | null | undefined,
): ReviewPrepBankContent | null {
  if (!question || question.profileKey !== nonEmpty(item.profileKey)) return null;
  if (!nonEmpty(question.id) || !nonEmpty(question.question)) return null;
  return validPrepBankContent({
    modelAnswer: question.modelAnswer,
    rubricSignal: question.rubricSignal,
    source: question.source,
  });
}

/**
 * True when the item can be practised in place on Today's review. For a Learning Plan item, pass the
 * board's drill pick for this session (null: no drill is eligible) and, when there's no drill, the
 * Prep Bank question it falls back to; with neither there's no in-place recall.
 */
export function reviewRecallAvailable(
  item: ReviewItemView,
  planDrillId?: string | null,
  planQuestion?: PlanPrepBankQuestion | null,
): boolean {
  switch (item.source) {
    case "quiz_miss":
      return (
        nonEmpty(item.studyLessonId) !== null &&
        nonEmpty(item.quizQuestionId) !== null &&
        validQuizQuestion(item.quizQuestion) !== null
      );
    case "prep_bank":
      return (
        nonEmpty(item.profileKey) !== null &&
        nonEmpty(item.itemKey) !== null &&
        validPrepBankContent(item.prepBankContent) !== null
      );
    case "drill":
      return findDrill(item, planDrillId) !== null;
    case "learning_plan":
      return (
        findDrill(item, planDrillId) !== null || planQuestionContent(item, planQuestion) !== null
      );
    case "glossary":
      return nonEmpty(item.itemKey) !== null && validGlossaryContent(item.glossaryContent) !== null;
    case "explain_back":
      return (
        nonEmpty(item.studyLessonId) !== null &&
        nonEmpty(item.explainBackPromptId) !== null &&
        validExplainBackContent(item.explainBackContent) !== null
      );
    default:
      return false;
  }
}

async function postReviewResult(
  item: ReviewItemView,
  request: ReviewCompletionRequest,
): Promise<ReviewCompletionView> {
  return apiFetch<ReviewCompletionView>("/api/v1/review/complete", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ source: item.source, itemKey: item.itemKey, ...request }),
  });
}

function nextReviewCopy(nextReviewAt: string): string {
  return `Next review on ${formatManilaDate(nextReviewAt)}.`;
}

function planReturnCopy(nextReviewAt: string): string {
  return `This learning plan item comes back on ${formatManilaDate(nextReviewAt)}.`;
}

/** Tracks mount state and stale async epochs for one recall card. */
function useAsyncGuard() {
  const mountedRef = useRef(true);
  const epochRef = useRef(0);
  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
      epochRef.current += 1;
    };
  }, []);
  return {
    begin: () => ++epochRef.current,
    isCurrent: (epoch: number) => mountedRef.current && epoch === epochRef.current,
  };
}

/** Moves focus to the revealed heading, but only after the learner's own reveal. */
function useFocusOnReveal(revealed: boolean, headingRef: RefObject<HTMLHeadingElement | null>) {
  const requestedRef = useRef(false);
  useEffect(() => {
    if (!revealed || !requestedRef.current) return;
    requestedRef.current = false;
    headingRef.current?.focus();
  }, [revealed, headingRef]);
  return () => {
    requestedRef.current = true;
  };
}

function RecallPrompt({ children }: { children: ReactNode }) {
  return <div className="text-sm leading-relaxed text-text-primary">{children}</div>;
}

function RecallAnswerField({
  value,
  onChange,
  hint,
  maxLength,
}: {
  value: string;
  onChange: (value: string) => void;
  hint: string;
  maxLength?: number;
}) {
  const fieldId = useId();
  const hintId = useId();
  return (
    <div className="flex flex-col gap-1.5">
      <label htmlFor={fieldId} className="text-sm font-medium text-text-primary">
        Your answer (optional)
      </label>
      <textarea
        id={fieldId}
        value={value}
        onChange={(event) => onChange(event.target.value)}
        aria-describedby={hintId}
        maxLength={maxLength}
        rows={3}
        className="field-textarea"
      />
      <p id={hintId} className="text-xs text-text-muted">
        {hint}
      </p>
    </div>
  );
}

function RevealToggle({
  revealed,
  controls,
  showLabel,
  hideLabel,
  ariaSuffix,
  onToggle,
}: {
  revealed: boolean;
  controls: string;
  showLabel: string;
  hideLabel: string;
  ariaSuffix: string;
  onToggle: () => void;
}) {
  const label = revealed ? hideLabel : showLabel;
  return (
    <div>
      <Button
        type="button"
        variant="outline"
        size="sm"
        className="min-h-11"
        aria-expanded={revealed}
        aria-controls={controls}
        aria-label={`${label} ${ariaSuffix}`}
        onClick={onToggle}
      >
        {label}
      </Button>
    </div>
  );
}

/**
 * The post-reveal self-rating. Buttons use aria-disabled rather than disabled while saving and after a
 * rating is recorded, so focus stays on the chosen rating instead of falling back to the page.
 */
function RecallRatingGroup<T extends string>({
  options,
  selected,
  saving,
  locked,
  ariaSuffix,
  hint,
  suggested = null,
  onRate,
}: {
  options: readonly RatingChoice<T>[];
  selected: T | null;
  saving: boolean;
  locked: boolean;
  ariaSuffix: string;
  /** Short context under the question, such as the rating saved before this visit. */
  hint?: string | null;
  /** The rating the key-point ticks suggest; marked with a "Suggested" pill, as in Prep Bank. */
  suggested?: T | null;
  onRate: (value: T) => void;
}) {
  const inactive = saving || locked;
  const suggestedId = `${useId().replace(/[^a-zA-Z0-9_-]/g, "")}-suggested`;
  return (
    <div role="group" aria-label={`Rate your recall ${ariaSuffix}`} className="flex flex-col gap-2">
      <div className="flex flex-col gap-0.5">
        <p className="text-sm font-medium text-text-primary">How well did you recall it?</p>
        {hint && <p className="text-xs text-text-muted">{hint}</p>}
      </div>
      <div className="flex flex-wrap items-center gap-2">
        {options.map((option) => (
          // The Suggested pill sits beside its button, not inside it, so the button's visible text stays
          // part of its accessible name (WCAG 2.5.3); the button points at the pill as its description.
          <span key={option.value} className="inline-flex items-center gap-1.5">
            <Button
              type="button"
              variant="outline"
              size="sm"
              className="min-h-11 aria-disabled:cursor-not-allowed"
              aria-pressed={selected === option.value}
              aria-disabled={inactive || undefined}
              aria-label={`${option.label} ${ariaSuffix}`}
              aria-describedby={suggested === option.value ? suggestedId : undefined}
              onClick={() => {
                if (inactive) return;
                onRate(option.value);
              }}
            >
              {option.label}
            </Button>
            {suggested === option.value && (
              <span aria-hidden>
                <StatusPill tone="primary">
                  <span id={suggestedId}>Suggested</span>
                </StatusPill>
              </span>
            )}
          </span>
        ))}
      </div>
    </div>
  );
}

/**
 * Records one recall outcome per visit: a rating, or recalled/missed. A second save would climb the
 * ladder twice, so the server refuses it and the rating group locks after the first save.
 */
function useRecallRecorder(
  item: ReviewItemView,
  onReviewed: ((result: ReviewRecallResult) => void) | undefined,
  onAnnounce: ((message: string) => void) | undefined,
) {
  const guard = useAsyncGuard();
  const [saving, setSaving] = useState(false);
  const [recorded, setRecorded] = useState<ReviewRecallResult | null>(null);
  const [error, setError] = useState<string | null>(null);
  const busyRef = useRef(false);

  const recordWith = async (
    perform: () => Promise<ReviewCompletionView>,
    describe: (nextReviewAt: string) => string,
  ): Promise<boolean> => {
    if (busyRef.current || recorded) return false;
    busyRef.current = true;
    const epoch = guard.begin();
    setSaving(true);
    setError(null);
    try {
      const completion = await perform();
      if (!guard.isCurrent(epoch)) return false;
      const result = {
        message: describe(completion.nextReviewAt),
        nextReviewAt: completion.nextReviewAt,
      };
      setRecorded(result);
      onAnnounce?.(result.message);
      onReviewed?.(result);
      return true;
    } catch (caught) {
      if (!guard.isCurrent(epoch)) return false;
      setError(userMessage(caught, "Couldn't save your review. Try again."));
      return false;
    } finally {
      busyRef.current = false;
      if (guard.isCurrent(epoch)) setSaving(false);
    }
  };

  const record = (request: ReviewCompletionRequest, describe: (nextReviewAt: string) => string) =>
    recordWith(() => postReviewResult(item, request), describe);

  return { saving, recorded, error, record, recordWith };
}

function RecallFeedback({
  recorded,
  error,
  messageId,
}: {
  recorded: ReviewRecallResult | null;
  error: string | null;
  /** Lets the "Next item" control point at the saved message as its description. */
  messageId?: string;
}) {
  return (
    <>
      {recorded !== null && (
        <p id={messageId} className="text-sm font-medium text-text-primary">
          {recorded.message}
        </p>
      )}
      {error !== null && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}
    </>
  );
}

/**
 * Shown once this visit's recall is saved. It takes focus when it appears, so the next Tab doesn't
 * land on another rating, and the board moves focus on to the next open item when it's pressed.
 */
function RecallNextButton({
  next,
  ariaSuffix,
  describedBy,
}: {
  next: ReviewRecallNext | undefined;
  ariaSuffix: string;
  describedBy?: string;
}) {
  const buttonRef = useRef<HTMLButtonElement | null>(null);
  useEffect(() => {
    buttonRef.current?.focus();
  }, []);
  if (!next) return null;
  return (
    <div>
      <Button
        ref={buttonRef}
        type="button"
        variant="outline"
        size="sm"
        className="min-h-11"
        aria-label={`${next.label} after ${ariaSuffix}`}
        aria-describedby={describedBy}
        onClick={next.onNext}
      >
        {next.label}
        <ArrowRight aria-hidden />
      </Button>
    </div>
  );
}

type RecallProps = {
  item: ReviewItemView;
  ariaSuffix: string;
  onReviewed?: (result: ReviewRecallResult) => void;
  onAnnounce?: (message: string) => void;
  next?: ReviewRecallNext;
};

/**
 * The in-place recall panel for one review item. The board owns the `Practice question` toggle and
 * mounts this panel only while it is open, so each visit starts with the answer hidden.
 */
export function ReviewRecallCard({
  item,
  ariaSuffix,
  onReviewed,
  onAnnounce,
  next,
  planDrillId,
  planQuestion,
}: RecallProps & {
  /** The board's drill pick for a Learning Plan item; see `reviewRecallAvailable`. */
  planDrillId?: string | null;
  /** The Prep Bank question a Learning Plan item with no eligible drill recalls instead. */
  planQuestion?: PlanPrepBankQuestion | null;
}) {
  if (!reviewRecallAvailable(item, planDrillId, planQuestion)) return null;
  const shared = { item, ariaSuffix, onReviewed, onAnnounce, next };
  let body: ReactNode = null;
  if (item.source === "quiz_miss") {
    body = (
      <QuizRecall
        {...shared}
        lessonId={nonEmpty(item.studyLessonId)!}
        questionId={nonEmpty(item.quizQuestionId)!}
        content={validQuizQuestion(item.quizQuestion)!}
      />
    );
  } else if (item.source === "prep_bank") {
    body = (
      <PrepBankRecall
        {...shared}
        profileKey={nonEmpty(item.profileKey)!}
        questionId={nonEmpty(item.itemKey)!}
        prompt={item.title}
        content={validPrepBankContent(item.prepBankContent)!}
      />
    );
  } else if (item.source === "drill") {
    const drill = findDrill(item)!;
    body = (
      <DrillRecall {...shared} profileKey={nonEmpty(item.profileKey)!} drillId={drill.id} drill={drill} />
    );
  } else if (item.source === "learning_plan") {
    const drill = findDrill(item, planDrillId);
    body = drill ? (
      <DrillRecall
        {...shared}
        profileKey={nonEmpty(item.profileKey)!}
        drillId={drill.id}
        drill={drill}
        planReview
      />
    ) : (
      <PrepBankRecall
        {...shared}
        profileKey={nonEmpty(item.profileKey)!}
        questionId={planQuestion!.id}
        prompt={planQuestion!.question}
        content={planQuestionContent(item, planQuestion)!}
        planLevel={planQuestion!.level}
      />
    );
  } else if (item.source === "glossary") {
    body = <GlossaryRecall {...shared} content={validGlossaryContent(item.glossaryContent)!} />;
  } else if (item.source === "explain_back") {
    body = (
      <ExplainBackRecall {...shared} content={validExplainBackContent(item.explainBackContent)!} />
    );
  }
  return (
    <section
      aria-label={`Recall practice for ${stripInlineCodeDelimiters(item.title)}`}
      className="flex flex-col gap-3 border-t border-border pt-3"
    >
      {body}
    </section>
  );
}

function ExplainBackRecall({
  item,
  ariaSuffix,
  onReviewed,
  onAnnounce,
  next,
  content,
}: RecallProps & { content: ReviewExplainBackContent }) {
  const [answer, setAnswer] = useState("");
  const [revealed, setRevealed] = useState(false);
  const [selected, setSelected] = useState<TwoLevelRating | null>(null);
  const headingRef = useRef<HTMLHeadingElement | null>(null);
  const requestFocus = useFocusOnReveal(revealed, headingRef);
  const pointsId = useId();
  const messageId = useId();
  const recorder = useRecallRecorder(item, onReviewed, onAnnounce);
  const checklist = useChecklist();

  const rate = (value: TwoLevelRating) => {
    setSelected(value);
    void recorder
      .record({ outcome: value === "got-it" ? "recalled" : "missed" }, (nextReviewAt) =>
        `Saved rating: ${twoLevelLabel(value)}. ${nextReviewCopy(nextReviewAt)}`,
      )
      .then((saved) => {
        if (!saved) setSelected(null);
      });
  };

  return (
    <>
      <RecallPrompt>
        <p>{renderInlineCode(content.prompt)}</p>
      </RecallPrompt>
      <RecallAnswerField
        value={answer}
        onChange={setAnswer}
        hint="Explain it from memory first. This answer isn't saved."
      />
      <RevealToggle
        revealed={revealed}
        controls={pointsId}
        showLabel="Reveal key points"
        hideLabel="Hide key points"
        ariaSuffix={ariaSuffix}
        onToggle={() => {
          if (!revealed) requestFocus();
          setRevealed((current) => !current);
        }}
      />
      <div id={pointsId} hidden={!revealed} className="flex flex-col gap-3">
        {revealed && (
          <>
            <section aria-label="Key points" className="flex flex-col gap-2">
              <h3 ref={headingRef} tabIndex={-1} className={headingClassName}>
                Key points
              </h3>
              <KeyPointsChecklist
                idPrefix={checklist.idPrefix}
                points={content.keyPoints.map((point) => renderInlineCode(point))}
                checked={checklist.checked}
                touched={checklist.touched}
                ratingLabels={twoLevelLabels}
                onCheckedChange={checklist.onCheckedChange}
              />
            </section>
            <RecallRatingGroup
              options={twoLevelRatings}
              selected={selected}
              saving={recorder.saving}
              locked={recorder.recorded !== null}
              ariaSuffix={ariaSuffix}
              suggested={checklist.suggest(twoLevelRatings, content.keyPoints.length)}
              onRate={rate}
            />
            <RecallFeedback recorded={recorder.recorded} error={recorder.error} messageId={messageId} />
            <section
              aria-label="Model answer"
              className="flex flex-col gap-1.5 rounded-tile border border-primary/20 bg-primary-subtle/50 p-3.5"
            >
              <h3 className={headingClassName}>Model answer</h3>
              <MarkdownView markdown={content.modelAnswer} />
            </section>
            {/* Next item is the last control, after the model answer. */}
            {recorder.recorded !== null && (
              <RecallNextButton next={next} ariaSuffix={ariaSuffix} describedBy={messageId} />
            )}
          </>
        )}
      </div>
    </>
  );
}

function GlossaryRecall({
  item,
  ariaSuffix,
  onReviewed,
  onAnnounce,
  next,
  content,
}: RecallProps & { content: ReviewGlossaryContent }) {
  const [answer, setAnswer] = useState("");
  const [revealed, setRevealed] = useState(false);
  const [selected, setSelected] = useState<TwoLevelRating | null>(null);
  const headingRef = useRef<HTMLHeadingElement | null>(null);
  const requestFocus = useFocusOnReveal(revealed, headingRef);
  const definitionId = useId();
  const messageId = useId();
  const recorder = useRecallRecorder(item, onReviewed, onAnnounce);
  const checklist = useChecklist();
  // The same "Tick what you recalled" points as the glossary practice.
  const recallPoints = glossaryRecallPoints(content);

  const rate = (value: TwoLevelRating) => {
    setSelected(value);
    void recorder
      .record(
        { rating: value },
        (nextReviewAt) => `Saved rating: ${twoLevelLabel(value)}. ${nextReviewCopy(nextReviewAt)}`,
      )
      .then((saved) => {
        if (!saved) setSelected(null);
      });
  };

  return (
    <>
      <RecallPrompt>
        <p>
          What does {renderInlineCode(item.title)} mean?
        </p>
      </RecallPrompt>
      <RecallAnswerField
        value={answer}
        onChange={setAnswer}
        hint="Define it in your own words first. This answer isn't saved."
      />
      <RevealToggle
        revealed={revealed}
        controls={definitionId}
        showLabel="Reveal definition"
        hideLabel="Hide definition"
        ariaSuffix={ariaSuffix}
        onToggle={() => {
          if (!revealed) requestFocus();
          setRevealed((current) => !current);
        }}
      />
      <div id={definitionId} hidden={!revealed} className="flex flex-col gap-3">
        {revealed && (
          <>
            <section
              aria-label="Definition"
              className="flex flex-col gap-1.5 rounded-tile border border-primary/20 bg-primary-subtle/50 p-3.5"
            >
              <h3 ref={headingRef} tabIndex={-1} className={headingClassName}>
                Definition
              </h3>
              <p className="text-sm leading-relaxed text-text-secondary">
                {renderInlineCode(content.definition)}
              </p>
              {content.example && (
                <p className="text-sm leading-relaxed text-text-secondary">
                  Example: {renderInlineCode(content.example)}
                </p>
              )}
            </section>
            <KeyPointsChecklist
              idPrefix={checklist.idPrefix}
              legend={glossaryRecallLegend}
              points={recallPoints}
              checked={checklist.checked}
              touched={checklist.touched}
              ratingLabels={twoLevelLabels}
              onCheckedChange={checklist.onCheckedChange}
            />
            <RecallRatingGroup
              options={twoLevelRatings}
              selected={selected}
              saving={recorder.saving}
              locked={recorder.recorded !== null}
              ariaSuffix={ariaSuffix}
              suggested={checklist.suggest(twoLevelRatings, recallPoints.length)}
              onRate={rate}
            />
            <RecallFeedback recorded={recorder.recorded} error={recorder.error} messageId={messageId} />
            {recorder.recorded !== null && (
              <RecallNextButton next={next} ariaSuffix={ariaSuffix} describedBy={messageId} />
            )}
          </>
        )}
      </div>
    </>
  );
}

function QuizRecall({
  item,
  ariaSuffix,
  onReviewed,
  onAnnounce,
  next,
  lessonId,
  questionId,
  content,
}: RecallProps & { lessonId: string; questionId: string; content: ReviewQuizQuestion }) {
  const [selected, setSelected] = useState<number | null>(null);
  const [result, setResult] = useState<StudyQuizAnswerResultView | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const guard = useAsyncGuard();
  const groupName = useId();
  const messageId = useId();
  const recorder = useRecallRecorder(item, onReviewed, onAnnounce);

  const checkAnswer = async () => {
    if (selected === null || busy || result !== null) return;
    const epoch = guard.begin();
    setError(null);
    setBusy(true);
    try {
      const checked = await apiFetch<StudyQuizAnswerResultView>(
        `/api/v1/study-lessons/${encodeURIComponent(lessonId)}/quiz-checks`,
        {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ questionId, selectedOptionIndex: selected }),
        },
      );
      if (!guard.isCurrent(epoch)) return;
      setResult(checked);
      // Only the first check of this visit counts toward the review schedule; Try again is practice.
      if (recorder.recorded === null) {
        void recorder.record({ outcome: checked.correct ? "recalled" : "missed" }, (nextReviewAt) =>
          `${checked.correct ? "Correct" : "Incorrect"}. ${nextReviewCopy(nextReviewAt)}`,
        );
      }
    } catch (caught) {
      if (!guard.isCurrent(epoch)) return;
      setError(userMessage(caught, "Couldn't check the answer. Try again."));
    } finally {
      if (guard.isCurrent(epoch)) setBusy(false);
    }
  };

  const tryAgain = () => {
    guard.begin();
    setSelected(null);
    setResult(null);
    setError(null);
    setBusy(false);
  };

  const explanation =
    result !== null && typeof result.explanation === "string" ? result.explanation.trim() : "";

  return (
    <>
      <fieldset className="flex flex-col gap-2">
        <legend className="text-sm font-medium text-text-primary">
          {renderInlineCode(content.prompt)}
        </legend>
        <div className="flex flex-col gap-2">
          {content.options.map((option, index) => (
            <label
              key={`${index}-${option}`}
              className="flex min-h-11 cursor-pointer items-center gap-3 rounded-field border border-border bg-background/40 p-3 text-sm text-text-primary"
            >
              <input
                type="radio"
                name={`quiz-recall-${groupName}`}
                value={index}
                checked={selected === index}
                disabled={busy || result !== null}
                onChange={() => setSelected(index)}
              />
              <span>{renderInlineCode(option)}</span>
            </label>
          ))}
        </div>
      </fieldset>
      <div className="flex flex-wrap items-center gap-2">
        <Button
          type="button"
          size="sm"
          className="min-h-11"
          disabled={selected === null || busy || result !== null}
          aria-label={`Check answer ${ariaSuffix}`}
          aria-busy={busy}
          onClick={() => {
            void checkAnswer();
          }}
        >
          {busy ? "Checking…" : "Check answer"}
        </Button>
        {result !== null && (
          <Button
            type="button"
            variant="outline"
            size="sm"
            className="min-h-11"
            aria-label={`Try again ${ariaSuffix}`}
            onClick={tryAgain}
          >
            Try again
          </Button>
        )}
      </div>
      {result !== null && (
        <div
          role="status"
          className="flex flex-col gap-1 rounded-tile border border-border bg-background/50 p-3"
        >
          <p className="text-sm font-medium text-text-primary">
            {result.correct ? "Correct" : "Incorrect"}
          </p>
          <p className="text-sm leading-relaxed text-text-secondary">
            Correct answer: {renderInlineCode(content.options[result.correctOptionIndex] ?? "")}
          </p>
          {!result.correct && (
            <QuizOptionRationales
              selected={result.selectedOptionExplanation}
              correct={result.correctOptionExplanation}
            />
          )}
          {explanation !== "" && (
            <p className="text-sm leading-relaxed text-text-secondary">
              {renderInlineCode(explanation)}
            </p>
          )}
        </div>
      )}
      {error !== null && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}
      {recorder.recorded !== null && (
        <p id={messageId} className="text-sm text-text-secondary">
          {nextReviewCopy(recorder.recorded.nextReviewAt)}
        </p>
      )}
      {recorder.error !== null && (
        <p role="alert" className="text-sm text-danger">
          {recorder.error}
        </p>
      )}
      {recorder.recorded !== null && (
        <RecallNextButton next={next} ariaSuffix={ariaSuffix} describedBy={messageId} />
      )}
    </>
  );
}

function PrepBankRecall({
  item,
  ariaSuffix,
  onReviewed,
  onAnnounce,
  next,
  profileKey,
  questionId,
  prompt,
  content,
  planLevel,
}: RecallProps & {
  profileKey: string;
  /** The Prep Bank question id: the item key of a Prep Bank item, or a plan item's fallback question. */
  questionId: string;
  prompt: string;
  content: ReviewPrepBankContent;
  /**
   * Set for a Learning Plan item that recalls this question because no drill was eligible: the rating
   * is saved as this question's Prep Bank rating, then the plan item is marked reviewed, as the drill
   * path does. A Prep Bank rating saved earlier today is never overwritten from here.
   */
  planLevel?: string;
}) {
  const planReview = planLevel !== undefined;
  const itemKey = questionId;
  const [revealed, setRevealed] = useState(false);
  const [progressStatus, setProgressStatus] = useState<"loading" | "ready" | "error">("loading");
  const [entry, setEntry] = useState<PrepBankProgressEntry | null>(null);
  const [draft, setDraft] = useState("");
  const [selected, setSelected] = useState<PrepBankRating | null>(null);
  const [savingBookmark, setSavingBookmark] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);
  const progressGuard = useAsyncGuard();
  const actionGuard = useAsyncGuard();
  const headingRef = useRef<HTMLHeadingElement | null>(null);
  const requestFocus = useFocusOnReveal(revealed, headingRef);
  const answerId = useId();
  const messageId = useId();
  const recorder = useRecallRecorder(item, onReviewed, onAnnounce);
  const checklist = useChecklist();
  const signalParts = rubricSignalParts(content.rubricSignal);
  // The Prep Bank rating already saved in this visit, so a retry after a failed plan update doesn't save it twice.
  const savedPlanRatingRef = useRef<PrepBankRating | null>(null);

  const fetchProgress = (epoch: number) =>
    loadPrepBankProgress().then(
      (progress) => {
        if (!progressGuard.isCurrent(epoch)) return;
        const loaded = progress[profileKey]?.[itemKey] ?? EMPTY_PREP_BANK_PROGRESS_ENTRY;
        setEntry(loaded);
        setDraft((current) => (current === "" ? (loaded.answerDraft ?? "") : current));
        setProgressStatus("ready");
      },
      () => {
        if (progressGuard.isCurrent(epoch)) setProgressStatus("error");
      },
    );

  const loadProgress = () => {
    setProgressStatus("loading");
    void fetchProgress(progressGuard.begin());
  };

  useEffect(() => {
    void fetchProgress(progressGuard.begin());
    // Load once per visit; Retry calls loadProgress again.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // Saves a changed draft to the Prep Bank on reveal, keeping the stored rating and bookmark.
  const saveDraftIfChanged = async () => {
    if (progressStatus !== "ready" || entry === null) return;
    const nextDraft = draft.trim() === "" ? null : draft;
    if ((entry.answerDraft ?? null) === nextDraft) return;
    const epoch = actionGuard.begin();
    setActionError(null);
    try {
      const updated = await savePrepBankProgress(profileKey, itemKey, {
        rating: entry.rating,
        answerDraft: nextDraft,
        saved: entry.saved,
      });
      if (!actionGuard.isCurrent(epoch)) return;
      setEntry(updated);
    } catch (caught) {
      if (!actionGuard.isCurrent(epoch)) return;
      setActionError(userMessage(caught, "Couldn't save your draft. Try again."));
    }
  };

  const toggleSaved = async () => {
    if (progressStatus !== "ready" || entry === null || savingBookmark) return;
    const epoch = actionGuard.begin();
    setSavingBookmark(true);
    setActionError(null);
    try {
      const updated = await savePrepBankProgress(profileKey, itemKey, {
        rating: entry.rating,
        answerDraft: entry.answerDraft,
        saved: !entry.saved,
      });
      if (!actionGuard.isCurrent(epoch)) return;
      setEntry(updated);
    } catch (caught) {
      if (!actionGuard.isCurrent(epoch)) return;
      setActionError(userMessage(caught, "Couldn't update saved questions. Try again."));
    } finally {
      if (actionGuard.isCurrent(epoch)) setSavingBookmark(false);
    }
  };

  // A plan recall must not overwrite a Prep Bank rating saved today, so it waits for saved progress.
  const keptRating =
    planReview &&
    progressStatus === "ready" &&
    entry !== null &&
    entry.rating !== null &&
    ratedOnDay(entry.updatedAt, manilaDayKey(new Date()) ?? "")
      ? entry.rating
      : null;
  const planWaiting = planReview && progressStatus !== "ready";

  const rate = (value: PrepBankRating) => {
    if (planWaiting) return;
    setSelected(value);
    const label = twoLevelLabel(value);
    const saved = planReview
      ? recorder.recordWith(
          async () => {
            if (keptRating === null && savedPlanRatingRef.current !== value && entry !== null) {
              const updated = await savePrepBankProgress(profileKey, itemKey, {
                rating: value,
                answerDraft: entry.answerDraft,
                saved: entry.saved,
              });
              savedPlanRatingRef.current = value;
              setEntry(updated);
            }
            return postReviewResult(item, {});
          },
          (nextReviewAt) =>
            keptRating === null
              ? `Saved Prep Bank rating: ${label}. ${planReturnCopy(nextReviewAt)}`
              : `Today's Prep Bank rating stays ${reviewRatingLabel(keptRating)}. ${planReturnCopy(nextReviewAt)}`,
        )
      : recorder.record(
          { rating: value },
          (nextReviewAt) => `Saved rating: ${label}. ${nextReviewCopy(nextReviewAt)}`,
        );
    void saved.then((ok) => {
      if (!ok) {
        setSelected(null);
        return;
      }
      // Keep the local entry in step so a later bookmark save can't send back the old rating.
      if (!planReview) setEntry((current) => (current ? { ...current, rating: value } : current));
    });
  };

  const savedLabel = entry?.saved ? "Bookmarked" : "Bookmark";
  const savedRatingHint =
    progressStatus === "ready" && entry !== null && recorder.recorded === null
      ? entry.rating
        ? `Saved rating: ${reviewRatingLabel(entry.rating)}`
        : "Not rated yet."
      : null;
  let ratingHint = savedRatingHint;
  if (planReview && recorder.recorded === null) {
    ratingHint =
      keptRating !== null
        ? `You rated this question ${reviewRatingLabel(keptRating)} today, so that rating stays. Rating here only marks the learning plan item reviewed.`
        : [
            savedRatingHint && !savedRatingHint.endsWith(".") ? `${savedRatingHint}.` : savedRatingHint,
            "Your rating updates this Prep Bank question. The learning plan item comes back on its own schedule.",
          ]
            .filter(Boolean)
            .join(" ");
  }
  const levelLabel = planReview
    ? (learningLevels.find((option) => option.value === planLevel)?.label ?? null)
    : null;

  return (
    <>
      <RecallPrompt>
        {planReview && (
          <p className="text-xs font-medium text-text-muted">
            {levelLabel ? `Prep Bank question · ${levelLabel}` : "Prep Bank question"}
          </p>
        )}
        <p>{renderInlineCode(prompt)}</p>
      </RecallPrompt>
      {progressStatus === "loading" && (
        <p role="status" className="text-sm text-text-secondary">
          Loading saved practice progress.
        </p>
      )}
      {progressStatus === "error" && (
        <div role="alert" className="flex flex-col items-start gap-2">
          <p className="text-sm text-text-secondary">
            Couldn&apos;t load saved practice progress. Try again.
          </p>
          <Button
            type="button"
            variant="outline"
            size="sm"
            className="min-h-11"
            aria-label={`Retry saved practice progress ${ariaSuffix}`}
            onClick={loadProgress}
          >
            Retry
          </Button>
        </div>
      )}
      <RecallAnswerField
        value={draft}
        onChange={setDraft}
        maxLength={PrepBankDraftMaxLength}
        hint={
          progressStatus === "ready"
            ? "Answer from memory first. Revealing saves this as your Prep Bank draft."
            : "Answer from memory first. This answer isn't saved until your progress loads."
        }
      />
      <RevealToggle
        revealed={revealed}
        controls={answerId}
        showLabel="Reveal model answer"
        hideLabel="Hide model answer"
        ariaSuffix={ariaSuffix}
        onToggle={() => {
          if (!revealed) {
            requestFocus();
            void saveDraftIfChanged();
          }
          setRevealed((current) => !current);
        }}
      />
      <div id={answerId} hidden={!revealed} className="flex flex-col gap-4">
        {revealed && (
          <>
            <section
              aria-label="Model answer"
              className="flex flex-col gap-1.5 rounded-tile border border-primary/20 bg-primary-subtle/50 p-3.5"
            >
              <h3 ref={headingRef} tabIndex={-1} className={headingClassName}>
                Model answer
              </h3>
              <MarkdownView markdown={content.modelAnswer} />
            </section>
            <section aria-label="Source" className="flex flex-col gap-1.5">
              <h3 className={headingClassName}>Source</h3>
              <a
                href={content.source.url}
                target="_blank"
                rel="noopener noreferrer"
                className="inline-flex min-h-11 items-center gap-1.5 text-sm font-medium text-primary underline-offset-4 hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
              >
                {content.source.title}
                <span className="sr-only"> (opens in a new tab)</span>
              </a>
              <p className="text-xs text-text-muted">{content.source.publisher}</p>
            </section>
            <section
              aria-label="Rubric signal"
              className="flex flex-col gap-1.5 rounded-tile border border-border bg-surface p-3.5"
            >
              <h3 className={headingClassName}>Rubric signal</h3>
              {signalParts.points.length > 0 ? (
                <>
                  {signalParts.dimensions && (
                    <p className="text-sm leading-relaxed text-text-secondary">
                      {renderInlineCode(signalParts.dimensions)}
                    </p>
                  )}
                  <KeyPointsChecklist
                    idPrefix={checklist.idPrefix}
                    points={signalParts.points.map((point) => renderInlineCode(point))}
                    checked={checklist.checked}
                    touched={checklist.touched}
                    ratingLabels={twoLevelLabels}
                    onCheckedChange={checklist.onCheckedChange}
                  />
                </>
              ) : (
                <p className="text-sm leading-relaxed text-text-secondary">
                  {renderInlineCode(content.rubricSignal)}
                </p>
              )}
            </section>
            <RecallRatingGroup
              options={twoLevelRatings}
              selected={selected}
              saving={recorder.saving}
              locked={recorder.recorded !== null || planWaiting}
              ariaSuffix={ariaSuffix}
              hint={ratingHint}
              suggested={checklist.suggest(twoLevelRatings, signalParts.points.length)}
              onRate={rate}
            />
            <RecallFeedback recorded={recorder.recorded} error={recorder.error} messageId={messageId} />
            <div>
              <Button
                type="button"
                variant="outline"
                size="sm"
                className="min-h-11"
                aria-pressed={entry?.saved === true}
                aria-label={`${savedLabel} ${ariaSuffix}`}
                disabled={progressStatus !== "ready" || savingBookmark}
                onClick={() => {
                  void toggleSaved();
                }}
              >
                {savedLabel}
              </Button>
            </div>
            {recorder.recorded !== null && (
              <RecallNextButton next={next} ariaSuffix={ariaSuffix} describedBy={messageId} />
            )}
          </>
        )}
      </div>
      {actionError !== null && (
        <p role="alert" className="text-sm text-danger">
          {actionError}
        </p>
      )}
    </>
  );
}

function DrillRecall({
  item,
  ariaSuffix,
  onReviewed,
  onAnnounce,
  next,
  profileKey,
  drillId,
  drill,
  planReview = false,
}: RecallProps & {
  profileKey: string;
  drillId: string;
  drill: InterviewDrill;
  /**
   * True for a Learning Plan item: the rating is saved as this drill's rating, then the plan item is
   * marked reviewed, which keeps the evidence-based Learning Plan schedule. A drill rating saved
   * earlier today is never overwritten from here.
   */
  planReview?: boolean;
}) {
  const [answer, setAnswer] = useState("");
  const [showPoints, setShowPoints] = useState(false);
  const [showOutline, setShowOutline] = useState(false);
  const [progressStatus, setProgressStatus] = useState<"loading" | "ready" | "error">("loading");
  const [entry, setEntry] = useState<DrillProgressEntry | null>(null);
  const [selected, setSelected] = useState<DrillRating | null>(null);
  const progressGuard = useAsyncGuard();
  const headingRef = useRef<HTMLHeadingElement | null>(null);
  const requestFocus = useFocusOnReveal(showPoints, headingRef);
  const pointsId = useId();
  const outlineId = useId();
  const messageId = useId();
  const recorder = useRecallRecorder(item, onReviewed, onAnnounce);
  const checklist = useChecklist();
  // The drill rating already saved in this visit, so a retry after a failed plan update doesn't save it twice.
  const savedPlanRatingRef = useRef<DrillRating | null>(null);

  const fetchProgress = (epoch: number) =>
    loadDrillProgress().then(
      (progress) => {
        if (!progressGuard.isCurrent(epoch)) return;
        setEntry(progress[profileKey]?.[drillId] ?? null);
        setProgressStatus("ready");
      },
      () => {
        if (progressGuard.isCurrent(epoch)) setProgressStatus("error");
      },
    );

  const loadProgress = () => {
    setProgressStatus("loading");
    void fetchProgress(progressGuard.begin());
  };

  useEffect(() => {
    void fetchProgress(progressGuard.begin());
    // Load once per visit; Retry calls loadProgress again.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // A plan recall must not overwrite a drill rating saved today (on Interview Drills or earlier in
  // this session), so it waits for saved progress before it can rate.
  const keptRating =
    planReview &&
    progressStatus === "ready" &&
    entry !== null &&
    ratedOnDay(entry.updatedAt, manilaDayKey(new Date()) ?? "")
      ? entry.rating
      : null;
  const planWaiting = planReview && progressStatus !== "ready";

  const rate = (value: DrillRating) => {
    if (planWaiting) return;
    setSelected(value);
    const label = reviewRatingLabel(value);
    const saved = planReview
      ? recorder.recordWith(
          async () => {
            if (keptRating === null && savedPlanRatingRef.current !== value) {
              await saveDrillRating(profileKey, drillId, value);
              savedPlanRatingRef.current = value;
            }
            return postReviewResult(item, {});
          },
          (nextReviewAt) =>
            keptRating === null
              ? `Saved drill rating: ${label}. ${planReturnCopy(nextReviewAt)}`
              : `Today's drill rating stays ${reviewRatingLabel(keptRating)}. ${planReturnCopy(nextReviewAt)}`,
        )
      : recorder.record(
          { rating: value },
          (nextReviewAt) => `Saved rating: ${label}. ${nextReviewCopy(nextReviewAt)}`,
        );
    void saved.then((ok) => {
      if (!ok) setSelected(null);
    });
  };

  const followUp = drill.followUp?.trim() ?? "";
  const savedRatingHint =
    progressStatus === "ready" && recorder.recorded === null
      ? entry
        ? `Saved rating: ${reviewRatingLabel(entry.rating)}`
        : "Not rated yet."
      : null;
  let ratingHint = savedRatingHint;
  if (planReview && recorder.recorded === null) {
    ratingHint =
      keptRating !== null
        ? `You rated this drill ${reviewRatingLabel(keptRating)} today, so that rating stays. Rating here only marks the learning plan item reviewed.`
        : [
            savedRatingHint && !savedRatingHint.endsWith(".") ? `${savedRatingHint}.` : savedRatingHint,
            "Your rating updates this drill. The learning plan item comes back on its own schedule.",
          ]
            .filter(Boolean)
            .join(" ");
  }

  return (
    <>
      <RecallPrompt>
        {planReview && (
          <p className="text-xs font-medium text-text-muted">{`Drill: ${drill.title}`}</p>
        )}
        <p>{renderInlineCode(drill.prompt)}</p>
      </RecallPrompt>
      <RecallAnswerField
        value={answer}
        onChange={setAnswer}
        hint="Answer from memory first, then compare with the key points. This answer isn't saved."
      />
      <RevealToggle
        revealed={showPoints}
        controls={pointsId}
        showLabel="Reveal key points"
        hideLabel="Hide key points"
        ariaSuffix={ariaSuffix}
        onToggle={() => {
          if (showPoints) {
            setShowPoints(false);
            setShowOutline(false);
          } else {
            requestFocus();
            setShowPoints(true);
          }
        }}
      />
      <div id={pointsId} hidden={!showPoints} className="flex flex-col gap-3">
        {showPoints && (
          <>
            {progressStatus === "loading" && (
              <p role="status" className="text-sm text-text-secondary">
                Loading saved drill progress.
              </p>
            )}
            {progressStatus === "error" && (
              <div role="alert" className="flex flex-col items-start gap-2">
                <p className="text-sm text-text-secondary">
                  Couldn&apos;t load saved drill progress. Try again.
                </p>
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  className="min-h-11"
                  aria-label={`Retry saved drill progress ${ariaSuffix}`}
                  onClick={loadProgress}
                >
                  Retry
                </Button>
              </div>
            )}
            <section aria-label="Key points" className="flex flex-col gap-2">
              <h3 ref={headingRef} tabIndex={-1} className={headingClassName}>
                Key points
              </h3>
              <KeyPointsChecklist
                idPrefix={checklist.idPrefix}
                points={drill.keyPoints.map((point) => renderInlineCode(point))}
                checked={checklist.checked}
                touched={checklist.touched}
                ratingLabels={drillRatingLabels}
                onCheckedChange={checklist.onCheckedChange}
              />
            </section>
            <RecallRatingGroup
              options={drillRatings}
              selected={selected}
              saving={recorder.saving}
              locked={recorder.recorded !== null || planWaiting}
              ariaSuffix={ariaSuffix}
              hint={ratingHint}
              suggested={checklist.suggest(drillRatings, drill.keyPoints.length)}
              onRate={rate}
            />
            <RecallFeedback recorded={recorder.recorded} error={recorder.error} messageId={messageId} />
          </>
        )}
      </div>
      {showPoints && (
        <RevealToggle
          revealed={showOutline}
          controls={outlineId}
          showLabel="Reveal model outline"
          hideLabel="Hide model outline"
          ariaSuffix={ariaSuffix}
          onToggle={() => setShowOutline((current) => !current)}
        />
      )}
      <div id={outlineId} hidden={!showOutline} className="flex flex-col gap-3">
        {showPoints && showOutline && (
          <section
            aria-label="Model outline"
            className="flex flex-col gap-1.5 rounded-tile border border-primary/20 bg-primary-subtle/50 p-3.5"
          >
            <h3 className={headingClassName}>Model outline</h3>
            <MarkdownView markdown={drill.modelAnswer} />
            {followUp !== "" && (
              <p className="text-sm leading-relaxed text-text-secondary">
                Follow-up: {renderInlineCode(followUp)}
              </p>
            )}
          </section>
        )}
      </div>
      {/* Next item is the last control, after the model outline and its reveal. */}
      {showPoints && recorder.recorded !== null && (
        <RecallNextButton next={next} ariaSuffix={ariaSuffix} describedBy={messageId} />
      )}
    </>
  );
}
