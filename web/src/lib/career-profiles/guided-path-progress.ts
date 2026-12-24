/**
 * The competency hub "Start here" checklist keeps the steps a learner checks by hand in this
 * browser, one entry per account and competency. Steps with practice evidence check themselves
 * from the hub data, so only the reading steps live here. No schema holds this state.
 */
const prefix = "guided-path-v1";

/** A short non-reversible tag, so the account email is not stored in plain text. */
function accountTag(account: string): string {
  let hash = 0x811c9dc5;
  for (const char of account.trim().toLowerCase()) {
    hash ^= char.codePointAt(0) ?? 0;
    hash = Math.imul(hash, 0x01000193);
  }

  return (hash >>> 0).toString(36);
}

export function guidedPathStorageKey(
  account: string,
  profileKey: string,
  competencyKey: string,
): string {
  return `${prefix}:${accountTag(account)}:${profileKey}:${competencyKey}`;
}

function store(): Storage | null {
  try {
    return typeof window === "undefined" ? null : window.localStorage;
  } catch {
    return null;
  }
}

/** The checked step ids; a missing, blocked or malformed entry reads as none. */
export function readGuidedPathChecks(key: string): string[] {
  try {
    const value = store()?.getItem(key);
    if (!value) return [];
    const parsed: unknown = JSON.parse(value);
    return Array.isArray(parsed) ? parsed.filter((item): item is string => typeof item === "string") : [];
  } catch {
    return [];
  }
}

export function writeGuidedPathChecks(key: string, stepIds: readonly string[]): void {
  try {
    if (stepIds.length === 0) store()?.removeItem(key);
    else store()?.setItem(key, JSON.stringify(stepIds));
  } catch {
    // A full or blocked store only costs the checklist, never the page.
  }
}

/** Removes every saved checklist on this device, for data and account deletion. */
export function clearAllGuidedPathChecks(): void {
  const storage = store();
  if (!storage) return;

  try {
    const keys: string[] = [];
    for (let index = 0; index < storage.length; index += 1) {
      const key = storage.key(index);
      if (key?.startsWith(prefix)) keys.push(key);
    }
    for (const key of keys) storage.removeItem(key);
  } catch {
    // Storage unavailable: nothing can be cleared.
  }
}
