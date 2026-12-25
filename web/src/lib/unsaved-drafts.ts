/**
 * Draft storage for guarded forms. Browser history navigation cannot be intercepted
 * reliably, so a form that is left with unsaved edits keeps them here and restores
 * them when the reader comes back. The draft lives as long as the tab.
 */
const prefix = "unsaved-draft:";

function storage(): Storage | null {
  try {
    return typeof window === "undefined" ? null : window.sessionStorage;
  } catch {
    return null;
  }
}

export function readDraft<T>(key: string): T | null {
  const value = storage()?.getItem(prefix + key);
  if (!value) return null;

  try {
    return JSON.parse(value) as T;
  } catch {
    return null;
  }
}

export function writeDraft(key: string, value: unknown): void {
  try {
    storage()?.setItem(prefix + key, JSON.stringify(value));
  } catch {
    // A full or blocked store only costs the draft, never the form.
  }
}

export function clearDraft(key: string): void {
  storage()?.removeItem(prefix + key);
}

/** Drops every draft; the reader confirmed discarding the edits. */
export function discardDrafts(): void {
  const store = storage();
  if (!store) return;

  const keys: string[] = [];
  for (let index = 0; index < store.length; index++) {
    const key = store.key(index);
    if (key?.startsWith(prefix)) keys.push(key);
  }

  for (const key of keys) store.removeItem(key);
}

/**
 * True when typed answer text would be lost on a reload: it is not empty and differs from what
 * the account already holds (`baseline`). Clearing a box is never counted as unsaved work.
 */
export function isUnsavedAnswerText(text: string, baseline: string): boolean {
  const trimmed = text.trim();
  return trimmed.length > 0 && trimmed !== baseline.trim();
}
