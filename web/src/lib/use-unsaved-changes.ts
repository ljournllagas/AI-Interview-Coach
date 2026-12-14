import { useEffect } from "react";

const dirtySources = new Set<symbol>();
const listeners = new Set<() => void>();

function changed() {
  for (const listener of listeners) listener();
}

/** True while a guarded form on the page holds edits that are not saved. */
export function hasUnsavedChanges() {
  return dirtySources.size > 0;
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
