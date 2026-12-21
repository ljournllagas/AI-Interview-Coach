export function codingFailureGuidance(status: string): string | null {
  switch (status) {
    case "failed":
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
