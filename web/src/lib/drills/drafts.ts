import { clearDraft, readDraft, writeDraft } from "@/lib/unsaved-drafts";

/**
 * A short, stable, non-reversible key for the signed-in account, so tab-scoped drafts
 * never leak between accounts and the storage key does not hold the email address.
 */
export function accountStorageKey(email: string | null | undefined): string | null {
  const normalized = email?.trim().toLowerCase();
  if (!normalized) return null;
  // FNV-1a, 32-bit: enough to separate accounts in one browser tab.
  let hash = 0x811c9dc5;
  for (let index = 0; index < normalized.length; index += 1) {
    hash ^= normalized.charCodeAt(index);
    hash = Math.imul(hash, 0x01000193) >>> 0;
  }
  return hash.toString(16).padStart(8, "0");
}

function drillDraftKey(accountKey: string, profileKey: string, drillId: string): string {
  return `drill-answer:${accountKey}:${profileKey}:${drillId}`;
}

/** Interview Drill answer drafts live in this tab's session storage until sent or sign-out. */
export function readDrillDraft(
  accountKey: string | null | undefined,
  profileKey: string,
  drillId: string,
): string | null {
  if (!accountKey) return null;
  const value = readDraft<unknown>(drillDraftKey(accountKey, profileKey, drillId));
  return typeof value === "string" && value.length > 0 ? value : null;
}

export function writeDrillDraft(
  accountKey: string | null | undefined,
  profileKey: string,
  drillId: string,
  text: string,
): void {
  if (!accountKey) return;
  const key = drillDraftKey(accountKey, profileKey, drillId);
  if (text.length === 0) {
    clearDraft(key);
    return;
  }
  writeDraft(key, text);
}

export function clearDrillDraft(
  accountKey: string | null | undefined,
  profileKey: string,
  drillId: string,
): void {
  if (!accountKey) return;
  clearDraft(drillDraftKey(accountKey, profileKey, drillId));
}
