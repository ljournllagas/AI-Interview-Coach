import { describe, expect, it } from "vitest";

import { codingStatusSummary } from "./status";

describe("codingStatusSummary", () => {
  it.each([
    ["passed", 4, 4, "All tests passed."],
    ["failed", 2, 4, "2 of 4 tests passed."],
    ["compile_error", 0, 4, "Compilation failed."],
    ["runtime_error", 0, 4, "Runtime error."],
    ["timeout", 0, 4, "Timed out."],
    ["unexpected", 1, 4, "Tests finished."],
  ])("maps %s to its user-facing summary", (status, passed, total, expected) => {
    expect(codingStatusSummary(status, passed, total)).toBe(expected);
  });
});
