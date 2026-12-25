import type { LearningLevel } from "@/lib/career-profiles/types";

const architectWords = /\b(architect|staff|principal)\b/;
const seniorWords = /\b(senior|sr)\b/;
const midWords = /\b(mid|midlevel|intermediate)\b/;
const juniorWords = /\b(junior|jr|graduate|grad|intern|internship|entry[\s-]level|trainee|apprentice)\b/;

/**
 * A default target level read from the learner's role, such as "Junior developer" -> junior.
 * It is only a starting suggestion: it never replaces a level the learner saved, and they can
 * change it. Returns null when the role names no level.
 */
export function inferTargetLevel(role: string | null | undefined): LearningLevel | null {
  if (typeof role !== "string") return null;
  const value = role.toLowerCase();
  if (architectWords.test(value)) return "architect";
  if (seniorWords.test(value)) return "senior";
  if (midWords.test(value)) return "mid";
  if (juniorWords.test(value)) return "junior";
  return null;
}
