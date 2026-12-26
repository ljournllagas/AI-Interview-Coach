export type AnswerLibrarySource =
  | "prep_bank"
  | "practice_drill"
  | "interview"
  | "coding_attempt"
  | "answer_coach";

export type AnswerCoachSource = "prep_bank" | "interview_drill";

export type AnswerLibraryPrepBankRating = "needs-practice" | "got-it" | null;

export type AnswerLibraryCounts = {
  prepBank: number;
  practiceDrill: number;
  interview: number;
  codingAttempt: number;
  answerCoach: number;
  total: number;
};

export type AnswerLibraryPrepBankItem = {
  profileKey: string;
  profileDisplayName: string;
  competencyKey: string;
  competencyDisplayName: string;
  questionId: string;
  question: string;
  answerDraft: string;
  rating: AnswerLibraryPrepBankRating;
  saved: boolean;
  updatedAt: string;
  deepLink: string;
};

export type AnswerLibraryPracticeDrillItem = {
  drillId: string;
  sourceKind: "interview" | "prep_brief" | "job_interview";
  sourceInterviewId: string | null;
  sourcePrepBriefId: string | null;
  profileKey: string;
  profileDisplayName: string;
  competencyKey: string;
  competencyDisplayName: string;
  question: string;
  answer: string;
  originalAnswer: string | null;
  improvedAnswer: string | null;
  status: "answered" | "evaluated";
  updatedAt: string;
  deepLink: string;
  sourceDeepLink: string | null;
};

export type AnswerLibraryInterviewStatus =
  | "ready"
  | "active"
  | "paused"
  | "interrupted"
  | "expired"
  | "ended"
  | "abandoned";

export type AnswerLibraryInterviewAnswerItem = {
  interviewId: string;
  turnId: string;
  sequence: number;
  interviewStatus: AnswerLibraryInterviewStatus;
  profileKey: string;
  profileDisplayName: string;
  competencyKey: string;
  competencyDisplayName: string;
  question: string;
  answer: string;
  answeredAt: string;
  deepLink: string;
};

export type AnswerLibraryCodingLanguage = "csharp" | "python";

export type AnswerLibraryCodingStatus =
  | "passed"
  | "failed"
  | "compile_error"
  | "runtime_error"
  | "timeout";

export type AnswerLibraryCodingAttemptItem = {
  attemptId: string;
  challengeKey: string;
  challengeTitle: string;
  language: AnswerLibraryCodingLanguage;
  profileKey: string;
  profileDisplayName: string;
  status: AnswerLibraryCodingStatus;
  passedTests: number;
  totalTests: number;
  createdAt: string;
  deepLink: string;
};

export type AnswerLibraryAnswerCoachItem = {
  id: string;
  source: AnswerCoachSource;
  profileKey: string;
  profileDisplayName: string;
  sourceItemId: string;
  competencyKey: string;
  competencyDisplayName: string;
  question: string;
  answer: string;
  improvedAnswer: string;
  evaluatedAt: string;
  deepLink: string;
};

export type AnswerLibraryData = {
  counts: AnswerLibraryCounts;
  prepBank: AnswerLibraryPrepBankItem[];
  practiceDrills: AnswerLibraryPracticeDrillItem[];
  interviewAnswers: AnswerLibraryInterviewAnswerItem[];
  codingAttempts: AnswerLibraryCodingAttemptItem[];
  answerCoach: AnswerLibraryAnswerCoachItem[];
};

export type AnswerLibraryTabItem = {
  value: "all" | AnswerLibrarySource;
  label: string;
};

export function answerLibraryTabItems(counts: AnswerLibraryCounts): AnswerLibraryTabItem[] {
  return [
    { value: "all", label: `All (${counts.total})` },
    { value: "prep_bank", label: `Prep Bank (${counts.prepBank})` },
    { value: "practice_drill", label: `Practice Drills (${counts.practiceDrill})` },
    { value: "interview", label: `Interviews (${counts.interview})` },
    { value: "coding_attempt", label: `Coding Lab (${counts.codingAttempt})` },
    { value: "answer_coach", label: `AI feedback (${counts.answerCoach})` },
  ];
}

