import type {
  AnswerLibraryAnswerCoachItem,
  AnswerLibraryCodingAttemptItem,
  AnswerLibraryData,
  AnswerLibraryInterviewAnswerItem,
  AnswerLibraryPracticeDrillItem,
  AnswerLibraryPrepBankItem,
  AnswerLibrarySource,
} from "./types";

export const answerLibraryCompetencyAll = "all";

type AnswerLibraryEntryBase = {
  key: string;
  profileKey: string;
  profileDisplayName: string;
  competencyKey: string | null;
  competencyDisplayName: string | null;
  title: string;
  timestamp: string;
  deepLink: string;
};

export type AnswerLibraryEntry =
  | (AnswerLibraryEntryBase & { source: "prep_bank"; item: AnswerLibraryPrepBankItem })
  | (AnswerLibraryEntryBase & { source: "practice_drill"; item: AnswerLibraryPracticeDrillItem })
  | (AnswerLibraryEntryBase & { source: "interview"; item: AnswerLibraryInterviewAnswerItem })
  | (AnswerLibraryEntryBase & { source: "coding_attempt"; item: AnswerLibraryCodingAttemptItem })
  | (AnswerLibraryEntryBase & { source: "answer_coach"; item: AnswerLibraryAnswerCoachItem });

export type AnswerLibraryCompetencyOption = {
  value: string;
  label: string;
};

export type AnswerLibraryFilters = {
  source?: "all" | AnswerLibrarySource;
  competency?: string;
  query?: string;
  sort?: "recent" | "oldest";
};

function compareText(left: string, right: string): number {
  return left < right ? -1 : left > right ? 1 : 0;
}

function competencyValue(profileKey: string, competencyKey: string): string {
  return `${profileKey}:${competencyKey}`;
}

export function buildAnswerLibraryEntries(data: AnswerLibraryData): AnswerLibraryEntry[] {
  return [
    ...data.prepBank.map<AnswerLibraryEntry>((item) => ({
      source: "prep_bank",
      key: `prep_bank:${item.profileKey}:${item.questionId}`,
      profileKey: item.profileKey,
      profileDisplayName: item.profileDisplayName,
      competencyKey: item.competencyKey,
      competencyDisplayName: item.competencyDisplayName,
      title: item.question,
      timestamp: item.updatedAt,
      deepLink: item.deepLink,
      item,
    })),
    ...data.practiceDrills.map<AnswerLibraryEntry>((item) => ({
      source: "practice_drill",
      key: `practice_drill:${item.drillId}`,
      profileKey: item.profileKey,
      profileDisplayName: item.profileDisplayName,
      competencyKey: item.competencyKey,
      competencyDisplayName: item.competencyDisplayName,
      title: item.question,
      timestamp: item.updatedAt,
      deepLink: item.deepLink,
      item,
    })),
    ...data.interviewAnswers.map<AnswerLibraryEntry>((item) => ({
      source: "interview",
      key: `interview:${item.interviewId}:${item.turnId}`,
      profileKey: item.profileKey,
      profileDisplayName: item.profileDisplayName,
      competencyKey: item.competencyKey,
      competencyDisplayName: item.competencyDisplayName,
      title: item.question,
      timestamp: item.answeredAt,
      deepLink: item.deepLink,
      item,
    })),
    ...data.codingAttempts.map<AnswerLibraryEntry>((item) => ({
      source: "coding_attempt",
      key: `coding_attempt:${item.attemptId}`,
      profileKey: item.profileKey,
      profileDisplayName: item.profileDisplayName,
      competencyKey: null,
      competencyDisplayName: null,
      title: item.challengeTitle,
      timestamp: item.createdAt,
      deepLink: item.deepLink,
      item,
    })),
    ...data.answerCoach.map<AnswerLibraryEntry>((item) => ({
      source: "answer_coach",
      key: `answer_coach:${item.id}`,
      profileKey: item.profileKey,
      profileDisplayName: item.profileDisplayName,
      competencyKey: item.competencyKey,
      competencyDisplayName: item.competencyDisplayName,
      title: item.question,
      timestamp: item.evaluatedAt,
      deepLink: item.deepLink,
      item,
    })),
  ];
}

export function answerLibraryCompetencyOptions(
  entries: readonly AnswerLibraryEntry[],
): AnswerLibraryCompetencyOption[] {
  const options = new Map<string, AnswerLibraryCompetencyOption>();
  for (const entry of entries) {
    if (entry.competencyKey === null || entry.competencyDisplayName === null) continue;
    const value = competencyValue(entry.profileKey, entry.competencyKey);
    if (options.has(value)) continue;
    options.set(value, {
      value,
      label: `${entry.competencyDisplayName} - ${entry.profileDisplayName}`,
    });
  }
  return [...options.values()].sort(
    (left, right) => compareText(left.label, right.label) || compareText(left.value, right.value),
  );
}

function queryFields(entry: AnswerLibraryEntry): Array<string | null> {
  const common: Array<string | null> = [
    entry.title,
    entry.profileDisplayName,
    entry.competencyDisplayName,
  ];
  switch (entry.source) {
    case "prep_bank":
      return [...common, entry.item.answerDraft];
    case "practice_drill":
      return [...common, entry.item.answer, entry.item.originalAnswer, entry.item.improvedAnswer];
    case "interview":
      return [...common, entry.item.answer];
    case "coding_attempt":
      return common;
    case "answer_coach":
      return [...common, entry.item.answer, entry.item.improvedAnswer];
  }
}

function parseTimestamp(timestamp: string): number {
  const parsed = Date.parse(timestamp);
  return Number.isFinite(parsed) ? parsed : 0;
}

export function filterAnswerLibraryEntries(
  entries: readonly AnswerLibraryEntry[],
  filters: AnswerLibraryFilters = {},
): AnswerLibraryEntry[] {
  const source = filters.source ?? "all";
  const competency = filters.competency ?? answerLibraryCompetencyAll;
  const query = (filters.query ?? "").trim().toLowerCase();
  const sort = filters.sort ?? "recent";

  const filtered = entries.filter((entry) => {
    if (source !== "all" && entry.source !== source) return false;
    if (competency !== answerLibraryCompetencyAll) {
      if (entry.competencyKey === null) return false;
      if (competencyValue(entry.profileKey, entry.competencyKey) !== competency) return false;
    }
    if (query) {
      const matches = queryFields(entry).some(
        (value) => value !== null && value.toLowerCase().includes(query),
      );
      if (!matches) return false;
    }
    return true;
  });

  return filtered.slice().sort((left, right) => {
    const leftTime = parseTimestamp(left.timestamp);
    const rightTime = parseTimestamp(right.timestamp);
    const timeDifference = sort === "oldest" ? leftTime - rightTime : rightTime - leftTime;
    if (timeDifference !== 0) return timeDifference;
    return compareText(left.key, right.key);
  });
}
