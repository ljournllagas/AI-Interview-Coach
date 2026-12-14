import { useEffect } from "react";

const dirtySources = new Set<symbol>();
const listeners = new Set<() => void>();
let confirmationOpen = false;

function changed() {
  for (const listener of listeners) listener();
}

/** True while a guarded form on the page holds edits that are not saved. */
export function hasUnsavedChanges() {
  return dirtySources.size > 0;
}

/** True while the leave-without-saving confirmation is on screen. */
export function isConfirmationOpen() {
  return confirmationOpen;
}

/** Marks the confirmation as open so an open drawer can park itself behind it. */
export function setConfirmationOpen(open: boolean) {
  if (confirmationOpen === open) return;

  confirmationOpen = open;
  changed();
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
