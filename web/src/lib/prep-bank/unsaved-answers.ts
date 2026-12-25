import { clearDraft, readDraft, writeDraft } from "@/lib/unsaved-drafts";

import { PrepBankDraftMaxLength } from "./types";

function unsavedPrepBankAnswerKey(
  accountKey: string,
  profileKey: string,
  questionId: string,
): string {
  return `prep-bank-unsaved:${accountKey}:${profileKey}:${questionId}`;
}

/**
 * Typed Prep Bank answers that this tab keeps for this account until they are saved to the
 * account, so a reload never loses them. Sign-out and "Discard and leave" drop them with the
 * other drafts. Returns the kept text by question id.
 */
export function readUnsavedPrepBankAnswers(
  accountKey: string | null | undefined,
  profileKey: string,
  questionIds: readonly string[],
): Record<string, string> {
  if (!accountKey) return {};
  const found: Record<string, string> = {};
  for (const questionId of questionIds) {
    const value = readDraft<unknown>(unsavedPrepBankAnswerKey(accountKey, profileKey, questionId));
    if (typeof value === "string" && value.trim().length > 0) {
      found[questionId] = value.slice(0, PrepBankDraftMaxLength);
    }
  }
  return found;
}

export function writeUnsavedPrepBankAnswer(
  accountKey: string | null | undefined,
  profileKey: string,
  questionId: string,
  text: string,
): void {
  if (!accountKey) return;
  writeDraft(unsavedPrepBankAnswerKey(accountKey, profileKey, questionId), text);
}

export function clearUnsavedPrepBankAnswer(
  accountKey: string | null | undefined,
  profileKey: string,
  questionId: string,
): void {
  if (!accountKey) return;
  clearDraft(unsavedPrepBankAnswerKey(accountKey, profileKey, questionId));
}
