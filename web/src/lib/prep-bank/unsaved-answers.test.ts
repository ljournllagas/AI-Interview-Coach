// @vitest-environment jsdom
import { afterEach, describe, expect, it } from "vitest";

import { discardDrafts, isUnsavedAnswerText } from "@/lib/unsaved-drafts";

import {
  clearUnsavedPrepBankAnswer,
  readUnsavedPrepBankAnswers,
  writeUnsavedPrepBankAnswer,
} from "./unsaved-answers";

afterEach(() => {
  window.sessionStorage.clear();
});

describe("unsaved Prep Bank answers", () => {
  it("keeps text per account, profile and question until cleared or discarded", () => {
    writeUnsavedPrepBankAnswer("acct1", "ai-engineer", "q1", "Typed text");
    writeUnsavedPrepBankAnswer("acct1", "ai-engineer", "q2", "  ");
    writeUnsavedPrepBankAnswer("acct1", "dotnet-backend-engineer", "q1", "Other profile");
    writeUnsavedPrepBankAnswer("acct2", "ai-engineer", "q1", "Other account");
    writeUnsavedPrepBankAnswer(undefined, "ai-engineer", "q1", "No account");

    expect(readUnsavedPrepBankAnswers("acct1", "ai-engineer", ["q1", "q2", "q3"])).toEqual({
      q1: "Typed text",
    });
    expect(readUnsavedPrepBankAnswers(null, "ai-engineer", ["q1"])).toEqual({});

    clearUnsavedPrepBankAnswer("acct1", "ai-engineer", "q1");
    expect(readUnsavedPrepBankAnswers("acct1", "ai-engineer", ["q1"])).toEqual({});
    expect(readUnsavedPrepBankAnswers("acct2", "ai-engineer", ["q1"])).toEqual({
      q1: "Other account",
    });

    discardDrafts();
    expect(readUnsavedPrepBankAnswers("acct2", "ai-engineer", ["q1"])).toEqual({});
  });
});

describe("isUnsavedAnswerText", () => {
  it("counts typed text that differs from the account copy, never an emptied box", () => {
    expect(isUnsavedAnswerText("New", "")).toBe(true);
    expect(isUnsavedAnswerText("  Saved  ", "Saved")).toBe(false);
    expect(isUnsavedAnswerText("Changed", "Saved")).toBe(true);
    expect(isUnsavedAnswerText("   ", "Saved")).toBe(false);
  });
});
