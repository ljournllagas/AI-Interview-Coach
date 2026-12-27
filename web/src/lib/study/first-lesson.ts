/**
 * Hands "write the first lesson" from the topic button on Study to the workspace it creates. It is
 * kept in the tab and not in the address, so a link or a reload never starts a Gemini call.
 */
const storageKey = "study-first-lesson";

export function requestFirstLesson(workspaceId: string): void {
  try {
    window.sessionStorage.setItem(storageKey, workspaceId);
  } catch {
    // Without storage the workspace still opens, and its Generate lesson button does the rest.
  }
}

/** True once for the workspace that was asked for; any read clears the request. */
export function takeFirstLessonRequest(workspaceId: string): boolean {
  try {
    const requested = window.sessionStorage.getItem(storageKey);
    if (requested !== null) window.sessionStorage.removeItem(storageKey);
    return requested === workspaceId;
  } catch {
    return false;
  }
}