export function answerLibraryKindLabel(
  source: AnswerLibrarySource,
  answerCoachSource?: AnswerCoachSource,
): string {
  if (source === "answer_coach") {
    return answerCoachSource === "interview_drill"
      ? "AI feedback (Interview Drill)"
      : "AI feedback (Prep Bank)";
  }
  const labels: Record<Exclude<AnswerLibrarySource, "answer_coach">, string> = {
    prep_bank: "Prep Bank",
    practice_drill: "Practice drill",
    interview: "Interview answer",
    coding_attempt: "Coding Lab attempt",
  };
  return labels[source];
}

export function answerLibraryRatingLabel(rating: AnswerLibraryPrepBankRating): string {
  if (rating === "needs-practice") return "Needs practice";
  if (rating === "got-it") return "Got it";
  return "Not rated";
}

export function answerLibraryDrillStatusLabel(status: "answered" | "evaluated"): string {
  return status === "answered" ? "Answered" : "Evaluated";
}

export function answerLibraryAnswerCoachSourceLabel(source: AnswerCoachSource): string {
  return source === "interview_drill" ? "Interview Drill" : "Prep Bank";
}

const ratingValues = ["needs-practice", "got-it"] as const;
const drillSourceKinds = ["interview", "prep_brief", "job_interview"] as const;
const drillStatuses = ["answered", "evaluated"] as const;
const interviewStatuses = [
  "ready",
  "active",
  "paused",
  "interrupted",
  "expired",
  "ended",
  "abandoned",
] as const;
const codingLanguages = ["csharp", "python"] as const;
const codingStatuses = [
  "passed",
  "failed",
  "compile_error",
  "runtime_error",
  "timeout",
] as const;
const answerCoachSources = ["prep_bank", "interview_drill"] as const;

function isPlainObject(value: unknown): value is Record<string, unknown> {
  if (typeof value !== "object" || value === null || Array.isArray(value)) return false;
  const prototype = Object.getPrototypeOf(value);
  return prototype === Object.prototype || prototype === null;
}

function nonEmptyString(value: unknown): string | null {
  return typeof value === "string" && value.trim().length > 0 ? value : null;
}

function timestampString(value: unknown): string | null {
  if (typeof value !== "string" || value.trim().length === 0) return null;
  return Number.isFinite(Date.parse(value)) ? value : null;
}

function nonNegativeInteger(value: unknown): number | null {
  return typeof value === "number" && Number.isInteger(value) && value >= 0 ? value : null;
}

function positiveInteger(value: unknown): number | null {
  return typeof value === "number" && Number.isInteger(value) && value > 0 ? value : null;
}

function optionalString(value: unknown): string | null | undefined {
  if (value === null || value === undefined) return null;
  if (typeof value !== "string") return undefined;
  return value.trim().length === 0 ? null : value;
}

function oneOf<T extends string>(value: unknown, allowed: readonly T[]): T | null {
  return typeof value === "string" && (allowed as readonly string[]).includes(value)
    ? (value as T)
    : null;
}

function normalizePrepBankItem(value: unknown): AnswerLibraryPrepBankItem | null {
  if (!isPlainObject(value)) return null;
  const profileKey = nonEmptyString(value.profileKey);
  const profileDisplayName = nonEmptyString(value.profileDisplayName);
  const competencyKey = nonEmptyString(value.competencyKey);
  const competencyDisplayName = nonEmptyString(value.competencyDisplayName);
  const questionId = nonEmptyString(value.questionId);
  const question = nonEmptyString(value.question);
  const answerDraft = typeof value.answerDraft === "string" ? value.answerDraft : null;
  const saved = typeof value.saved === "boolean" ? value.saved : null;
  const updatedAt = timestampString(value.updatedAt);
  const deepLink = nonEmptyString(value.deepLink);
  let rating: AnswerLibraryPrepBankRating;
  if (value.rating === null) {
    rating = null;
  } else {
    const parsedRating = oneOf(value.rating, ratingValues);
    if (!parsedRating) return null;
    rating = parsedRating;
  }

  if (
    !profileKey ||
    !profileDisplayName ||
    !competencyKey ||
    !competencyDisplayName ||
    !questionId ||
    !question ||
    answerDraft === null ||
    saved === null ||
    !updatedAt ||
    !deepLink
  ) {
    return null;
  }

  return {
    profileKey,
    profileDisplayName,
    competencyKey,
    competencyDisplayName,
    questionId,
    question,
    answerDraft,
    rating,
    saved,
    updatedAt,
    deepLink,
  };
}

