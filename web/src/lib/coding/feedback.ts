import type { CodingAttemptView, CodingFeedbackView } from "./types";

export function applyFeedback(
  results: Record<string, CodingAttemptView>,
  challengeKey: string,
  attemptId: string,
  feedback: CodingFeedbackView,
): Record<string, CodingAttemptView> {
  const current = results[challengeKey];
  if (!current || current.id !== attemptId) {
    return results;
  }

  return {
    ...results,
    [challengeKey]: { ...current, feedback },
  };
}
