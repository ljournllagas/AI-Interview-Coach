import { isLearningLevel, type LearningLevel } from "./types";

/** Requested profile, then the saved default, then the first published profile. */
export function resolveCareerProfile<T extends { key: string }>(
  profiles: readonly T[],
  requestedKey: string | null | undefined,
  defaultKey: string | null | undefined,
): T | undefined {
  return (
    profiles.find((profile) => profile.key === requestedKey) ??
    profiles.find((profile) => profile.key === defaultKey) ??
    profiles[0]
  );
}

/** Requested level, then the saved default, then Mid-level. */
export function resolveLearningLevel(
  requested: string | null | undefined,
  defaultLevel: string | null | undefined,
): LearningLevel {
  if (isLearningLevel(requested)) return requested;
  if (isLearningLevel(defaultLevel)) return defaultLevel;
  return "mid";
}