function normalizePracticeDrillItem(value: unknown): AnswerLibraryPracticeDrillItem | null {
  if (!isPlainObject(value)) return null;
  const drillId = nonEmptyString(value.drillId);
  const sourceKind = oneOf(value.sourceKind, drillSourceKinds);
  const sourceInterviewId = optionalString(value.sourceInterviewId);
  const sourcePrepBriefId = optionalString(value.sourcePrepBriefId);
  const profileKey = nonEmptyString(value.profileKey);
  const profileDisplayName = nonEmptyString(value.profileDisplayName);
  const competencyKey = nonEmptyString(value.competencyKey);
  const competencyDisplayName = nonEmptyString(value.competencyDisplayName);
  const question = nonEmptyString(value.question);
  const answer = nonEmptyString(value.answer);
  const originalAnswer = optionalString(value.originalAnswer);
  const improvedAnswer = optionalString(value.improvedAnswer);
  const status = oneOf(value.status, drillStatuses);
  const updatedAt = timestampString(value.updatedAt);
  const deepLink = nonEmptyString(value.deepLink);
  const sourceDeepLink = optionalString(value.sourceDeepLink);

  if (
    !drillId ||
    !sourceKind ||
    sourceInterviewId === undefined ||
    sourcePrepBriefId === undefined ||
    !profileKey ||
    !profileDisplayName ||
    !competencyKey ||
    !competencyDisplayName ||
    !question ||
    !answer ||
    originalAnswer === undefined ||
    improvedAnswer === undefined ||
    !status ||
    !updatedAt ||
    !deepLink ||
    sourceDeepLink === undefined
  ) {
    return null;
  }

  return {
    drillId,
    sourceKind,
    sourceInterviewId,
    sourcePrepBriefId,
    profileKey,
    profileDisplayName,
    competencyKey,
    competencyDisplayName,
    question,
    answer,
    originalAnswer,
    improvedAnswer,
    status,
    updatedAt,
    deepLink,
    sourceDeepLink,
  };
}

function normalizeInterviewAnswerItem(value: unknown): AnswerLibraryInterviewAnswerItem | null {
  if (!isPlainObject(value)) return null;
  const interviewId = nonEmptyString(value.interviewId);
  const turnId = nonEmptyString(value.turnId);
  const sequence = positiveInteger(value.sequence);
  const interviewStatus = oneOf(value.interviewStatus, interviewStatuses);
  const profileKey = nonEmptyString(value.profileKey);
  const profileDisplayName = nonEmptyString(value.profileDisplayName);
  const competencyKey = nonEmptyString(value.competencyKey);
  const competencyDisplayName = nonEmptyString(value.competencyDisplayName);
  const question = nonEmptyString(value.question);
  const answer = nonEmptyString(value.answer);
  const answeredAt = timestampString(value.answeredAt);
  const deepLink = nonEmptyString(value.deepLink);

  if (
    !interviewId ||
    !turnId ||
    sequence === null ||
    !interviewStatus ||
    !profileKey ||
    !profileDisplayName ||
    !competencyKey ||
    !competencyDisplayName ||
    !question ||
    !answer ||
    !answeredAt ||
    !deepLink
  ) {
    return null;
  }

  return {
    interviewId,
    turnId,
    sequence,
    interviewStatus,
    profileKey,
    profileDisplayName,
    competencyKey,
    competencyDisplayName,
    question,
    answer,
    answeredAt,
    deepLink,
  };
}

function normalizeCodingAttemptItem(value: unknown): AnswerLibraryCodingAttemptItem | null {
  if (!isPlainObject(value)) return null;
  const attemptId = nonEmptyString(value.attemptId);
  const challengeKey = nonEmptyString(value.challengeKey);
  const challengeTitle = nonEmptyString(value.challengeTitle);
  const language = oneOf(value.language, codingLanguages);
  const profileKey = nonEmptyString(value.profileKey);
  const profileDisplayName = nonEmptyString(value.profileDisplayName);
  const status = oneOf(value.status, codingStatuses);
  const passedTests = nonNegativeInteger(value.passedTests);
  const totalTests = nonNegativeInteger(value.totalTests);
  const createdAt = timestampString(value.createdAt);
  const deepLink = nonEmptyString(value.deepLink);

  if (
    !attemptId ||
    !challengeKey ||
    !challengeTitle ||
    !language ||
    !profileKey ||
    !profileDisplayName ||
    !status ||
    passedTests === null ||
    totalTests === null ||
    !createdAt ||
    !deepLink
  ) {
    return null;
  }

  return {
    attemptId,
    challengeKey,
    challengeTitle,
    language,
    profileKey,
    profileDisplayName,
    status,
    passedTests,
    totalTests,
    createdAt,
    deepLink,
  };
}

