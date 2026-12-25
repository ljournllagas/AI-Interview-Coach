import { learningLevels, type LearningLevel } from "@/lib/career-profiles/types";
import { levelsForDrill } from "@/lib/drills/drill-levels";

export const levelName = (level: LearningLevel) =>
  learningLevels.find((entry) => entry.value === level)?.label ?? level;

/**
 * The levels a drill is written for, as "Mid-level and Senior", when the learner's level is not one
 * of them; null when it is, or the drill is unknown. Keep the drill catalogue out of this file: the
 * level practice list ships it to the browser.
 */
export function otherLevelsText(drillId: string, level: LearningLevel): string | null {
  const levels = levelsForDrill(drillId);
  if (levels.length === 0 || levels.includes(level)) return null;
  return new Intl.ListFormat("en-GB").format(levels.map(levelName));
}
