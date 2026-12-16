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