function normalizeAnswerCoachItem(value: unknown): AnswerLibraryAnswerCoachItem | null {
  if (!isPlainObject(value)) return null;
  const id = nonEmptyString(value.id);
  const source = oneOf(value.source, answerCoachSources);
  const profileKey = nonEmptyString(value.profileKey);
  const profileDisplayName = nonEmptyString(value.profileDisplayName);
  const sourceItemId = nonEmptyString(value.sourceItemId);
  const competencyKey = nonEmptyString(value.competencyKey);
  const competencyDisplayName = nonEmptyString(value.competencyDisplayName);
  const question = nonEmptyString(value.question);
  const answer = nonEmptyString(value.answer);
  const improvedAnswer = typeof value.improvedAnswer === "string" ? value.improvedAnswer : null;
  const evaluatedAt = timestampString(value.evaluatedAt);
  const deepLink = nonEmptyString(value.deepLink);

  if (
    !id ||
    !source ||
    !profileKey ||
    !profileDisplayName ||
    !sourceItemId ||
    !competencyKey ||
    !competencyDisplayName ||
    !question ||
    !answer ||
    improvedAnswer === null ||
    !evaluatedAt ||
    !deepLink
  ) {
    return null;
  }

  return {
    id,
    source,
    profileKey,
    profileDisplayName,
    sourceItemId,
    competencyKey,
    competencyDisplayName,
    question,
    answer,
    improvedAnswer,
    evaluatedAt,
    deepLink,
  };
}

function normalizeList<T>(
  value: unknown,
  parse: (item: unknown) => T | null,
  identity: (item: T) => string,
): T[] {
  if (!Array.isArray(value)) return [];
  const seen = new Set<string>();
  const result: T[] = [];
  for (const raw of value) {
    let item: T | null;
    try {
      item = parse(raw);
    } catch {
      item = null;
    }
    if (!item) continue;
    const key = identity(item);
    if (seen.has(key)) continue;
    seen.add(key);
    result.push(item);
  }
  return result;
}

function readCount(counts: Record<string, unknown> | null, key: string, fallback: number): number {
  if (!counts) return fallback;
  return nonNegativeInteger(counts[key]) ?? fallback;
}

/** Defensively normalizes any unknown payload into answer library data. Never throws. */
export function normalizeAnswerLibrary(value: unknown): AnswerLibraryData | null {
  if (!isPlainObject(value)) return null;
  const prepBank = normalizeList(
    value.prepBank,
    normalizePrepBankItem,
    (item) => `${item.profileKey}\u0000${item.questionId}`,
  );
  const practiceDrills = normalizeList(
    value.practiceDrills,
    normalizePracticeDrillItem,
    (item) => item.drillId,
  );
  const interviewAnswers = normalizeList(
    value.interviewAnswers,
    normalizeInterviewAnswerItem,
    (item) => `${item.interviewId}\u0000${item.turnId}`,
  );
  const codingAttempts = normalizeList(
    value.codingAttempts,
    normalizeCodingAttemptItem,
    (item) => item.attemptId,
  );
  const answerCoach = normalizeList(
    value.answerCoach,
    normalizeAnswerCoachItem,
    (item) => item.id,
  );
  const rawCounts = isPlainObject(value.counts) ? value.counts : null;
  const prepBankCount = readCount(rawCounts, "prepBank", prepBank.length);
  const practiceDrillCount = readCount(rawCounts, "practiceDrill", practiceDrills.length);
  const interviewCount = readCount(rawCounts, "interview", interviewAnswers.length);
  const codingAttemptCount = readCount(rawCounts, "codingAttempt", codingAttempts.length);
  const answerCoachCount = readCount(rawCounts, "answerCoach", answerCoach.length);

  return {
    counts: {
      prepBank: prepBankCount,
      practiceDrill: practiceDrillCount,
      interview: interviewCount,
      codingAttempt: codingAttemptCount,
      answerCoach: answerCoachCount,
      total:
        prepBankCount +
        practiceDrillCount +
        interviewCount +
        codingAttemptCount +
        answerCoachCount,
    },
    prepBank,
    practiceDrills,
    interviewAnswers,
    codingAttempts,
    answerCoach,
  };
}
