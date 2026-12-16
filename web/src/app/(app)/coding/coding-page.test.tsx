// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import type { CodingAttemptHistoryView, CodingChallenge } from "@/lib/coding/types";
import { serverApiJson } from "@/lib/api/server-fetch";

import CodingPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/coding" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  useRouter: () => ({ push: vi.fn(), replace: vi.fn(), refresh: vi.fn() }),
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));
vi.mock("@monaco-editor/react", () => ({
  default: ({ path, value }: { path?: string; value?: string }) => (
    <div data-testid={`monaco-${path}`} data-value={value} />
  ),
}));

const serverApiJsonMock = vi.mocked(serverApiJson);

function mockServer(handler: (url: string) => unknown) {
  serverApiJsonMock.mockImplementation((async (url: string) => handler(url)) as typeof serverApiJson);
}

const csharpChallenge: CodingChallenge = {
  key: "distinct-in-order",
  title: "Distinct values in order",
  language: "csharp",
  careerProfileKey: "dotnet-backend-engineer",
  careerProfileDisplayName: ".NET Backend Engineer",
  description: "Implement it.",
  starterCode: "public static class Solution { }",
  difficulty: "easy",
};

const pythonChallenge: CodingChallenge = {
  key: "top-k-tokens",
  title: "Top K tokens",
  language: "python",
  careerProfileKey: "ai-engineer",
  careerProfileDisplayName: "AI Engineer",
  description: "Implement it.",
  starterCode: "def top_k_tokens(text, k):\n    return []",
  difficulty: "easy",
};

const historyRow: CodingAttemptHistoryView = {
  id: "attempt-1",
  challengeKey: "distinct-in-order",
  challengeTitle: "Distinct values in order",
  language: "csharp",
  careerProfileKey: "dotnet-backend-engineer",
  status: "failed",
  passedTests: 1,
  totalTests: 4,
  tests: [{ name: "empty input", passed: false, message: "bad" }],
  compileError: null,
  runtimeError: null,
  timedOut: false,
  createdAt: "2026-12-17T00:00:00Z",
  previousAttempt: null,
  feedback: {
    summary: "Coach summary.",
    rootCause: "Missing guard.",
    suggestions: ["Handle empty input."],
    nextSteps: ["Add an edge test."],
    promptVersion: "coding-review-1",
    modelId: "test-reasoning",
    createdAt: "2026-12-17T00:00:00Z",
  },
  code: "history code",
};

beforeEach(() => {
  serverApiJsonMock.mockReset();
});
afterEach(cleanup);

describe("CodingPage", () => {
  it("renders challenges, loads per-challenge history and applies string focus", async () => {
    mockServer((url) => {
      if (url === "/api/v1/coding-challenges") return [csharpChallenge, pythonChallenge];
      if (url === "/api/v1/coding-attempts/history?challengeKey=distinct-in-order") return [historyRow];
      if (url === "/api/v1/coding-attempts/history?challengeKey=top-k-tokens") return [];
      throw new Error(`unexpected ${url}`);
    });

    const { container } = render(
      await CodingPage({ searchParams: Promise.resolve({ challenge: "distinct-in-order" }) }),
    );

    expect(screen.getByRole("heading", { name: "Coding Lab" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: ".NET Backend Engineer" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "AI Engineer" })).toBeTruthy();
    expect(await screen.findByTestId("monaco-coding/distinct-in-order.cs")).toBeTruthy();
    expect(screen.getAllByText("Easy")).toHaveLength(2);
    expect(screen.getByText("Coach feedback")).toBeTruthy();
    expect(screen.getByText("Coach summary.")).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Attempt history" })).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Load attempt 1 for Distinct values in order" }),
    ).toBeTruthy();
    expect(container.querySelector("#challenge-distinct-in-order")?.className).toContain("ring-focus-ring");
    expect(container.querySelector("#challenge-top-k-tokens")?.className).not.toContain("ring-focus-ring");
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/coding-challenges");
    expect(serverApiJsonMock).toHaveBeenCalledWith(
      "/api/v1/coding-attempts/history?challengeKey=distinct-in-order",
    );
    expect(serverApiJsonMock).toHaveBeenCalledWith(
      "/api/v1/coding-attempts/history?challengeKey=top-k-tokens",
    );
    const csharpEditor = screen.getByTestId("monaco-coding/distinct-in-order.cs");
    expect(csharpEditor.getAttribute("data-value")).toBe("history code");
    expect(screen.getByTestId("monaco-coding/top-k-tokens.py").getAttribute("data-value")).toContain(
      "top_k_tokens",
    );
  });

  it("tolerates history failures and ignores array, unknown or missing focus", async () => {
    mockServer((url) => {
      if (url === "/api/v1/coding-challenges") return [pythonChallenge];
      if (url.startsWith("/api/v1/coding-attempts/history?")) return Promise.reject(new Error("offline"));
      throw new Error(`unexpected ${url}`);
    });

    let rendered = render(
      await CodingPage({ searchParams: Promise.resolve({ challenge: ["top-k-tokens"] }) }),
    );
    expect(screen.getByRole("heading", { name: "Coding Lab" })).toBeTruthy();
    expect(await screen.findByTestId("monaco-coding/top-k-tokens.py")).toBeTruthy();
    expect(rendered.container.querySelector(".ring-focus-ring")).toBeNull();
    expect(screen.queryByRole("heading", { name: "Attempt history" })).toBeNull();
    rendered.unmount();

    rendered = render(
      await CodingPage({ searchParams: Promise.resolve({ challenge: "unknown" }) }),
    );
    expect(rendered.container.querySelector(".ring-focus-ring")).toBeNull();

    rendered.unmount();
    rendered = render(await CodingPage());
    expect(rendered.container.querySelector(".ring-focus-ring")).toBeNull();
    expect(screen.getByTestId("monaco-coding/top-k-tokens.py").getAttribute("data-value")).toContain(
      "top_k_tokens",
    );
  });

  it("connects shell when not ready and redirects or rethrows errors", async () => {
    serverApiJsonMock.mockRejectedValueOnce(new NotReadyError());
    render(await CodingPage());
    expect(screen.getByRole("status").textContent).toContain("Connecting");

    cleanup();
    serverApiJsonMock.mockReset();
    serverApiJsonMock.mockRejectedValueOnce(new UnauthorizedError());
    await expect(CodingPage()).rejects.toThrow("redirect:/signin?returnUrl=%2Fcoding");

    serverApiJsonMock.mockRejectedValueOnce(new ApiError(500, "boom", "SERVER_ERROR"));
    await expect(CodingPage()).rejects.toThrow("boom");
  });
});
