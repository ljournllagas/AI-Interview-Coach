// Mirrors BehavioralThemes.DisplayName on the server: these keys are not profile competencies.
export const introductionKey = "behavioral.introduction";
export const closingKey = "behavioral.your-questions";

export const themeKeys = [
  "conflict",
  "failure",
  "ownership",
  "influence",
  "pressure",
  "ambiguity",
  "feedback",
  "achievement",
].map((theme) => `behavioral.${theme}`);

const names: Record<string, string> = {
  [introductionKey]: "Introduction",
  [closingKey]: "Your questions",
  ...Object.fromEntries(
    themeKeys.map((key) => [key, `Behavioral: ${key.slice("behavioral.".length)}`]),
  ),
};

export function behavioralName(key: string): string | null {
  return Object.hasOwn(names, key) ? names[key] : null;
}
