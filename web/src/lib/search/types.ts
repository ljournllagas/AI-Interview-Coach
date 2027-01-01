import { isLearningLevel, type LearningLevel } from "@/lib/career-profiles/types";

export type SearchItemType =
  | "prep_question"
  | "drill"
  | "coding_challenge"
  | "competency"
  | "glossary_term"
  | "study_workspace"
  | "study_lesson"
  | "study_resource"
  | "study_learning_record"
  | "study_reference_doc"
  | "interview_report";

export const searchTypeOrder: readonly SearchItemType[] = [
  "prep_question",
  "drill",
  "coding_challenge",
  "competency",
  "glossary_term",
  "study_workspace",
  "study_lesson",
  "study_resource",
  "study_learning_record",
  "study_reference_doc",
  "interview_report",
];

export const searchTypeLabels: Record<SearchItemType, string> = {
  prep_question: "Prep Bank questions",
  drill: "Interview Drills",
  coding_challenge: "Coding Lab challenges",
  competency: "Competencies",
  glossary_term: "Glossary terms",
  study_workspace: "Study workspaces",
  study_lesson: "Study lessons",
  study_resource: "Study resources",
  study_learning_record: "Learning records",
  study_reference_doc: "Reference documents",
  interview_report: "Interview reports",
};

export type SearchFilterType = SearchItemType | "all";
export type SearchLevel = LearningLevel;
export type SearchDifficulty = "easy" | "medium" | "hard";
export type SearchLanguage = "csharp" | "python";

export type SearchItem = {
  id: string;
  type: SearchItemType;
  title: string;
  snippet: string;
  profileKey: string | null;
  profileDisplayName: string | null;
  competencyKey: string | null;
  competencyDisplayName: string | null;
  level: SearchLevel | null;
  difficulty: SearchDifficulty | null;
  language: SearchLanguage | null;
  deepLink: string;
};

export type SearchGroup = {
  type: SearchItemType;
  count: number;
};

export type SearchView = {
  items: SearchItem[];
  totalCount: number;
  limit: number;
  offset: number;
  hasMore: boolean;
  groups: SearchGroup[];
};

export type SearchProfileOption = {
  key: string;
  displayName: string;
};

export type SearchFilters = {
  q: string;
  type: SearchFilterType;
  profile: string;
  level: "all" | SearchLevel;
  limit?: number;
  offset?: number;
};

const itemTypes = new Set<string>(searchTypeOrder);
const difficulties = new Set<string>(["easy", "medium", "hard"]);
const languages = new Set<string>(["csharp", "python"]);

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function nonEmptyString(value: unknown): string | null {
  return typeof value === "string" && value.length > 0 ? value : null;
}

function nonNegativeInteger(value: unknown): number | null {
  return typeof value === "number" && Number.isFinite(value) && Number.isInteger(value) && value >= 0
    ? value
    : null;
}

function positiveInteger(value: unknown): number | null {
  return typeof value === "number" && Number.isFinite(value) && Number.isInteger(value) && value > 0
    ? value
    : null;
}

function normalizeItem(value: unknown): SearchItem | null {
  if (!isRecord(value)) return null;
  const type =
    typeof value.type === "string" && itemTypes.has(value.type)
      ? (value.type as SearchItemType)
      : null;
  const id = nonEmptyString(value.id);
  const title = nonEmptyString(value.title);
  const deepLink = nonEmptyString(value.deepLink);
  if (!type || !id || !title || !deepLink) return null;

  return {
    id,
    type,
    title,
    snippet: typeof value.snippet === "string" ? value.snippet : "",
    profileKey: nonEmptyString(value.profileKey),
    profileDisplayName: nonEmptyString(value.profileDisplayName),
    competencyKey: nonEmptyString(value.competencyKey),
    competencyDisplayName: nonEmptyString(value.competencyDisplayName),
    level: isLearningLevel(value.level) ? value.level : null,
    difficulty:
      typeof value.difficulty === "string" && difficulties.has(value.difficulty)
        ? (value.difficulty as SearchDifficulty)
        : null,
    language:
      typeof value.language === "string" && languages.has(value.language)
        ? (value.language as SearchLanguage)
        : null,
    deepLink,
  };
}

function normalizeGroup(value: unknown): SearchGroup | null {
  if (!isRecord(value)) return null;
  const type =
    typeof value.type === "string" && itemTypes.has(value.type)
      ? (value.type as SearchItemType)
      : null;
  if (!type) return null;

  return { type, count: nonNegativeInteger(value.count) ?? 0 };
}

export function normalizeSearchView(value: unknown): SearchView {
  const record = isRecord(value) ? value : {};
  const items = Array.isArray(record.items)
    ? record.items.map(normalizeItem).filter((item): item is SearchItem => item !== null)
    : [];
  const groups = Array.isArray(record.groups)
    ? record.groups.map(normalizeGroup).filter((group): group is SearchGroup => group !== null)
    : [];

  return {
    items,
    totalCount: nonNegativeInteger(record.totalCount) ?? 0,
    limit: positiveInteger(record.limit) ?? 20,
    offset: nonNegativeInteger(record.offset) ?? 0,
    hasMore: typeof record.hasMore === "boolean" ? record.hasMore : false,
    groups,
  };
}
