import { describe, expect, it } from "vitest";

import { codingDebugChecklist, codingFailureGuidance, codingStatusSummary } from "./status";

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

describe("codingDebugChecklist", () => {
  it.each([
    ["compile_error", ["Read the first compiler error and fix that line first.", "Check brackets, semicolons and indentation near the error.", "Check that the entry point name and signature match the starter code."]],
    ["runtime_error", ["Check empty inputs, single-item inputs and null values.", "Check index bounds in loops and slices.", "Run the visible examples in your head and find where the code stops."]],
    ["timeout", ["Check that every loop and recursion reaches its stop condition.", "Look for nested loops over the same input and a faster approach.", "Count how many times the code visits each input item."]],
    ["failed", ["Compare your output with each visible example.", "Test edge cases: empty input, one item, duplicates and the largest values.", "Check the return type and output format."]],
    ["passed", []],
    ["unexpected", []],
  ])("maps %s to its checklist", (status, expected) => {
    expect(codingDebugChecklist(status)).toEqual(expected);
  });

  it("returns a fresh checklist array for each call", () => {
    expect(codingDebugChecklist("failed")).not.toBe(codingDebugChecklist("failed"));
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
