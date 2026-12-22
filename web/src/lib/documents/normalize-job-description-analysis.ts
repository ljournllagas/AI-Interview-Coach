import type { JobDescriptionAnalysis, Skill } from "@/lib/documents/types";

const seniorities = new Set(["junior", "mid", "senior", "architect", "unknown"]);

export type JobDescriptionAnalysisFallbacks = {
  title?: string | null;
  company?: string | null;
};

function record(value: unknown): Record<string, unknown> | null {
  return value !== null && typeof value === "object" && !Array.isArray(value)
    ? (value as Record<string, unknown>)
    : null;
}

function normalizeSkills(value: unknown, legacy: unknown): Skill[] {
  const source = Array.isArray(value) ? value : Array.isArray(legacy) ? legacy : [];
  const skills: Skill[] = [];
  for (const item of source) {
    if (typeof item === "string") {
      const name = item.trim();
      if (name) skills.push({ name, skillKey: null });
      continue;
    }
    const entry = record(item);
    if (!entry || typeof entry.name !== "string" || entry.name.trim() === "") continue;
    skills.push({
      name: entry.name,
      skillKey:
        typeof entry.skillKey === "string" && entry.skillKey.length > 0 ? entry.skillKey : null,
    });
  }
  return skills;
}

function normalizeStrings(value: unknown): string[] {
  if (!Array.isArray(value)) return [];
  return value.filter((item): item is string => typeof item === "string");
}

/**
 * Coerces a stored job-description analysis into the current shape.
 * Legacy payloads stored skills as plain strings and omitted title, company and nice-to-have skills.
 */
export function normalizeJobDescriptionAnalysis(
  value: unknown,
  fallbacks: JobDescriptionAnalysisFallbacks = {},
): JobDescriptionAnalysis {
  const source = record(value) ?? {};
  const title =
    typeof source.title === "string" && source.title.trim().length > 0
      ? source.title
      : (fallbacks.title ?? "");
  const company = typeof source.company === "string" ? source.company : (fallbacks.company ?? null);
  const summary = typeof source.summary === "string" ? source.summary : "";
  const seniority =
    typeof source.seniority === "string" && seniorities.has(source.seniority)
      ? source.seniority
      : "unknown";

  return {
    title,
    company,
    summary,
    seniority,
    requiredSkills: normalizeSkills(source.requiredSkills, source.skills),
    niceToHaveSkills: normalizeSkills(source.niceToHaveSkills, undefined),
    responsibilities: normalizeStrings(source.responsibilities),
  };
}
