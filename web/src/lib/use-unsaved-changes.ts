import { useEffect } from "react";

const dirtySources = new Set<symbol>();
const listeners = new Set<() => void>();
let confirmationOpen = false;
type LeaveRequest = { leave: () => void; keepDrafts: boolean };

let leaveRequest: LeaveRequest | null = null;

function changed() {
  for (const listener of listeners) listener();
}

/** True while a guarded form on the page holds edits that are not saved. */
export function hasUnsavedChanges() {
  return dirtySources.size > 0;
}

/** True while the confirmation is on screen, so an open drawer can park itself behind it. */
export function isConfirmationOpen() {
  return confirmationOpen;
}

/**
 * Asks the guard to confirm before running an action that leaves the page. An action that can
 * fail passes `keepDrafts` and clears the drafts itself when it succeeds.
 */
export function requestLeave(leave: () => void, { keepDrafts = false }: { keepDrafts?: boolean } = {}) {
  if (confirmationOpen) return;

  leaveRequest = { leave, keepDrafts };
  confirmationOpen = true;
  changed();
}

/** Dismisses the confirmation without running anything. */
export function cancelLeave() {
  if (!confirmationOpen) return;

  leaveRequest = null;
  confirmationOpen = false;
  changed();
}

/** Closes the confirmation and returns the action it was holding, or null. */
export function takeLeaveRequest(): LeaveRequest | null {
  const request = leaveRequest;
  cancelLeave();

  return request;
}

export function subscribeToUnsavedChanges(listener: () => void) {
  listeners.add(listener);

  return () => {
    listeners.delete(listener);
  };
}

/** Warns before a dirty form is lost to a tab close, a reload or an in-app link. */
export function useUnsavedChanges(dirty: boolean) {
  useEffect(() => {
    if (!dirty) return;

    const source = Symbol("unsaved-changes");
    dirtySources.add(source);
    changed();

    const warn = (event: BeforeUnloadEvent) => {
      event.preventDefault();
    };

    window.addEventListener("beforeunload", warn);

    return () => {
      window.removeEventListener("beforeunload", warn);
      dirtySources.delete(source);
      changed();
    };
  }, [dirty]);
}
