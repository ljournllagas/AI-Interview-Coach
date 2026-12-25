import { apiFetch } from "@/lib/api/client";
import { clearDraft, readDraft, writeDraft } from "@/lib/unsaved-drafts";

import { interviewDrills } from "./interview-drills";

/** Interview Drill answer drafts follow the same limit as Prep Bank drafts. */
export const DrillDraftMaxLength = 2000;

/** Saved answer drafts by Career Profile key, then drill id. */
export type DrillDrafts = Record<string, Record<string, string>>;

type RawDraftRow = {
  profileKey?: unknown;
  drillId?: unknown;
  answerDraft?: unknown;
};

const draftsPath = "/api/v1/interview-drill-progress";

/**
 * A short, stable, non-reversible key for the signed-in account, so tab-scoped choices
 * never leak between accounts and the storage key does not hold the email address.
 */
export function accountStorageKey(
  email: string | null | undefined,
): string | null {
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

/** Loads the current user's saved drill drafts defensively; malformed rows are skipped. */
export async function loadDrillDrafts(): Promise<DrillDrafts> {
  const response = await apiFetch<unknown>(`${draftsPath}/drafts`);
  if (!Array.isArray(response)) return {};

  const drafts: DrillDrafts = {};
  for (const value of response) {
    if (!value || typeof value !== "object" || Array.isArray(value)) continue;
    const row = value as RawDraftRow;
    if (
      typeof row.profileKey !== "string" ||
      typeof row.drillId !== "string" ||
      typeof row.answerDraft !== "string" ||
      row.answerDraft.length === 0
    ) {
      continue;
    }
    (drafts[row.profileKey] ??= {})[row.drillId] = row.answerDraft;
  }
  return drafts;
}

/** Saves the draft to the account; an empty draft clears it. Returns the saved text, or null. */
export async function saveDrillDraft(
  profileKey: string,
  drillId: string,
  answerDraft: string,
): Promise<string | null> {
  const response = await apiFetch<RawDraftRow>(
    `${draftsPath}/${encodeURIComponent(profileKey)}/${encodeURIComponent(drillId)}/draft`,
    {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ answerDraft }),
    },
  );
  const saved = response?.answerDraft;
  if (saved === null || saved === undefined) return null;
  if (typeof saved !== "string")
    throw new Error("Invalid drill draft response.");
  return saved.length > 0 ? saved : null;
}

function legacyDraftKey(
  accountKey: string,
  profileKey: string,
  drillId: string,
): string {
  return `drill-answer:${accountKey}:${profileKey}:${drillId}`;
}

export type LegacyDrillDraft = {
  profileKey: string;
  drillId: string;
  text: string;
};

/**
 * Drafts that earlier versions kept in this tab's session storage, for this account only.
 * They move to the account once, then {@link clearLegacyDrillDraft} removes them.
 */
export function readLegacyDrillDrafts(
  accountKey: string | null | undefined,
): LegacyDrillDraft[] {
  if (!accountKey) return [];
  const found: LegacyDrillDraft[] = [];
  for (const [profileKey, drills] of Object.entries(interviewDrills)) {
    for (const drill of drills) {
      const value = readDraft<unknown>(
        legacyDraftKey(accountKey, profileKey, drill.id),
      );
      if (typeof value === "string" && value.trim().length > 0) {
        found.push({ profileKey, drillId: drill.id, text: value });
      }
    }
  }
  return found;
}

export function clearLegacyDrillDraft(
  accountKey: string | null | undefined,
  profileKey: string,
  drillId: string,
): void {
  if (!accountKey) return;
  clearDraft(legacyDraftKey(accountKey, profileKey, drillId));
}

/** Text typed in a drill's answer box that is not saved to the account yet. */
export type UnsavedDrillAnswer = {
  profileKey: string;
  drillId: string;
  text: string;
};

function unsavedDrillAnswerKey(accountKey: string, profileKey: string, drillId: string): string {
  return `drill-unsaved:${accountKey}:${profileKey}:${drillId}`;
}

/**
 * Typed answers that this tab keeps for this account until they are saved to the account, so a
 * reload never loses them. Sign-out and "Discard and leave" drop them with the other drafts.
 */
export function readUnsavedDrillAnswers(
  accountKey: string | null | undefined,
): UnsavedDrillAnswer[] {
  if (!accountKey) return [];
  const found: UnsavedDrillAnswer[] = [];
  for (const [profileKey, drills] of Object.entries(interviewDrills)) {
    for (const drill of drills) {
      const value = readDraft<unknown>(unsavedDrillAnswerKey(accountKey, profileKey, drill.id));
      if (typeof value === "string" && value.trim().length > 0) {
        found.push({ profileKey, drillId: drill.id, text: value.slice(0, DrillDraftMaxLength) });
      }
    }
  }
  return found;
}

export function writeUnsavedDrillAnswer(
  accountKey: string | null | undefined,
  profileKey: string,
  drillId: string,
  text: string,
): void {
  if (!accountKey) return;
  writeDraft(unsavedDrillAnswerKey(accountKey, profileKey, drillId), text);
}

export function clearUnsavedDrillAnswer(
  accountKey: string | null | undefined,
  profileKey: string,
  drillId: string,
): void {
  if (!accountKey) return;
  clearDraft(unsavedDrillAnswerKey(accountKey, profileKey, drillId));
}
