import { describe, expect, it } from "vitest";

import { codingFailureGuidance, codingStatusSummary } from "./status";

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

describe("codingFailureGuidance", () => {
  it.each([
    ["failed", "Compare your output with the examples and check edge cases, then run the tests again."],
    ["compile_error", "Fix the compile or syntax error, then run the tests again."],
    ["runtime_error", "Check the inputs that raise errors and compare with the examples, then run the tests again."],
    ["timeout", "Check for loops that may not end, then run the tests again."],
    ["passed", null],
    ["unexpected", null],
  ])("maps %s to its guidance", (status, expected) => {
    expect(codingFailureGuidance(status)).toBe(expected);
  });
});
