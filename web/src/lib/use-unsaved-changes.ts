import { useEffect } from "react";

const dirtySources = new Set<symbol>();
const listeners = new Set<() => void>();
let confirmationOpen = false;
let leaveRequest: (() => void) | null = null;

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

/** Asks the guard to confirm before running an action that leaves the page. */
export function requestLeave(leave: () => void) {
  if (confirmationOpen) return;

  leaveRequest = leave;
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
export function takeLeaveRequest(): (() => void) | null {
  const leave = leaveRequest;
  cancelLeave();

  return leave;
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
