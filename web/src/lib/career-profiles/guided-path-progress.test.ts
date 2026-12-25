// @vitest-environment jsdom
import { afterEach, describe, expect, it } from "vitest";

import {
  clearAllGuidedPathChecks,
  guidedPathStorageKey,
  readGuidedPathChecks,
  writeGuidedPathChecks,
} from "./guided-path-progress";

afterEach(() => window.localStorage.clear());

describe("guided path progress", () => {
  it("scopes_the_key_to_account_and_competency_without_the_plain_email", () => {
    const key = guidedPathStorageKey("Ada@Example.com", "ai-engineer", "ai.rag");

    expect(key).toBe(guidedPathStorageKey("ada@example.com", "ai-engineer", "ai.rag"));
    expect(key).not.toBe(guidedPathStorageKey("grace@example.com", "ai-engineer", "ai.rag"));
    expect(key).not.toContain("ada");
    expect(key.endsWith(":ai-engineer:ai.rag")).toBe(true);
  });

  it("reads_back_what_it_wrote_and_ignores_malformed_values", () => {
    const key = guidedPathStorageKey("ada@example.com", "p", "c");
    writeGuidedPathChecks(key, ["learn", "check-terms"]);
    expect(readGuidedPathChecks(key)).toEqual(["learn", "check-terms"]);

    writeGuidedPathChecks(key, []);
    expect(window.localStorage.getItem(key)).toBeNull();

    window.localStorage.setItem(key, "{not json");
    expect(readGuidedPathChecks(key)).toEqual([]);
    window.localStorage.setItem(key, JSON.stringify(["learn", 4, null]));
    expect(readGuidedPathChecks(key)).toEqual(["learn"]);
  });

  it("clear_all_removes_only_checklist_entries", () => {
    writeGuidedPathChecks(guidedPathStorageKey("a@x.com", "p", "c1"), ["learn"]);
    writeGuidedPathChecks(guidedPathStorageKey("b@x.com", "p", "c2"), ["learn"]);
    window.localStorage.setItem("sidebar-collapsed", "true");

    clearAllGuidedPathChecks();

    expect(Object.keys(window.localStorage)).toEqual(["sidebar-collapsed"]);
  });
});
