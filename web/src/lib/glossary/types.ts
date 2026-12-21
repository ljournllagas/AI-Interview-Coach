export type GlossaryLevel = "junior" | "mid" | "senior";

export type GlossaryRelatedCompetency = {
  profileKey: string;
  profileDisplayName: string;
  competencyKey: string;
  competencyDisplayName: string;
  deepLink: string;
};

export type GlossaryRelatedQuestion = {
  id: string;
  question: string;
  level: GlossaryLevel;
  profileKey: string;
  profileDisplayName: string;
  competencyKey: string;
  competencyDisplayName: string;
  deepLink: string;
};

export type GlossaryEntryView = {
  id: string;
  term: string;
  aliases: string[];
  definition: string;
  example: string | null;
  relatedTermIds: string[];
  relatedCompetencies: GlossaryRelatedCompetency[];
  relatedQuestions: GlossaryRelatedQuestion[];
};

const slugPattern = /^[a-z0-9]+(?:-[a-z0-9]+)*$/;
const levels = new Set<string>(["junior", "mid", "senior"]);

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function nonEmptyString(value: unknown): string | null {
  return typeof value === "string" && value.trim().length > 0 ? value : null;
}

function stringArray(value: unknown): string[] {
  if (!Array.isArray(value)) return [];
  return value
    .map((item) => nonEmptyString(item))
    .filter((item): item is string => item !== null);
}

function normalizeCompetency(value: unknown): GlossaryRelatedCompetency | null {
  if (!isRecord(value)) return null;
  const profileKey = nonEmptyString(value.profileKey);
  const profileDisplayName = nonEmptyString(value.profileDisplayName);
  const competencyKey = nonEmptyString(value.competencyKey);
  const competencyDisplayName = nonEmptyString(value.competencyDisplayName);
  const deepLink = nonEmptyString(value.deepLink);
  if (!profileKey || !profileDisplayName || !competencyKey || !competencyDisplayName || !deepLink) {
    return null;
  }
  return { profileKey, profileDisplayName, competencyKey, competencyDisplayName, deepLink };
}

function normalizeQuestion(value: unknown): GlossaryRelatedQuestion | null {
  if (!isRecord(value)) return null;
  const id = nonEmptyString(value.id);
  const question = nonEmptyString(value.question);
  const level = typeof value.level === "string" && levels.has(value.level) ? value.level : null;
  const profileKey = nonEmptyString(value.profileKey);
  const profileDisplayName = nonEmptyString(value.profileDisplayName);
  const competencyKey = nonEmptyString(value.competencyKey);
  const competencyDisplayName = nonEmptyString(value.competencyDisplayName);
  const deepLink = nonEmptyString(value.deepLink);
  if (
    !id ||
    !question ||
    !level ||
    !profileKey ||
    !profileDisplayName ||
    !competencyKey ||
    !competencyDisplayName ||
    !deepLink
  ) {
    return null;
  }
  return {
    id,
    question,
    level: level as GlossaryLevel,
    profileKey,
    profileDisplayName,
    competencyKey,
    competencyDisplayName,
    deepLink,
  };
}

function normalizeEntry(value: unknown): GlossaryEntryView | null {
  if (!isRecord(value)) return null;
  const id = nonEmptyString(value.id);
  const term = nonEmptyString(value.term);
  const definition = nonEmptyString(value.definition);
  if (!id || !slugPattern.test(id) || !term || !definition) return null;

  const example = nonEmptyString(value.example);
  const relatedCompetencies = Array.isArray(value.relatedCompetencies)
    ? value.relatedCompetencies
        .map(normalizeCompetency)
        .filter((item): item is GlossaryRelatedCompetency => item !== null)
    : [];
  const relatedQuestions = Array.isArray(value.relatedQuestions)
    ? value.relatedQuestions
        .map(normalizeQuestion)
        .filter((item): item is GlossaryRelatedQuestion => item !== null)
    : [];

  return {
    id,
    term,
    aliases: stringArray(value.aliases),
    definition,
    example: example ?? null,
    relatedTermIds: stringArray(value.relatedTermIds),
    relatedCompetencies,
    relatedQuestions,
  };
}

/** Defensively normalizes any unknown payload into glossary entries. Never throws. */
export function normalizeGlossaryEntries(value: unknown): GlossaryEntryView[] {
  if (!Array.isArray(value)) return [];
  const seen = new Set<string>();
  const result: GlossaryEntryView[] = [];
  for (const item of value) {
    let entry: GlossaryEntryView | null;
    try {
      entry = normalizeEntry(item);
    } catch {
      entry = null;
    }
    if (!entry || seen.has(entry.id)) continue;
    seen.add(entry.id);
    result.push(entry);
  }
  return result;
}
