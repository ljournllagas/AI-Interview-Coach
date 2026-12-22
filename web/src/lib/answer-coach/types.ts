export type AnswerCoachSource = "prep_bank" | "interview_drill";

export const AnswerCoachAnswerMaxLength = 2000;

export type AnswerCoachDimension = {
  key: string;
  displayName: string;
  score: number | null;
  assessed: boolean;
  evidence: string;
};

export type AnswerCoachFeedback = {
  dimensions: AnswerCoachDimension[];
  strengths: string[];
  weaknesses: string[];
  improvedAnswer: string;
};

export type AnswerCoachEvaluation = {
  id: string;
  source: AnswerCoachSource;
  profileKey: string;
  profileVersion: number;
  sourceItemId: string;
  competencyKey: string;
  competencyDisplayName: string;
  question: string;
  targetLevel: string;
  judgedLevel: string;
  answer: string;
  answerId: string;
  evaluatedAt: string;
  updatedAt: string;
  feedback: AnswerCoachFeedback;
};

export type AnswerCoachEvaluations = Record<string, AnswerCoachEvaluation>;

export function answerCoachEvaluationKey(
  source: AnswerCoachSource,
  profileKey: string,
  sourceItemId: string,
): string {
  return `${source}:${profileKey}:${sourceItemId}`;
}

const allowedSources = new Set<string>(["prep_bank", "interview_drill"]);

function isRecord(value: unknown): value is Record<string, unknown> {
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

function parseDimension(value: unknown): AnswerCoachDimension | null {
  if (!isRecord(value)) return null;
  const key = nonEmptyString(value.key);
  const displayName = nonEmptyString(value.displayName);
  if (!key || !displayName) return null;
  if (typeof value.assessed !== "boolean") return null;
  if (typeof value.evidence !== "string") return null;
  if (value.score !== null && (typeof value.score !== "number" || !Number.isFinite(value.score))) {
    return null;
  }

  return {
    key,
    displayName,
    score: value.score,
    assessed: value.assessed,
    evidence: value.evidence,
  };
}

function parseFeedback(value: unknown): AnswerCoachFeedback | null {
  if (!isRecord(value)) return null;
  const rawDimensions = Array.isArray(value.dimensions) ? value.dimensions : [];
  const dimensions = rawDimensions
    .map(parseDimension)
    .filter((dimension): dimension is AnswerCoachDimension => dimension !== null);
  if (dimensions.length === 0) return null;
  if (typeof value.improvedAnswer !== "string") return null;

  const strengths = Array.isArray(value.strengths)
    ? value.strengths.filter((entry): entry is string => typeof entry === "string")
    : [];
  const weaknesses = Array.isArray(value.weaknesses)
    ? value.weaknesses.filter((entry): entry is string => typeof entry === "string")
    : [];

  return {
    dimensions,
    strengths,
    weaknesses,
    improvedAnswer: value.improvedAnswer,
  };
}

export function parseAnswerCoachEvaluation(value: unknown): AnswerCoachEvaluation | null {
  if (!isRecord(value)) return null;
  const id = nonEmptyString(value.id);
  const source =
    typeof value.source === "string" && allowedSources.has(value.source)
      ? (value.source as AnswerCoachSource)
      : null;
  const profileKey = nonEmptyString(value.profileKey);
  const profileVersion =
    typeof value.profileVersion === "number" &&
    Number.isInteger(value.profileVersion) &&
    value.profileVersion >= 0
      ? value.profileVersion
      : null;
  const sourceItemId = nonEmptyString(value.sourceItemId);
  const competencyKey = nonEmptyString(value.competencyKey);
  const competencyDisplayName = nonEmptyString(value.competencyDisplayName);
  const question = nonEmptyString(value.question);
  const targetLevel = nonEmptyString(value.targetLevel);
  const judgedLevel = nonEmptyString(value.judgedLevel);
  const answer = nonEmptyString(value.answer);
  const answerId = nonEmptyString(value.answerId);
  const evaluatedAt = timestampString(value.evaluatedAt);
  const updatedAt = timestampString(value.updatedAt);
  const feedback = parseFeedback(value.feedback);

  if (
    !id ||
    !source ||
    !profileKey ||
    profileVersion === null ||
    !sourceItemId ||
    !competencyKey ||
    !competencyDisplayName ||
    !question ||
    !targetLevel ||
    !judgedLevel ||
    !answer ||
    !answerId ||
    !evaluatedAt ||
    !updatedAt ||
    !feedback
  ) {
    return null;
  }

  return {
    id,
    source,
    profileKey,
    profileVersion,
    sourceItemId,
    competencyKey,
    competencyDisplayName,
    question,
    targetLevel,
    judgedLevel,
    answer,
    answerId,
    evaluatedAt,
    updatedAt,
    feedback,
  };
}

export function normalizeAnswerCoachEvaluations(value: unknown): AnswerCoachEvaluations {
  const evaluations: AnswerCoachEvaluations = {};
  if (!Array.isArray(value)) return evaluations;

  for (const entry of value) {
    const parsed = parseAnswerCoachEvaluation(entry);
    if (!parsed) continue;
    const key = answerCoachEvaluationKey(parsed.source, parsed.profileKey, parsed.sourceItemId);
    if (Object.prototype.hasOwnProperty.call(evaluations, key)) continue;
    evaluations[key] = parsed;
  }

  return evaluations;
}
