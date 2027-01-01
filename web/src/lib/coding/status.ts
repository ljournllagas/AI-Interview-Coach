/** `examplesPass`: the public examples ran after the failure and all of them pass. */
export function codingFailureGuidance(status: string, examplesPass = false): string | null {
  switch (status) {
    case "failed":
      if (examplesPass)
        return "All the examples pass, so the problem is in a case they do not show. Read the failed test names, then check the rules and edge cases again.";
      return "Compare your output with the examples and check edge cases, then run the tests again.";
    case "compile_error":
      return "Fix the compile or syntax error, then run the tests again.";
    case "runtime_error":
      return "Check the inputs that raise errors and compare with the examples, then run the tests again.";
    case "timeout":
      return "Check for loops that may not end, then run the tests again.";
    default:
      return null;
  }
}

export function codingDebugChecklist(status: string, examplesPass = false): string[] {
  switch (status) {
    case "compile_error":
      return [
        "Read the first compiler error and fix that line first.",
        "Check brackets, semicolons and indentation near the error.",
        "Check that the entry point name and signature match the starter code.",
      ];
    case "runtime_error":
      return [
        "Check empty inputs, single-item inputs and null values.",
        "Check index bounds in loops and slices.",
        "Run the visible examples in your head and find where the code stops.",
      ];
    case "timeout":
      return [
        "Check that every loop and recursion reaches its stop condition.",
        "Look for nested loops over the same input and a faster approach.",
        "Count how many times the code visits each input item.",
      ];
    case "failed":
      return [
        ...(examplesPass ? [] : ["Compare your output with each visible example."]),
        "Test edge cases: empty input, one item, duplicates and the largest values.",
        "Check the return type and output format.",
      ];
    default:
      return [];
  }
}

export function codingStatusSummary(status: string, passed: number, total: number): string {
  switch (status) {
    case "passed":
      return "All tests passed.";
    case "failed":
      return `${passed} of ${total} tests passed.`;
    case "compile_error":
      return "Compilation failed.";
    case "runtime_error":
      return "Runtime error.";
    case "timeout":
      return "Timed out.";
    default:
      return "Tests finished.";
  }
}
