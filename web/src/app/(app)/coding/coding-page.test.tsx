// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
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
// Coding Lab asks for the certificate state; the answer "off" adds nothing to the page.
vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(async () => ({
    enabled: false,
    certificates: [],
    track: null,
    closedByDataDeletion: [],
  })),
  invalidateBootstrap: vi.fn(),
}));
vi.mock("@monaco-editor/react", () => ({
  loader: { config: () => undefined },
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
  competencyKeys: ["dotnet.code-quality-review"],
  examples: [{ input: "Solution.DistinctInOrder(new[] { 1, 1 })", output: "[1]", explanation: "Removes duplicates." }],
  hints: ["Hint one.", "Hint two.", "Hint three."],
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
  competencyKeys: ["ai.python-engineering"],
  examples: [{ input: "top_k_tokens(\"a b\", 1)", output: "[\"a\"]", explanation: "Picks the top token." }],
  hints: ["Hint one.", "Hint two.", "Hint three."],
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

const projectLine = () =>
  screen.queryByRole("link", { name: "Ready for something bigger? Build a real project." });

function serveWithProjects(projects: () => unknown) {
  mockServer((url) => {
    if (url === "/api/v1/coding-challenges") return [csharpChallenge, pythonChallenge];
    if (url === "/api/v1/bootstrap") return { primaryCareerProfileKey: "dotnet-backend-engineer" };
    if (url.startsWith("/api/v1/coding-attempts/history?")) return [];
    if (url === "/api/v1/projects") return projects();
    throw new Error(`unexpected ${url}`);
  });
}

describe("CodingPage", () => {
  it("links to the guided project only for a profile that offers one", async () => {
    serveWithProjects(() => [{ profileKey: "dotnet-backend-engineer", projectKey: "loan-desk" }]);

    render(await CodingPage());

    expect(projectLine()?.getAttribute("href")).toBe(
      "/career-profiles/dotnet-backend-engineer/project",
    );
    fireEvent.change(screen.getByLabelText("Career Profile"), {
      target: { value: "ai-engineer" },
    });
    expect(projectLine()).toBeNull();
  });

  it("shows the page without the project line when the list fails", async () => {
    serveWithProjects(() => Promise.reject(new Error("offline")));

    render(await CodingPage());

    expect(screen.getByRole("heading", { name: "Coding Lab" })).toBeTruthy();
    expect(projectLine()).toBeNull();
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/projects");
  });

  it("renders the default profile's focused challenge, loads per-challenge history and switches profiles", async () => {
    mockServer((url) => {
      if (url === "/api/v1/coding-challenges") return [csharpChallenge, pythonChallenge];
      if (url === "/api/v1/bootstrap") {
        return { primaryCareerProfileKey: "dotnet-backend-engineer" };
      }
      if (url === "/api/v1/coding-attempts/history?challengeKey=distinct-in-order") return [historyRow];
      if (url === "/api/v1/coding-attempts/history?challengeKey=top-k-tokens") return [];
      throw new Error(`unexpected ${url}`);
    });

    const { container } = render(
      await CodingPage({ searchParams: Promise.resolve({ challenge: "distinct-in-order" }) }),
    );

    expect(screen.getByRole("heading", { name: "Coding Lab" })).toBeTruthy();
    const profileSelect = screen.getByLabelText("Career Profile") as HTMLSelectElement;
    expect([...profileSelect.options].map((option) => option.textContent)).toEqual([
      ".NET Backend Engineer (1)",
      "AI Engineer (1)",
      "Engineering Manager (0)",
    ]);
    expect(profileSelect.value).toBe("dotnet-backend-engineer");
    expect(await screen.findByTestId("monaco-coding/distinct-in-order.cs")).toBeTruthy();
    expect(screen.queryByTestId("monaco-coding/top-k-tokens.py")).toBeNull();
    expect(screen.getByText("Coach feedback")).toBeTruthy();
    expect(screen.getByText("Coach summary.")).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Attempt history" })).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Load attempt 1 for Distinct values in order" }),
    ).toBeTruthy();
    expect(container.querySelector("#challenge-distinct-in-order")?.className).toContain("ring-focus-ring");
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/coding-challenges");
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/bootstrap");
    expect(serverApiJsonMock).toHaveBeenCalledWith(
      "/api/v1/coding-attempts/history?challengeKey=distinct-in-order",
    );
    expect(serverApiJsonMock).toHaveBeenCalledWith(
      "/api/v1/coding-attempts/history?challengeKey=top-k-tokens",
    );
    const csharpEditor = screen.getByTestId("monaco-coding/distinct-in-order.cs");
    expect(csharpEditor.getAttribute("data-value")).toBe("history code");

    fireEvent.change(profileSelect, { target: { value: "ai-engineer" } });
    expect(
      (await screen.findByTestId("monaco-coding/top-k-tokens.py")).getAttribute("data-value"),
    ).toContain("top_k_tokens");
  });

  it("preselects the saved default Career Profile when no challenge is focused", async () => {
    mockServer((url) => {
      if (url === "/api/v1/coding-challenges") return [csharpChallenge, pythonChallenge];
      if (url === "/api/v1/bootstrap") {
        return { primaryCareerProfileKey: "ai-engineer" };
      }
      if (url.startsWith("/api/v1/coding-attempts/history?")) return [];
      throw new Error(`unexpected ${url}`);
    });

    render(await CodingPage());

    const profileSelect = screen.getByLabelText("Career Profile") as HTMLSelectElement;
    expect(profileSelect.value).toBe("ai-engineer");
    expect(profileSelect.selectedOptions[0]?.textContent).toContain("AI Engineer");
    expect(await screen.findByTestId("monaco-coding/top-k-tokens.py")).toBeTruthy();
    expect(screen.getByText("Change the starter code and run the tests to unlock the reference solution.")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Reveal reference solution" })).toBeNull();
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
    expect(
      screen.queryByText("Change the starter code and run the tests to unlock the reference solution."),
    ).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Reveal reference solution" }));
    expect(
      screen.getByText(
        "This shows one working answer. Try the hints first: working it out yourself helps you remember it.",
      ),
    ).toBeTruthy();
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

  it("loads prep brief context in parallel, trims and encodes the id and renders the coaching banner", async () => {
    const calls: string[] = [];
    let resolveHistory: (value: CodingAttemptHistoryView[]) => void = () => undefined;
    const historyPromise = new Promise<CodingAttemptHistoryView[]>((resolve) => {
      resolveHistory = resolve;
    });
    let resolveBrief: (value: unknown) => void = () => undefined;
    const briefPromise = new Promise<unknown>((resolve) => {
      resolveBrief = resolve;
    });
    serverApiJsonMock.mockImplementation(((url: string) => {
      calls.push(url);
      if (url === "/api/v1/coding-challenges") return Promise.resolve([pythonChallenge]);
      if (url === "/api/v1/coding-attempts/history?challengeKey=top-k-tokens") return historyPromise;
      if (url === "/api/v1/prep-briefs/brief%2Fone") return briefPromise;
      throw new Error(`unexpected ${url}`);
    }) as typeof serverApiJson);

    const pagePromise = CodingPage({
      searchParams: Promise.resolve({
        challenge: "top-k-tokens",
        prepBriefId: "  brief/one  ",
      }),
    });
    for (let index = 0; index < 10 && calls.length < 3; index++) {
      await Promise.resolve();
    }
    expect(calls).toContain("/api/v1/coding-attempts/history?challengeKey=top-k-tokens");
    expect(calls).toContain("/api/v1/prep-briefs/brief%2Fone");

    resolveHistory([]);
    resolveBrief({ id: "brief-1", jobDescriptionTitle: "Backend Engineer" });
    const { container } = render(await pagePromise);

    expect(screen.getByRole("heading", { name: "Coding Lab" })).toBeTruthy();
    expect(await screen.findByTestId("monaco-coding/top-k-tokens.py")).toBeTruthy();
    const banner = screen.getByText("Coaching for:").closest("p");
    expect(banner?.textContent).toContain("Backend Engineer");
    expect(banner?.className).toContain("min-w-0");
    expect(banner?.className).toContain("flex-wrap");
    expect(container.querySelector(".ring-focus-ring")).toBeTruthy();
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/prep-briefs/brief%2Fone");
  });

  it("tolerates prep brief fetch failure with the page rendered and no banner", async () => {
    mockServer((url) => {
      if (url === "/api/v1/coding-challenges") return [pythonChallenge];
      if (url.startsWith("/api/v1/coding-attempts/history?")) return [];
      if (url === "/api/v1/prep-briefs/brief-1") return Promise.reject(new Error("offline"));
      throw new Error(`unexpected ${url}`);
    });

    const { container } = render(
      await CodingPage({ searchParams: Promise.resolve({ prepBriefId: "brief-1" }) }),
    );

    expect(screen.getByRole("heading", { name: "Coding Lab" })).toBeTruthy();
    expect(await screen.findByTestId("monaco-coding/top-k-tokens.py")).toBeTruthy();
    expect(container.querySelector(".ring-focus-ring")).toBeNull();
    expect(screen.queryByText("Coaching for:")).toBeNull();
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/prep-briefs/brief-1");
  });

  it("ignores array or blank prepBriefId without fetching a brief", async () => {
    const calls: string[] = [];
    mockServer((url) => {
      calls.push(url);
      if (url === "/api/v1/coding-challenges") return [pythonChallenge];
      if (url.startsWith("/api/v1/coding-attempts/history?")) return [];
      throw new Error(`unexpected ${url}`);
    });

    let rendered = render(
      await CodingPage({ searchParams: Promise.resolve({ prepBriefId: ["brief-1"] }) }),
    );
    expect(await screen.findByTestId("monaco-coding/top-k-tokens.py")).toBeTruthy();
    expect(screen.queryByText("Coaching for:")).toBeNull();
    rendered.unmount();

    rendered = render(
      await CodingPage({ searchParams: Promise.resolve({ prepBriefId: "   " }) }),
    );
    expect(await screen.findByTestId("monaco-coding/top-k-tokens.py")).toBeTruthy();
    expect(screen.queryByText("Coaching for:")).toBeNull();
    rendered.unmount();

    rendered = render(await CodingPage({ searchParams: Promise.resolve({}) }));
    expect(await screen.findByTestId("monaco-coding/top-k-tokens.py")).toBeTruthy();
    expect(screen.queryByText("Coaching for:")).toBeNull();
    expect(calls.filter((url) => url.startsWith("/api/v1/prep-briefs/"))).toHaveLength(0);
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
