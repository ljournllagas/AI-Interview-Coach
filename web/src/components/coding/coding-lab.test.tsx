// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { CertificateListView, CodingTrackView } from "@/lib/certificates/types";
import { applyFeedback } from "@/lib/coding/feedback";
import type {
  CodingAttemptHistoryView,
  CodingAttemptView,
  CodingChallenge,
  CodingFeedbackView,
  CodingSolutionView,
} from "@/lib/coding/types";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import { hasUnsavedChanges } from "@/lib/use-unsaved-changes";
import { CodingLab, toAttemptView } from "./coding-lab";

vi.mock("@monaco-editor/react", () => ({
  loader: { config: () => undefined },
  default: ({
    value,
    onChange,
    language,
    defaultLanguage,
    path,
    height,
  }: {
    value: string;
    onChange?: (value: string) => void;
    language?: string;
    defaultLanguage?: string;
    path?: string;
    height?: string;
  }) => (
    <textarea
      data-testid={`editor-${path}`}
      data-language={language}
      data-default-language={defaultLanguage}
      data-height={height}
      data-path={path}
      value={value}
      onChange={(event) => onChange?.(event.target.value)}
    />
  ),
}));

// The certificate state has its own mock, so that the other tests count only their own calls.
const { apiFetchMock, certificatesMock } = vi.hoisted(() => ({
  apiFetchMock: vi.fn(),
  certificatesMock: vi.fn(),
}));
vi.mock("@/lib/api/client", () => ({
  apiFetch: (...args: [string, RequestInit?]) =>
    args[0].startsWith("/api/v1/certificates")
      ? certificatesMock(...args)
      : apiFetchMock(...args),
  invalidateBootstrap: vi.fn(),
}));

const hardChallenge: CodingChallenge = {
  key: "reciprocal-rank-fusion",
  title: "Reciprocal rank fusion",
  language: "python",
  careerProfileKey: "ai-engineer",
  careerProfileDisplayName: "AI Engineer",
  description: "Implement reciprocal_rank_fusion.",
  starterCode: "def reciprocal_rank_fusion(rankings, k=60):\n    return []",
  difficulty: "hard",
  competencyKeys: ["ai.retrieval-search"],
  examples: [{ input: "reciprocal_rank_fusion([\"a\"])", output: "[\"a\"]", explanation: "Fuses one ranking." }],
  hints: ["Hard hint one.", "Hard hint two.", "Hard hint three."],
};

const challenges: CodingChallenge[] = [
  {
    key: "distinct-in-order",
    title: "Distinct values in order",
    language: "csharp",
    careerProfileKey: "dotnet-backend-engineer",
    careerProfileDisplayName: ".NET Backend Engineer",
    description: "Implement DistinctInOrder.",
    starterCode: "public static class Solution { public static int[] DistinctInOrder(int[] values) { return values; } }",
    difficulty: "easy",
    competencyKeys: ["dotnet.code-quality-review"],
    examples: [
      { input: "Solution.DistinctInOrder(new[] { 1, 1 })", output: "[1]", explanation: "Removes duplicates." },
      { input: "Solution.DistinctInOrder(null!)", output: "throws ArgumentNullException", explanation: "Rejects null." },
    ],
    hints: ["First nudge.", "Second outline.", "Third pitfalls."],
  },
  {
    key: "top-k-tokens",
    title: "Top K tokens",
    language: "python",
    careerProfileKey: "ai-engineer",
    careerProfileDisplayName: "AI Engineer",
    description: "Implement top_k_tokens.",
    starterCode: "def top_k_tokens(text, k):\n    return []",
    difficulty: "medium",
    competencyKeys: ["ai.python-engineering"],
    examples: [{ input: "top_k_tokens(\"a b\", 1)", output: "[\"a\"]", explanation: "Picks the top token." }],
    hints: ["Python nudge.", "Python outline.", "Python pitfalls."],
  },
];

function solutionView(key: string): CodingSolutionView {
  const language =
    [...challenges, hardChallenge].find((challenge) => challenge.key === key)?.language ?? "csharp";
  return {
    challengeKey: key,
    language,
    referenceSolution: `reference code for ${key}`,
    explanation: `Reference explanation for ${key}.`,
    timeComplexity: "O(n) time",
    spaceComplexity: "O(n) space",
  };
}

function isSolutionCall(url: string): boolean {
  return url.startsWith("/api/v1/coding-challenges/") && url.endsWith("/solution");
}

function installApiMock(
  handler: (url: string, init?: RequestInit) => unknown | Promise<unknown>,
  solutionHandler?: (key: string) => unknown | Promise<unknown>,
) {
  apiFetchMock.mockImplementation(((url: string, init?: RequestInit) => {
    if (isSolutionCall(url)) {
      const key = decodeURIComponent(
        url.slice("/api/v1/coding-challenges/".length, -"/solution".length),
      );
      return Promise.resolve().then(() => (solutionHandler ? solutionHandler(key) : solutionView(key)));
    }
    return Promise.resolve().then(() => handler(url, init));
  }) as typeof apiFetch);
}

function chooseProfile(key: string) {
  fireEvent.change(screen.getByLabelText("Career Profile"), { target: { value: key } });
}

function nonSolutionCalls() {
  return apiFetchMock.mock.calls.filter(([url]) => !isSolutionCall(String(url)));
}

function alertWithText(text: string) {
  return screen
    .getAllByText(text)
    .map((element) => element.closest("[role='alert']"))
    .find(Boolean);
}

function attempt(overrides: Partial<CodingAttemptView> = {}): CodingAttemptView {
  return {
    id: "attempt-1",
    challengeKey: "distinct-in-order",
    challengeTitle: "Distinct values in order",
    language: "csharp",
    careerProfileKey: "dotnet-backend-engineer",
    status: "passed",
    passedTests: 4,
    totalTests: 4,
    tests: [
      { name: "empty input", passed: true, message: "" },
      { name: "removes duplicates", passed: true, message: "" },
    ],
    compileError: null,
    runtimeError: null,
    timedOut: false,
    createdAt: "2026-12-17T00:00:00Z",
    previousAttempt: null,
    feedback: null,
    ...overrides,
  };
}

function historyItem(
  overrides: Partial<CodingAttemptHistoryView> = {},
): CodingAttemptHistoryView {
  return {
    ...attempt(overrides),
    code: "history code",
    ...overrides,
  };
}

function feedback(overrides: Partial<CodingFeedbackView> = {}): CodingFeedbackView {
  return {
    summary: "Coach summary.",
    rootCause: "Missing empty guard.",
    suggestions: ["Handle empty arrays."],
    nextSteps: ["Add an edge-case check."],
    promptVersion: "coding-review-1",
    modelId: "test-reasoning",
    createdAt: "2026-12-17T00:00:00Z",
    ...overrides,
  };
}

const limitedAccess = {
  keyState: "missing",
  keySource: "none",
  maskedKey: null,
  tier: null,
  limitedMode: true,
  aiAvailable: false,
} as const;

const consentOnlyAccess = {
  keyState: "active",
  keySource: "personal",
  maskedKey: null,
  tier: "paid",
  limitedMode: false,
  aiAvailable: false,
} as const;

function track(overrides: Partial<CodingTrackView> = {}): CodingTrackView {
  return {
    careerProfileKey: "dotnet-backend-engineer",
    trackName: ".NET Backend Engineer",
    state: "in_progress",
    total: 8,
    passedKeys: [],
    ownPassed: 0,
    ownNeeded: 6,
    openedBeforePass: [],
    nextChallengeKey: null,
    ...overrides,
  };
}

function certificateList(view: CodingTrackView | null, enabled = true): CertificateListView {
  return { enabled, certificates: [], track: view, closedByDataDeletion: [] };
}

/** Lets the certificate load finish. */
async function settle() {
  await act(async () => {});
}

beforeEach(() => {
  apiFetchMock.mockReset();
  certificatesMock.mockReset();
  certificatesMock.mockResolvedValue(certificateList(null, false));
});

afterEach(cleanup);

/** Sends the open report form and returns what was named. */
async function sendReport(button: HTMLElement) {
  fireEvent.click(button);
  fireEvent.click(screen.getByRole("button", { name: "Send report" }));
  await screen.findByText("Report sent.");
  const [, init] = apiFetchMock.mock.calls.find(([path]) => path === "/api/v1/content-reports")!;
  const { contentType, contentId } = JSON.parse(String(init?.body));
  return { contentType, contentId };
}

describe("CodingLab", () => {
  it("opens one challenge workspace for the default profile and switches profile and challenge", async () => {
    render(<CodingLab challenges={challenges} />);

    const profileSelect = screen.getByLabelText("Career Profile") as HTMLSelectElement;
    expect(profileSelect.value).toBe("dotnet-backend-engineer");
    expect([...profileSelect.options].map((option) => option.textContent)).toEqual([
      ".NET Backend Engineer (1)",
      "AI Engineer (1)",
      "Engineering Manager (0)",
    ]);
    const challengeSelect = screen.getByLabelText("Challenge") as HTMLSelectElement;
    expect(challengeSelect.value).toBe("distinct-in-order");
    expect(challengeSelect.options[0]?.textContent).toContain("Easy");
    expect(challengeSelect.options[0]?.textContent).toContain("Not attempted");
    const csharp = await screen.findByTestId("editor-coding/distinct-in-order.cs");
    expect(csharp.getAttribute("data-language")).toBe("csharp");
    expect(csharp.getAttribute("data-default-language")).toBe("csharp");
    expect((csharp as HTMLTextAreaElement).value).toContain("DistinctInOrder");
    expect(screen.queryByTestId("editor-coding/top-k-tokens.py")).toBeNull();
    expect(
      screen.getByRole("button", { name: "Run tests for Distinct values in order" }),
    ).toBeTruthy();
    fireEvent.change(csharp, { target: { value: "changed csharp" } });

    chooseProfile("ai-engineer");
    const python = await screen.findByTestId("editor-coding/top-k-tokens.py");
    expect(python.getAttribute("data-language")).toBe("python");
    expect(python.getAttribute("data-default-language")).toBe("python");
    expect((python as HTMLTextAreaElement).value).toContain("top_k_tokens");
    expect(screen.queryByTestId("editor-coding/distinct-in-order.cs")).toBeNull();
    expect(screen.getByRole("button", { name: "Run tests for Top K tokens" })).toBeTruthy();
    fireEvent.change(python, { target: { value: "def top_k_tokens(text, k):\n    return ['changed']" } });
    expect((python as HTMLTextAreaElement).value).toContain("changed");

    chooseProfile("dotnet-backend-engineer");
    const restored = await screen.findByTestId("editor-coding/distinct-in-order.cs");
    expect((restored as HTMLTextAreaElement).value).toBe("changed csharp");
  });

  it("shows an explicit interview-only state when the default profile has no coding challenges", () => {
    render(
      <CodingLab
        challenges={challenges}
        defaultProfileKey="engineering-manager"
        defaultProfileName="Engineering Manager"
      />,
    );

    const profileSelect = screen.getByLabelText("Career Profile") as HTMLSelectElement;
    expect(profileSelect.value).toBe("engineering-manager");
    expect(profileSelect.selectedOptions[0]?.textContent).toContain("Engineering Manager");
    expect((screen.getByLabelText("Challenge") as HTMLSelectElement).disabled).toBe(true);
    expect(
      screen.getByRole("heading", { name: "Engineering Manager is an interview-only track" }),
    ).toBeTruthy();
    expect(
      screen.getByRole("link", { name: "Practice in an interview" }).getAttribute("href"),
    ).toBe("/interviews/new?profile=engineering-manager");
    expect(screen.queryByTestId("editor-coding/distinct-in-order.cs")).toBeNull();
  });

  it("includes Engineering Manager for a non-EM default user and shows the interview-only state", () => {
    render(<CodingLab challenges={challenges} />);

    const profileSelect = screen.getByLabelText("Career Profile") as HTMLSelectElement;
    const managerOption = [...profileSelect.options].find(
      (option) => option.value === "engineering-manager",
    );
    expect(managerOption?.textContent).toContain("Engineering Manager");
    expect(profileSelect.value).toBe("dotnet-backend-engineer");

    chooseProfile("engineering-manager");

    expect(profileSelect.value).toBe("engineering-manager");
    expect(
      screen.getByRole("heading", { name: "Engineering Manager is an interview-only track" }),
    ).toBeTruthy();
    expect(
      screen.getByRole("link", { name: "Practice in an interview" }).getAttribute("href"),
    ).toBe("/interviews/new?profile=engineering-manager");
    expect(
      screen.getByRole("link", { name: "Open Interview Drills" }).getAttribute("href"),
    ).toBe("/drills?profile=engineering-manager");
    const solid = [...document.querySelectorAll("a[data-slot='button'], button[data-slot='button']")].filter(
      (element) => element.classList.contains("bg-primary"),
    );
    expect(solid).toHaveLength(1);
    expect(solid[0].textContent).toBe("Practice in an interview");
    expect(
      screen.getByRole("link", { name: "Open Interview Drills" }).className,
    ).toContain("border-border-control");
  });

  it("routes the interview-only CTA to key settings for a non-EM default user in limited mode", () => {
    render(
      <AiAccessProvider
        initialAiAccess={limitedAccess}
        initialAiConsentState="current"
      >
        <CodingLab challenges={challenges} />
      </AiAccessProvider>,
    );

    chooseProfile("engineering-manager");

    const cta = screen.getByRole("link", { name: "Add Gemini API key to practice" });
    expect(cta.getAttribute("href")).toBe("/settings#gemini-key");
    expect(cta.classList.contains("bg-primary")).toBe(false);
    expect(cta.className).toContain("border-border-control");
    const drills = screen.getByRole("link", { name: "Open Interview Drills" });
    expect(drills.getAttribute("href")).toBe("/drills?profile=engineering-manager");
    expect(drills.className.split(/\s+/)).toContain("bg-primary");
    expect(
      drills.compareDocumentPosition(cta) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    const solid = [...document.querySelectorAll("a[data-slot='button'], button[data-slot='button']")].filter(
      (element) => element.classList.contains("bg-primary"),
    );
    expect(solid).toHaveLength(1);
    expect(solid[0].textContent).toContain("Open Interview Drills");
  });

  it("routes the interview-only card CTA to the key settings when AI is unavailable", () => {
    render(
      <AiAccessProvider
        initialAiAccess={{
          keyState: "missing",
          keySource: "none",
          maskedKey: null,
          tier: null,
          limitedMode: true,
          aiAvailable: false,
        }}
        initialAiConsentState="current"
      >
        <CodingLab
          challenges={challenges}
          defaultProfileKey="engineering-manager"
          defaultProfileName="Engineering Manager"
        />
      </AiAccessProvider>,
    );

    const notice = document.querySelector("[data-feature='coding']") as HTMLElement;
    const heading = screen.getByRole("heading", {
      name: "Engineering Manager is an interview-only track",
    });
    expect(notice).toBeTruthy();
    expect(
      notice.compareDocumentPosition(heading) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    const cta = screen.getByRole("link", { name: "Add Gemini API key to practice" });
    expect(cta.getAttribute("href")).toBe("/settings#gemini-key");
    expect(cta.className.split(/\s+/)).toContain("bg-surface");
    expect(cta.className.split(/\s+/)).not.toContain("bg-primary");
    expect(screen.queryByRole("link", { name: "Practice in an interview" })).toBeNull();
    expect(
      screen.getByText(
        /add a Gemini API key to practice Engineering Manager scenarios in an interview/,
      ),
    ).toBeTruthy();
    const drills = screen.getByRole("link", { name: "Open Interview Drills" });
    expect(drills.getAttribute("href")).toBe("/drills?profile=engineering-manager");
    expect(drills.className.split(/\s+/)).toContain("bg-primary");
    expect(
      drills.compareDocumentPosition(cta) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      screen.getByRole("link", { name: "Add Gemini API key" }).getAttribute("href"),
    ).toBe("/settings#gemini-key");
    expect(screen.getByRole("status").textContent).toContain(
      "AI features need your own Gemini API key.",
    );
    const solid = [...document.querySelectorAll("a[data-slot='button'], button[data-slot='button']")].filter(
      (element) => element.classList.contains("bg-primary"),
    );
    expect(solid).toHaveLength(1);
    expect(solid[0].textContent).toContain("Open Interview Drills");
    expect(screen.getByRole("status").textContent).toContain(
      "AI features need your own Gemini API key.",
    );
  });

  it("asks for consent on the interview-only CTA when only consent is missing", () => {
    render(
      <AiAccessProvider
        initialAiAccess={consentOnlyAccess}
        initialAiConsentState="never"
      >
        <CodingLab
          challenges={challenges}
          defaultProfileKey="engineering-manager"
          defaultProfileName="Engineering Manager"
        />
      </AiAccessProvider>,
    );

    const heading = screen.getByRole("heading", {
      name: "Engineering Manager is an interview-only track",
    });
    const card = heading.closest("[data-slot='card']") as HTMLElement;
    const cta = within(card).getByRole("link", { name: "Review AI consent to practice" });
    expect(cta.getAttribute("href")).toBe("/settings#privacy");
    expect(within(card).queryByRole("link", { name: /Add Gemini API key/ })).toBeNull();
    const drills = within(card).getByRole("link", { name: "Open Interview Drills" });
    expect(drills.getAttribute("href")).toBe("/drills?profile=engineering-manager");
    expect(drills.className.split(/\s+/)).toContain("bg-primary");
    expect(cta.className.split(/\s+/)).toContain("bg-surface");
    expect(
      drills.compareDocumentPosition(cta) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    const solid = [...card.querySelectorAll("a[data-slot='button'], button[data-slot='button']")].filter(
      (element) => element.classList.contains("bg-primary"),
    );
    expect(solid).toHaveLength(1);
    expect(solid[0].textContent).toContain("Open Interview Drills");
    expect(
      within(card).getByText(
        /review AI consent to practice Engineering Manager scenarios in an interview/,
      ),
    ).toBeTruthy();
    expect(within(card).queryByText(/add a Gemini API key to practice/)).toBeNull();
  });

  it("keeps Run tests as the only solid primary in limited Coding Lab", async () => {
    render(
      <AiAccessProvider
        initialAiAccess={{
          keyState: "missing",
          keySource: "none",
          maskedKey: null,
          tier: null,
          limitedMode: true,
          aiAvailable: false,
        }}
        initialAiConsentState="current"
      >
        <CodingLab challenges={challenges} />
      </AiAccessProvider>,
    );

    const keyCta = screen.getByRole("link", { name: "Add Gemini API key" });
    expect(keyCta.getAttribute("href")).toBe("/settings#gemini-key");
    expect(keyCta.className.split(/\s+/)).not.toContain("bg-primary");
    expect(await screen.findByTestId("editor-coding/distinct-in-order.cs")).toBeTruthy();

    const solid = [...document.querySelectorAll("a[data-slot='button'], button[data-slot='button']")].filter(
      (element) => element.classList.contains("bg-primary"),
    );
    expect(solid).toHaveLength(1);
    expect(solid[0].getAttribute("aria-label")).toBe("Run tests for Distinct values in order");
  });

  it("describes the disabled Get feedback button with its visible limited-mode reason", async () => {
    installApiMock(() => {
      throw new Error("unexpected request");
    });
    render(
      <AiAccessProvider initialAiAccess={limitedAccess} initialAiConsentState="current">
        <CodingLab
          challenges={challenges}
          initialHistory={{ "distinct-in-order": [historyItem()] }}
        />
      </AiAccessProvider>,
    );

    const button = screen.getByRole("button", {
      name: "Get feedback for Distinct values in order",
    }) as HTMLButtonElement;
    expect(button.disabled).toBe(true);
    const reasonId = button.getAttribute("aria-describedby");
    expect(reasonId).toBeTruthy();
    const reason = document.getElementById(reasonId ?? "");
    expect(reason?.textContent).toContain(
      "Get feedback needs your own Gemini API key. Add one in Settings to use AI feedback.",
    );
    expect(await screen.findByTestId("editor-coding/distinct-in-order.cs")).toBeTruthy();
    expect(await screen.findByText("O(n) time")).toBeTruthy();
  });

  it("describes the disabled Get feedback button with a consent reason when only consent is missing", async () => {
    installApiMock(() => {
      throw new Error("unexpected request");
    });
    render(
      <AiAccessProvider initialAiAccess={consentOnlyAccess} initialAiConsentState="never">
        <CodingLab
          challenges={challenges}
          initialHistory={{ "distinct-in-order": [historyItem()] }}
        />
      </AiAccessProvider>,
    );

    const button = screen.getByRole("button", {
      name: "Get feedback for Distinct values in order",
    }) as HTMLButtonElement;
    expect(button.disabled).toBe(true);
    const reasonId = button.getAttribute("aria-describedby");
    expect(reasonId).toBeTruthy();
    const reason = document.getElementById(reasonId ?? "");
    expect(reason?.textContent).toContain(
      "Get feedback needs your AI consent. Review AI consent in Settings to use AI feedback.",
    );
    expect(reason?.textContent).not.toContain("Gemini API key");
    expect(await screen.findByTestId("editor-coding/distinct-in-order.cs")).toBeTruthy();
    expect(await screen.findByText("O(n) time")).toBeTruthy();
  });

  it("offers a Skip to editor link that focuses the editor below xl", () => {
    render(<CodingLab challenges={[hardChallenge]} />);

    const link = screen.getByRole("link", { name: "Skip to editor" });
    expect(screen.getByRole("button", { name: "Report a problem" })).toBeTruthy();
    expect(link.className).toContain("xl:hidden");
    fireEvent.click(link);

    const editor = document.getElementById(link.getAttribute("href")!.slice(1));
    expect(document.activeElement).toBe(editor);
    expect(editor?.childElementCount).toBeGreaterThan(0);
  });

  it("R23 reports the open challenge by its key", async () => {
    installApiMock(() => undefined);
    render(<CodingLab challenges={[hardChallenge]} />);

    expect(await sendReport(screen.getByRole("button", { name: "Report a problem" }))).toEqual({
      contentType: "coding_challenge",
      contentId: hardChallenge.key,
    });
  });

  it("renders hard difficulty labels", async () => {
    render(<CodingLab challenges={[hardChallenge]} />);

    expect(screen.getAllByText("Hard").length).toBeGreaterThan(0);
    expect(await screen.findByTestId("editor-coding/reciprocal-rank-fusion.py")).toBeTruthy();
  });

  it("runs tests with busy state, disables all run buttons, ignores duplicates and renders results", async () => {
    let resolveAttempt: (value: CodingAttemptView) => void = () => undefined;
    const pending = new Promise<CodingAttemptView>((resolve) => {
      resolveAttempt = resolve;
    });
    apiFetchMock.mockReturnValueOnce(pending);
    render(<CodingLab challenges={challenges} />);

    const runCsharp = screen.getByRole("button", { name: "Run tests for Distinct values in order" }) as HTMLButtonElement;
    fireEvent.click(runCsharp);
    fireEvent.click(runCsharp);

    expect(runCsharp.disabled).toBe(true);
    expect(runCsharp.getAttribute("aria-busy")).toBe("true");
    const busy = screen.getByRole("button", { name: "Running. Distinct values in order" });
    expect(within(busy.closest("div")!.parentElement!).getByText("Running.")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/coding-attempts", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        challengeKey: "distinct-in-order",
        code: "public static class Solution { public static int[] DistinctInOrder(int[] values) { return values; } }",
      }),
    });

    resolveAttempt(
      attempt({
        status: "failed",
        passedTests: 1,
        totalTests: 2,
        tests: [
          { name: "empty input", passed: true, message: "" },
          { name: "removes duplicates", passed: false, message: "Output did not match expected behavior." },
        ],
        previousAttempt: {
          id: "attempt-0",
          status: "compile_error",
          passedTests: 0,
          totalTests: 4,
          createdAt: "2026-12-16T00:00:00Z",
        },
      }),
    );

    await waitFor(() =>
      expect(screen.getAllByText("1 of 2 tests passed.").length).toBeGreaterThan(0),
    );
    expect(screen.getByText("Passed · empty input")).toBeTruthy();
    expect(screen.getByText("Failed · removes duplicates")).toBeTruthy();
    expect(screen.getByText("Output did not match expected behavior.")).toBeTruthy();
    expect(screen.getByText("Previous attempt: Compilation failed.")).toBeTruthy();
    const status = screen
      .getAllByText("1 of 2 tests passed.")
      .map((element) => element.closest("[role='status']"))
      .find(Boolean);
    expect(status?.getAttribute("aria-live")).toBe("polite");
    expect(runCsharp.disabled).toBe(false);
  });

  it("shows the new attempt in history immediately without a reload and loads its code", async () => {
    installApiMock((url) => {
      if (url === "/api/v1/coding-attempts") {
        return attempt({ id: "fresh-1", status: "passed", passedTests: 4, totalTests: 4 });
      }
      throw new Error(`unexpected ${url}`);
    });
    render(<CodingLab challenges={challenges} />);
    expect(screen.queryByRole("heading", { name: "Attempt history" })).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));

    expect(
      await screen.findByRole("heading", { name: "Attempt history", level: 3 }),
    ).toBeTruthy();
    const list = screen.getByRole("list", {
      name: "Attempt history for Distinct values in order",
    });
    const items = within(list).getAllByRole("listitem");
    expect(items).toHaveLength(1);
    expect(within(items[0]).getByText("All tests passed.")).toBeTruthy();

    const editor = (await screen.findByTestId(
      "editor-coding/distinct-in-order.cs",
    )) as HTMLTextAreaElement;
    fireEvent.change(editor, { target: { value: "changed after run" } });
    fireEvent.click(
      within(items[0]).getByRole("button", {
        name: "Load attempt 1 for Distinct values in order",
      }),
    );
    expect(editor.value).toContain("DistinctInOrder");
  });

  it("filters languages and difficulties per profile and lists challenge statuses in the select", async () => {
    render(
      <CodingLab
        challenges={challenges}
        initialHistory={{
          "distinct-in-order": [
            historyItem({ status: "failed", passedTests: 1, totalTests: 4 }),
          ],
        }}
      />,
    );

    const language = screen.getByLabelText("Language") as HTMLSelectElement;
    const difficulty = screen.getByLabelText("Difficulty") as HTMLSelectElement;
    expect([...language.options].map((option) => option.textContent)).toEqual(["All", "C#"]);
    expect([...difficulty.options].map((option) => option.textContent)).toEqual(["All", "Easy"]);
    const challengeSelect = screen.getByLabelText("Challenge") as HTMLSelectElement;
    expect([...challengeSelect.options].map((option) => option.textContent)).toEqual([
      "Distinct values in order · Easy · 1 of 4 tests passed.",
    ]);

    chooseProfile("ai-engineer");
    expect([...(screen.getByLabelText("Language") as HTMLSelectElement).options].map(
      (option) => option.textContent,
    )).toEqual(["All", "Python"]);
    expect(
      await screen.findByTestId("editor-coding/top-k-tokens.py"),
    ).toBeTruthy();
    expect([...challengeSelect.options].map((option) => option.textContent)).toEqual([
      "Top K tokens · Medium · Not attempted",
    ]);
  });

  it("discloses what Get feedback sends and that it uses the AI budget", async () => {
    installApiMock(() => attempt());
    render(<CodingLab challenges={challenges} />);
    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));

    await screen.findByRole("button", { name: "Get feedback for Distinct values in order" });
    expect(
      screen.getByText(
        "Sends this code, its test results and any active Prep Brief context to Google Gemini under your AI consent. It uses your monthly AI budget.",
      ),
    ).toBeTruthy();
  });

  it("guards empty and over-limit drafts, shows coded error alerts and restores per-challenge guard", async () => {
    apiFetchMock.mockRejectedValueOnce(
      new (await import("@/lib/api/errors")).ApiError(
        503,
        "The code runner is unavailable. Try again.",
        "CODING_RUNNER_UNAVAILABLE",
      ),
    );
    render(<CodingLab challenges={challenges} />);
    const csharpEditor = await screen.findByTestId("editor-coding/distinct-in-order.cs");
    const runCsharp = screen.getByRole("button", { name: "Run tests for Distinct values in order" }) as HTMLButtonElement;

    fireEvent.change(csharpEditor, { target: { value: "   " } });
    expect(runCsharp.disabled).toBe(true);
    expect(screen.queryByText("Write between 1 and 20,000 characters.")).toBeNull();

    fireEvent.change(csharpEditor, { target: { value: "a".repeat(20_001) } });
    expect(screen.getByText("Write between 1 and 20,000 characters.")).toBeTruthy();
    expect(runCsharp.disabled).toBe(true);

    fireEvent.change(csharpEditor, { target: { value: "  public static class Solution { public static int[] DistinctInOrder(int[] values) { return values; } }  " } });
    expect(screen.queryByText("Write between 1 and 20,000 characters.")).toBeNull();
    fireEvent.click(runCsharp);

    expect((await screen.findByText("The code runner is unavailable. Try again.")).getAttribute("role")).toBe("alert");
    expect(runCsharp.disabled).toBe(false);

    chooseProfile("ai-engineer");
    const runPython = (await screen.findByRole("button", {
      name: "Run tests for Top K tokens",
    })) as HTMLButtonElement;
    expect(runPython.disabled).toBe(false);
  });

  it("renders supplied feedback automatically as sibling panel outside result status", async () => {
    installApiMock(() => attempt({ feedback: feedback() }));
    render(<CodingLab challenges={challenges} />);
    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));

    expect(
      await screen.findByRole("heading", { name: "Coach feedback", level: 3 }),
    ).toBeTruthy();
    expect(screen.getByText("Coach summary.")).toBeTruthy();
    expect(screen.getByText("Missing empty guard.")).toBeTruthy();
    expect(screen.getByText("Handle empty arrays.")).toBeTruthy();
    expect(screen.getByText("Add an edge-case check.")).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Suggestions", level: 3 })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Next steps", level: 3 })).toBeTruthy();
    const resultPanel = screen
      .getAllByText("All tests passed.")
      .map((element) => element.closest("[role='status']"))
      .find(Boolean);
    expect(resultPanel?.textContent).not.toContain("Get feedback");
    expect(screen.getByRole("button", { name: "Get feedback for Distinct values in order" })).toBeTruthy();
  });

  it("requests feedback with busy names, disables all controls, ignores duplicates and shows 403 settings link", async () => {
    let resolveFeedback: (value: CodingFeedbackView) => void = () => undefined;
    const pendingFeedback = new Promise<CodingFeedbackView>((resolve) => {
      resolveFeedback = resolve;
    });
    const { ApiError } = await import("@/lib/api/errors");
    const nonSolutionQueue: Array<() => unknown | Promise<unknown>> = [
      () => attempt(),
      () => pendingFeedback,
      () => Promise.reject(new ApiError(403, "AI consent is required.", "CONSENT_REQUIRED")),
      () =>
        Promise.reject(
          new ApiError(503, "The code runner is unavailable. Try again.", "CODING_RUNNER_UNAVAILABLE"),
        ),
    ];
    installApiMock(() => {
      const next = nonSolutionQueue.shift();
      if (!next) throw new Error("unexpected request");
      return next();
    });
    render(<CodingLab challenges={challenges} />);
    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));
    await waitFor(() =>
      expect(screen.getAllByText("All tests passed.").length).toBeGreaterThan(0),
    );

    const runCsharp = screen.getByRole("button", { name: "Run tests for Distinct values in order" }) as HTMLButtonElement;
    const getFeedbackButton = screen.getByRole("button", { name: "Get feedback for Distinct values in order" }) as HTMLButtonElement;
    fireEvent.click(getFeedbackButton);

    const busy = screen.getByRole("button", { name: "Getting feedback. Distinct values in order" }) as HTMLButtonElement;
    expect(busy.disabled).toBe(true);
    expect(busy.getAttribute("aria-busy")).toBe("true");
    expect(runCsharp.disabled).toBe(true);
    fireEvent.click(busy);
    expect(nonSolutionCalls()).toHaveLength(2);
    expect(nonSolutionCalls().at(-1)).toEqual([
      "/api/v1/coding-attempts/attempt-1/feedback",
      { method: "POST" },
    ]);
    resolveFeedback(feedback());
    expect(await screen.findByText("Coach summary.")).toBeTruthy();
    expect(runCsharp.disabled).toBe(false);
    expect(screen.getByRole("button", { name: "Get feedback for Distinct values in order" })).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Get feedback for Distinct values in order" }));
    const alert = await screen.findByText("AI consent is required.");
    expect(alertWithText("AI consent is required.")).toBeTruthy();
    expect(alert.getAttribute("role")).toBe("alert");
    expect(screen.getByRole("link", { name: "Open Privacy settings" }).getAttribute("href")).toBe("/settings#privacy");

    fireEvent.click(runCsharp);
    await screen.findByText("The code runner is unavailable. Try again.");
    expect(screen.queryByRole("link", { name: "Open Privacy settings" })).toBeNull();
  });

  it("renders job context banner and sends prepBriefId with feedback requests", async () => {
    const responses: Array<unknown> = [attempt(), feedback({ summary: "Grounded coach." })];
    installApiMock(() => responses.shift() ?? Promise.reject(new Error("unexpected request")));
    render(
      <CodingLab
        challenges={challenges}
        jobContext={{ prepBriefId: "brief-1", jobDescriptionTitle: "Backend Engineer" }}
      />,
    );

    expect(screen.getByText("Coaching for:").textContent).toBe("Coaching for:");
    const banner = screen.getByText("Coaching for:").closest("p");
    expect(banner?.textContent).toContain("Backend Engineer");
    expect(banner?.className).toContain("min-w-0");
    expect(banner?.className).toContain("flex-wrap");
    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));
    await waitFor(() =>
      expect(screen.getAllByText("All tests passed.").length).toBeGreaterThan(0),
    );
    fireEvent.click(screen.getByRole("button", { name: "Get feedback for Distinct values in order" }));

    expect(await screen.findByText("Grounded coach.")).toBeTruthy();
    expect(nonSolutionCalls().at(-1)).toEqual([
      "/api/v1/coding-attempts/attempt-1/feedback?prepBriefId=brief-1",
      { method: "POST" },
    ]);
  });

  it("clears job context and retries generic feedback after a prep brief 404", async () => {
    const { ApiError } = await import("@/lib/api/errors");
    const responses: Array<() => unknown | Promise<unknown>> = [
      () => attempt(),
      () => Promise.reject(new ApiError(404, "Prep brief not found.", "PREP_BRIEF_NOT_FOUND")),
      () => feedback({ summary: "Generic coach." }),
    ];
    installApiMock(() => {
      const next = responses.shift();
      if (!next) return Promise.reject(new Error("unexpected request"));
      return next();
    });
    render(
      <CodingLab
        challenges={challenges}
        jobContext={{ prepBriefId: "brief-1", jobDescriptionTitle: "Backend Engineer" }}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));
    await waitFor(() =>
      expect(screen.getAllByText("All tests passed.").length).toBeGreaterThan(0),
    );
    fireEvent.click(screen.getByRole("button", { name: "Get feedback for Distinct values in order" }));

    const problem = await screen.findByText(
      "Prep brief context is no longer available. Get feedback again without it.",
    );
    expect(problem.getAttribute("role")).toBe("alert");
    expect(screen.queryByText("Coaching for:")).toBeNull();
    expect(screen.queryByRole("link", { name: "Open Privacy settings" })).toBeNull();
    expect(nonSolutionCalls()[1]).toEqual([
      "/api/v1/coding-attempts/attempt-1/feedback?prepBriefId=brief-1",
      { method: "POST" },
    ]);

    fireEvent.click(screen.getByRole("button", { name: "Get feedback for Distinct values in order" }));
    expect(await screen.findByText("Generic coach.")).toBeTruthy();
    expect(nonSolutionCalls().at(-1)).toEqual([
      "/api/v1/coding-attempts/attempt-1/feedback",
      { method: "POST" },
    ]);
  });

  it("resynchronizes job context when props change across A, B, null and A", async () => {
    const contextA = { prepBriefId: "brief-a", jobDescriptionTitle: "Backend Engineer" };
    const contextB = { prepBriefId: "brief-b", jobDescriptionTitle: "AI Engineer" };
    const responses: Array<unknown> = [
      attempt(),
      feedback({ summary: "A coach." }),
      feedback({ summary: "B coach." }),
      feedback({ summary: "None coach." }),
      feedback({ summary: "A again." }),
    ];
    installApiMock(() => responses.shift() ?? Promise.reject(new Error("unexpected request")));
    const { rerender } = render(<CodingLab challenges={challenges} jobContext={contextA} />);
    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));
    await waitFor(() =>
      expect(screen.getAllByText("All tests passed.").length).toBeGreaterThan(0),
    );
    expect(screen.getByText("Coaching for:").closest("p")?.textContent).toContain("Backend Engineer");
    fireEvent.click(screen.getByRole("button", { name: "Get feedback for Distinct values in order" }));
    expect(await screen.findByText("A coach.")).toBeTruthy();
    expect(nonSolutionCalls().at(-1)).toEqual([
      "/api/v1/coding-attempts/attempt-1/feedback?prepBriefId=brief-a",
      { method: "POST" },
    ]);

    rerender(<CodingLab challenges={challenges} jobContext={contextB} />);
    expect(screen.getByText("Coaching for:").closest("p")?.textContent).toContain("AI Engineer");
    fireEvent.click(screen.getByRole("button", { name: "Get feedback for Distinct values in order" }));
    expect(await screen.findByText("B coach.")).toBeTruthy();
    expect(nonSolutionCalls().at(-1)).toEqual([
      "/api/v1/coding-attempts/attempt-1/feedback?prepBriefId=brief-b",
      { method: "POST" },
    ]);

    rerender(<CodingLab challenges={challenges} jobContext={null} />);
    expect(screen.queryByText("Coaching for:")).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Get feedback for Distinct values in order" }));
    expect(await screen.findByText("None coach.")).toBeTruthy();
    expect(nonSolutionCalls().at(-1)).toEqual([
      "/api/v1/coding-attempts/attempt-1/feedback",
      { method: "POST" },
    ]);

    rerender(<CodingLab challenges={challenges} jobContext={contextA} />);
    expect(screen.getByText("Coaching for:").closest("p")?.textContent).toContain("Backend Engineer");
    fireEvent.click(screen.getByRole("button", { name: "Get feedback for Distinct values in order" }));
    expect(await screen.findByText("A again.")).toBeTruthy();
    expect(nonSolutionCalls().at(-1)).toEqual([
      "/api/v1/coding-attempts/attempt-1/feedback?prepBriefId=brief-a",
      { method: "POST" },
    ]);
  });

  it("initializes latest history draft, result and feedback, and lists up to ten attempts", async () => {
    installApiMock(() => {
      throw new Error("unexpected request");
    });
    const rows = Array.from({ length: 11 }, (_, index) =>
      historyItem({
        id: `history-${index}`,
        code: index === 0 ? "latest code" : `older code ${index}`,
        status: index === 0 ? "failed" : "passed",
        passedTests: index === 0 ? 1 : 4,
        totalTests: 4,
        createdAt: `2026-12-${String(17 - index).padStart(2, "0")}T00:00:00Z`,
        feedback: index === 0 ? feedback() : null,
      }),
    );
    render(
      <CodingLab
        challenges={challenges}
        initialHistory={{ "distinct-in-order": rows }}
      />,
    );

    expect(screen.getAllByText("Easy").length).toBeGreaterThan(0);
    const editor = await screen.findByTestId("editor-coding/distinct-in-order.cs");
    expect((editor as HTMLTextAreaElement).value).toBe("latest code");
    expect(screen.getByText("Coach summary.")).toBeTruthy();
    for (const panel of screen.getAllByRole("status")) {
      expect(panel.textContent).not.toContain("latest code");
    }
    expect(screen.getByRole("heading", { name: "Attempt history", level: 3 })).toBeTruthy();
    const list = screen.getByRole("list", {
      name: "Attempt history for Distinct values in order",
    });
    const items = within(list).getAllByRole("listitem");
    expect(items).toHaveLength(10);
    expect(within(items[0]).getByText("1 of 4 tests passed.")).toBeTruthy();
    expect(within(items[0]).getByRole("button", {
      name: "Load attempt 1 for Distinct values in order",
    })).toBeTruthy();
    expect(within(items[0]).getByText((_, element) => element?.tagName === "TIME" && element.getAttribute("dateTime") === "2026-12-17T00:00:00Z")).toBeTruthy();
    expect(within(items[9]).getByRole("button", {
      name: "Load attempt 10 for Distinct values in order",
    })).toBeTruthy();
    expect(within(list).queryByRole("button", {
      name: "Load attempt 11 for Distinct values in order",
    })).toBeNull();
  });

  it("loads a history attempt restoring code, result and feedback while clearing errors", async () => {
    const { ApiError } = await import("@/lib/api/errors");
    installApiMock((url) => {
      if (url.endsWith("/feedback")) {
        throw new ApiError(403, "AI consent is required.", "CONSENT_REQUIRED");
      }
      throw new Error(`unexpected ${url}`);
    });
    const rows = [
      historyItem({
        id: "history-1",
        code: "latest code",
        status: "passed",
        passedTests: 4,
        totalTests: 4,
        feedback: null,
      }),
      historyItem({
        id: "history-2",
        code: "older code",
        status: "failed",
        passedTests: 2,
        totalTests: 4,
        createdAt: "2026-12-16T00:00:00Z",
        feedback: feedback({ summary: "Older coach." }),
      }),
    ];
    render(
      <CodingLab
        challenges={challenges}
        initialHistory={{ "distinct-in-order": rows }}
      />,
    );
    const editor = await screen.findByTestId("editor-coding/distinct-in-order.cs");
    expect((editor as HTMLTextAreaElement).value).toBe("latest code");
    expect(screen.getAllByRole("status").some((panel) => panel.textContent?.includes("All tests passed."))).toBe(true);

    fireEvent.change(editor, { target: { value: "unsaved edit" } });
    fireEvent.click(screen.getByRole("button", { name: "Get feedback for Distinct values in order" }));
    expect((await screen.findByText("AI consent is required.")).getAttribute("role")).toBe("alert");
    expect(alertWithText("AI consent is required.")).toBeTruthy();
    expect(screen.getByRole("link", { name: "Open Privacy settings" })).toBeTruthy();

    fireEvent.click(screen.getByRole("button", {
      name: "Load attempt 2 for Distinct values in order",
    }));
    expect((editor as HTMLTextAreaElement).value).toBe("older code");
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.queryByRole("link", { name: "Open Privacy settings" })).toBeNull();
    expect(screen.getAllByText("2 of 4 tests passed.").length).toBeGreaterThanOrEqual(2);
    expect(screen.getByText("Older coach.")).toBeTruthy();
  });

  it("disables Load attempt while run or feedback is in flight and prepends the finished attempt", async () => {
    let resolveAttempt: (value: CodingAttemptView) => void = () => undefined;
    const pendingRun = new Promise<CodingAttemptView>((resolve) => {
      resolveAttempt = resolve;
    });
    let resolveFeedback: (value: CodingFeedbackView) => void = () => undefined;
    const pendingFeedback = new Promise<CodingFeedbackView>((resolve) => {
      resolveFeedback = resolve;
    });
    const rows = [
      historyItem({ id: "history-1", code: "latest code", status: "passed", passedTests: 4, totalTests: 4 }),
      historyItem({
        id: "history-2",
        code: "older code",
        status: "failed",
        passedTests: 2,
        totalTests: 4,
        createdAt: "2026-12-16T00:00:00Z",
      }),
    ];
    const responses: Array<unknown | Promise<unknown>> = [pendingRun, pendingFeedback];
    installApiMock(() => {
      const next = responses.shift();
      if (!next) throw new Error("unexpected request");
      return next;
    });
    render(
      <CodingLab
        challenges={challenges}
        initialHistory={{ "distinct-in-order": rows }}
      />,
    );
    const editor = await screen.findByTestId("editor-coding/distinct-in-order.cs");
    fireEvent.change(editor, { target: { value: "new submission" } });
    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));

    const loadFirst = screen.getByRole("button", {
      name: "Load attempt 1 for Distinct values in order",
    }) as HTMLButtonElement;
    const loadSecond = screen.getByRole("button", {
      name: "Load attempt 2 for Distinct values in order",
    }) as HTMLButtonElement;
    expect(loadFirst.disabled).toBe(true);
    expect(loadSecond.disabled).toBe(true);
    fireEvent.click(loadFirst);
    expect((editor as HTMLTextAreaElement).value).toBe("new submission");

    resolveAttempt(attempt({ id: "new-attempt", status: "failed", passedTests: 0, totalTests: 4 }));
    await waitFor(() => expect(loadFirst.disabled).toBe(false));
    expect(screen.getAllByText("0 of 4 tests passed.").length).toBeGreaterThanOrEqual(1);
    const list = screen.getByRole("list", {
      name: "Attempt history for Distinct values in order",
    });
    const items = within(list).getAllByRole("listitem");
    expect(items).toHaveLength(3);
    expect(within(items[0]).getByText("0 of 4 tests passed.")).toBeTruthy();
    expect(within(items[1]).getByText("All tests passed.")).toBeTruthy();
    expect(within(items[2]).getByText("2 of 4 tests passed.")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Get feedback for Distinct values in order" }));
    expect(loadFirst.disabled).toBe(true);
    expect(loadSecond.disabled).toBe(true);
    resolveFeedback(feedback({ summary: "New feedback." }));
    expect(await screen.findByText("New feedback.")).toBeTruthy();
    expect(loadFirst.disabled).toBe(false);
    expect(within(list).getAllByRole("listitem")).toHaveLength(3);
  });

  it("closes More examples when the learner selects another challenge", () => {
    installApiMock(() => {
      throw new Error("unexpected request");
    });
    const first: CodingChallenge = {
      ...challenges[0],
      key: "first-example-challenge",
      title: "First example challenge",
    };
    const second: CodingChallenge = {
      ...challenges[0],
      key: "second-example-challenge",
      title: "Second example challenge",
    };
    render(<CodingLab challenges={[first, second]} />);

    const firstDetails = screen.getByText("More examples (1)").closest("details") as HTMLDetailsElement;
    firstDetails.open = true;

    fireEvent.change(screen.getByLabelText("Challenge"), {
      target: { value: "second-example-challenge" },
    });

    expect(screen.getByRole("heading", { name: "Second example challenge" })).toBeTruthy();
    const secondDetails = screen.getByText("More examples (1)").closest("details") as HTMLDetailsElement;
    expect(secondDetails).not.toBe(firstDetails);
    expect(secondDetails.open).toBe(false);
  });

  it("renders examples before any run and reveals hints progressively per challenge", async () => {
    installApiMock(() => {
      throw new Error("unexpected request");
    });
    const { unmount } = render(<CodingLab challenges={challenges} />);

    expect(screen.getByRole("heading", { name: "Examples", level: 3 })).toBeTruthy();
    expect(screen.getByText("Example 1")).toBeTruthy();
    const moreExamples = screen.getByText("More examples (1)");
    const disclosure = moreExamples.closest("details");
    expect(disclosure).toBeTruthy();
    expect(disclosure?.open).toBe(false);
    expect(within(disclosure as HTMLElement).getByText("Example 2")).toBeTruthy();
    expect(screen.getAllByText("Input").length).toBeGreaterThan(0);
    expect(screen.getAllByText("Output").length).toBeGreaterThan(0);
    expect(screen.getByText("Removes duplicates.")).toBeTruthy();
    expect(screen.getByText("Rejects null.")).toBeTruthy();
    expect(await screen.findByTestId("editor-coding/distinct-in-order.cs")).toBeTruthy();

    expect(screen.getByRole("heading", { name: "Hints", level: 3 })).toBeTruthy();
    const showFirst = screen.getByRole("button", { name: "Show hint 1" });
    expect(showFirst.className.split(/\s+/)).toContain("min-h-11");
    expect(showFirst.getAttribute("aria-controls")).toBe("hint-distinct-in-order-0");
    expect(showFirst.getAttribute("aria-expanded")).toBe("false");
    expect(screen.queryByText("Approach nudge")).toBeNull();
    expect(screen.queryByText("First nudge.")).toBeNull();
    expect(screen.queryByRole("button", { name: "Show hint 2" })).toBeNull();

    fireEvent.click(showFirst);
    expect(screen.getByText("Approach nudge")).toBeTruthy();
    expect(screen.getByText("First nudge.")).toBeTruthy();
    expect(screen.queryByText("High-level outline")).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Show hint 2" }));
    expect(screen.getByText("High-level outline")).toBeTruthy();
    expect(screen.getByText("Second outline.")).toBeTruthy();
    expect(screen.queryByText("Edge cases and pitfalls")).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Show hint 3" }));
    expect(screen.getByText("Edge cases and pitfalls")).toBeTruthy();
    expect(screen.getByText("Third pitfalls.")).toBeTruthy();
    expect(screen.queryByRole("button", { name: /Show hint/ })).toBeNull();

    chooseProfile("ai-engineer");
    await screen.findByTestId("editor-coding/top-k-tokens.py");
    expect(screen.getByRole("button", { name: "Show hint 1" })).toBeTruthy();
    expect(screen.queryByText("Python nudge.")).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Show hint 1" }));
    expect(screen.getByText("Python nudge.")).toBeTruthy();

    chooseProfile("dotnet-backend-engineer");
    await screen.findByTestId("editor-coding/distinct-in-order.cs");
    expect(screen.getByText("Edge cases and pitfalls")).toBeTruthy();
    expect(screen.getByText("Third pitfalls.")).toBeTruthy();
    expect(screen.queryByRole("button", { name: /Show hint/ })).toBeNull();

    unmount();
    render(<CodingLab challenges={challenges} />);
    expect(screen.getByRole("button", { name: "Show hint 1" })).toBeTruthy();
    expect(screen.queryByText("Approach nudge")).toBeNull();
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it.each([
    ["failed", "Compare your output with the examples and check edge cases, then run the tests again."],
    ["compile_error", "Fix the compile or syntax error, then run the tests again."],
    ["runtime_error", "Check the inputs that raise errors and compare with the examples, then run the tests again."],
    ["timeout", "Check for loops that may not end, then run the tests again."],
  ])("shows status guidance for %s results", async (status, guidance) => {
    installApiMock(() => attempt({ status, passedTests: 1, totalTests: 4 }));
    render(<CodingLab challenges={challenges} />);
    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));
    const paragraph = await screen.findByText(guidance);
    expect(paragraph.tagName).toBe("P");
    expect(paragraph.getAttribute("role")).toBeNull();
  });

  it("does not show failure guidance for passed results", async () => {
    installApiMock(() => attempt());
    render(<CodingLab challenges={challenges} />);
    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));
    await screen.findByText("Time complexity");
    expect(screen.queryByText(/Compare your output with the examples/)).toBeNull();
  });

  it("shows a debugging checklist under failure guidance for a failed run", async () => {
    installApiMock(() =>
      attempt({
        status: "failed",
        passedTests: 1,
        totalTests: 2,
        tests: [{ name: "hidden-ish name", passed: false, message: "expected 3 got 4" }],
      }),
    );
    render(<CodingLab challenges={challenges} />);
    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));
    expect(
      await screen.findByRole("heading", { name: "Debugging checklist" }),
    ).toBeTruthy();
    const list = screen.getByRole("list", { name: "Debugging checklist" });
    expect(within(list).getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "Compare your output with each visible example.",
      "Test edge cases: empty input, one item, duplicates and the largest values.",
      "Check the return type and output format.",
    ]);
    expect(within(list).queryByText(/hidden-ish name|expected 3 got 4/)).toBeNull();
    expect(
      screen.getByText(
        "Compare your output with the examples and check edge cases, then run the tests again.",
      ),
    ).toBeTruthy();
  });

  describe("after a failed run with examples", () => {
    const input = "Solution.DistinctInOrder(new[] { 1, 1 })";

    async function runWith(examples: CodingAttemptView["examples"]) {
      installApiMock(() => attempt({ status: "failed", passedTests: 1, totalTests: 2, examples }));
      render(<CodingLab challenges={challenges} />);
      fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));
      await screen.findByRole("heading", { name: "Debugging checklist" });
    }

    it("compares each failed example with the learner's result (R7)", async () => {
      await runWith([
        { input, expected: "[1]", actual: "[1,1]", passed: false },
        { input: "passing input", expected: "[2]", actual: "[2]", passed: true },
      ]);
      const section = screen.getByRole("region", { name: "Compare with the examples" });
      expect(within(section).getByText("1 of 2 examples pass.")).toBeTruthy();
      const items = within(section).getAllByRole("listitem");
      expect(items).toHaveLength(1);
      expect(items[0]!.textContent).toBe(`Input${input}Expected[1]Your result[1,1]`);
      expect(screen.getByText(/^Compare your output with the examples and check/)).toBeTruthy();
      expect(screen.getByText("Compare your output with each visible example.")).toBeTruthy();
    });

    it("sends the learner to the edge cases when all examples pass (R8)", async () => {
      await runWith([{ input, expected: "[1]", actual: "[1]", passed: true }]);
      expect(
        screen.getByText(
          "All the examples pass, so the problem is in a case they do not show. Read the failed test names, then check the rules and edge cases again.",
        ),
      ).toBeTruthy();
      expect(screen.queryByText(/Compare your output/)).toBeNull();
      expect(screen.queryByText("Compare with the examples")).toBeNull();
    });

    it("keeps the guidance of today without examples (R9)", async () => {
      await runWith([]);
      expect(screen.queryByText("Compare with the examples")).toBeNull();
      expect(screen.getByText(/^Compare your output with the examples and check/)).toBeTruthy();
    });
  });

  it("shows the brief in groups with inline code (R10, R11)", () => {
    render(
      <CodingLab
        challenges={[
          {
            ...challenges[0]!,
            description:
              "Implement Solution.DistinctInOrder(int[] values): return the values once. Keep the order. Null must throw ArgumentNullException.",
          },
        ]}
      />,
    );
    for (const name of ["Task", "Rules", "Errors and edge cases"]) {
      expect(screen.getByRole("heading", { name, level: 3 })).toBeTruthy();
    }
    expect(screen.getByText("Solution.DistinctInOrder(int[] values)").tagName).toBe("CODE");
    expect(screen.getByText("ArgumentNullException").tagName).toBe("CODE");
  });

  it("folds the selects away below xl and opens them when no challenge matches (R12)", () => {
    render(<CodingLab challenges={challenges} />);
    const toggle = screen.getByRole("button", { name: "Change challenge" });
    const selects = document.getElementById(toggle.getAttribute("aria-controls")!)!;
    const expectOpen = (open: boolean) => {
      expect(toggle.getAttribute("aria-expanded")).toBe(String(open));
      expect(selects.classList.contains("hidden")).toBe(!open);
    };
    expectOpen(false);
    expect(selects.contains(screen.getByLabelText("Challenge"))).toBe(true);

    chooseProfile("engineering-manager");
    expectOpen(true);

    // The next choice finds a challenge: the select in use must not fold away.
    const profile = screen.getByLabelText("Career Profile");
    profile.focus();
    chooseProfile("ai-engineer");
    expectOpen(true);
    expect(document.activeElement).toBe(profile);

    fireEvent.click(toggle);
    expectOpen(false);
    fireEvent.click(toggle);
    expectOpen(true);
  });

  it("lets the learner close the selects that opened by themselves (R12)", () => {
    render(<CodingLab challenges={challenges} />);
    chooseProfile("engineering-manager");
    const toggle = screen.getByRole("button", { name: "Change challenge" });
    fireEvent.click(toggle);
    expect(toggle.getAttribute("aria-expanded")).toBe("false");
  });

  it("opens the selects at the start when the profile has no challenge (R12)", () => {
    render(<CodingLab challenges={challenges} defaultProfileKey="engineering-manager" />);
    const toggle = screen.getByRole("button", { name: "Change challenge" });
    expect(toggle.getAttribute("aria-expanded")).toBe("true");
  });

  it("shows the selects from xl with CSS only, so the page does not move after load (R12)", () => {
    render(<CodingLab challenges={challenges} />);
    const toggle = screen.getByRole("button", { name: "Change challenge" });
    expect(toggle.classList.contains("xl:hidden")).toBe(true);
    const selects = document.getElementById(toggle.getAttribute("aria-controls")!)!;
    expect(selects.classList.contains("xl:block")).toBe(true);
  });

  it("does not show a debugging checklist for a passed run", async () => {
    installApiMock(() => attempt());
    render(<CodingLab challenges={challenges} />);
    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));
    await screen.findByText("Time complexity");
    expect(screen.queryByRole("heading", { name: "Debugging checklist" })).toBeNull();
  });

  it("locks the reference solution before any attempt and reveals only after confirmation", async () => {
    installApiMock(() => {
      throw new Error("unexpected request");
    });
    render(<CodingLab challenges={challenges} />);
    expect(screen.getByRole("heading", { name: "Reference solution", level: 3 })).toBeTruthy();
    expect(screen.getByText("Change the starter code and run the tests to unlock the reference solution.")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Reveal reference solution" })).toBeNull();
    expect(apiFetchMock).not.toHaveBeenCalled();
    cleanup();

    installApiMock(() => {
      throw new Error("unexpected request");
    });
    render(
      <CodingLab
        challenges={challenges}
        initialHistory={{
          "distinct-in-order": [historyItem({ status: "failed", passedTests: 1, totalTests: 4 })],
        }}
      />,
    );
    expect(screen.queryByText("Run tests at least once to unlock the reference solution.")).toBeNull();
    const reveal = screen.getByRole("button", { name: "Reveal reference solution" });
    expect(reveal.className.split(/\s+/)).toContain("min-h-11");
    expect(reveal.getAttribute("aria-expanded")).toBe("false");
    expect(reveal.getAttribute("aria-controls")).toBe("solution-confirm-distinct-in-order");
    expect(apiFetchMock).not.toHaveBeenCalled();

    fireEvent.click(reveal);
    expect(reveal.getAttribute("aria-expanded")).toBe("true");
    expect(
      screen.getByText(
        "This shows one working answer. Try the hints first: working it out yourself helps you remember it.",
      ),
    ).toBeTruthy();
    expect(apiFetchMock).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));
    expect(
      screen.queryByText(
        "This shows one working answer. Try the hints first: working it out yourself helps you remember it.",
      ),
    ).toBeNull();
    expect(apiFetchMock).not.toHaveBeenCalled();

    fireEvent.click(reveal);
    await settle();
    fireEvent.click(screen.getByRole("button", { name: "Reveal solution" }));
    expect(await screen.findByText("Time complexity")).toBeTruthy();
    expect(screen.getByText("Space complexity")).toBeTruthy();
    expect(screen.getByText("O(n) time")).toBeTruthy();
    expect(screen.getByText("O(n) space")).toBeTruthy();
    expect(screen.getByText("Reference explanation for distinct-in-order.")).toBeTruthy();
    const codeRegion = screen.getByRole("region", { name: "Reference solution code" });
    expect(codeRegion.tagName).toBe("PRE");
    expect(codeRegion.getAttribute("tabindex")).toBe("0");
    expect(codeRegion.textContent).toBe("reference code for distinct-in-order");
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/coding-challenges/distinct-in-order/solution",
    );
    expect(screen.queryByRole("button", { name: "Reveal reference solution" })).toBeNull();
  });

  it("keeps the solution locked after runs of the unchanged starter code until the learner is stuck after the hints", async () => {
    installApiMock(() => {
      throw new Error("unexpected request");
    });
    const challenge = challenges.find((item) => item.key === "distinct-in-order")!;
    render(
      <CodingLab
        challenges={challenges}
        initialHistory={{
          "distinct-in-order": [
            historyItem({ status: "failed", code: `  ${challenge.starterCode}\n` }),
          ],
        }}
      />,
    );
    expect(
      screen.getByText(/Change the starter code and run the tests to unlock the reference solution\./),
    ).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Reveal reference solution" })).toBeNull();
    expect(screen.queryByRole("button", { name: /I'm stuck/ })).toBeNull();
    expect(screen.getByText("Still stuck? Work through the hints first.")).toBeTruthy();

    for (let index = 0; index < challenge.hints.length; index += 1) {
      fireEvent.click(screen.getByRole("button", { name: `Show hint ${index + 1}` }));
    }
    const stuck = screen.getByRole("button", { name: "I'm stuck, show the reference solution" });
    expect(stuck.getAttribute("aria-expanded")).toBe("false");
    fireEvent.click(stuck);
    expect(stuck.getAttribute("aria-expanded")).toBe("true");
    // After every hint the confirm says the idea once and doesn't send the learner back to the hints.
    expect(screen.getByText("This shows one working answer.")).toBeTruthy();
    expect(screen.queryByText(/Try the hints first/)).toBeNull();
    expect(apiFetchMock).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));
    expect(screen.queryByText("This shows one working answer.")).toBeNull();
    expect(screen.getByRole("button", { name: "I'm stuck, show the reference solution" })).toBe(stuck);
  });

  it("offers the reference solution after a run of changed code", async () => {
    installApiMock(() => {
      throw new Error("unexpected request");
    });
    render(
      <CodingLab
        challenges={challenges}
        initialHistory={{
          "distinct-in-order": [historyItem({ status: "failed", code: "my own attempt" })],
        }}
      />,
    );
    expect(screen.getByRole("button", { name: "Reveal reference solution" })).toBeTruthy();
    expect(screen.queryByRole("button", { name: /I'm stuck/ })).toBeNull();
  });

  it("offers a skip link past the editor to Run tests and explains how to leave the editor", async () => {
    installApiMock(() => attempt());
    render(<CodingLab challenges={challenges} />);
    const skip = screen.getByRole("link", { name: "Skip to Run tests" });
    const run = screen.getByRole("button", { name: "Run tests for Distinct values in order" });
    const editor = await screen.findByTestId("editor-coding/distinct-in-order.cs");
    expect(skip.compareDocumentPosition(editor) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(screen.getByText(/To leave the editor, press Ctrl\+M/)).toBeTruthy();
    fireEvent.click(skip);
    expect(document.activeElement).toBe(run);
  });

  it("auto-loads the reference solution after a passing run and from passed initial history", async () => {
    installApiMock(() => attempt());
    render(<CodingLab challenges={challenges} />);
    expect(screen.queryByText("Time complexity")).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));
    expect(await screen.findByRole("region", { name: "Reference solution code" })).toBeTruthy();
    expect(screen.getByText("Time complexity")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/coding-challenges/distinct-in-order/solution",
    );
    cleanup();

    installApiMock(() => {
      throw new Error("unexpected request");
    });
    render(
      <CodingLab
        challenges={challenges}
        initialHistory={{ "distinct-in-order": [historyItem({ status: "passed" })] }}
      />,
    );
    expect(await screen.findByRole("region", { name: "Reference solution code" })).toBeTruthy();
    expect(screen.getByText("Time complexity")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Reveal reference solution" })).toBeNull();
  });

  it("reveals the reference solution in limited mode without AI calls", async () => {
    const fetchPaths: string[] = [];
    apiFetchMock.mockImplementation(((url: string) => {
      fetchPaths.push(url);
      if (isSolutionCall(url)) {
        const key = url.split("/")[4];
        return Promise.resolve(solutionView(key));
      }
      return Promise.reject(new Error(`unexpected ${url}`));
    }) as typeof apiFetch);
    render(
      <AiAccessProvider initialAiAccess={limitedAccess} initialAiConsentState="current">
        <CodingLab
          challenges={challenges}
          initialHistory={{ "distinct-in-order": [historyItem({ status: "failed" })] }}
        />
      </AiAccessProvider>,
    );
    fireEvent.click(screen.getByRole("button", { name: "Reveal reference solution" }));
    await settle();
    fireEvent.click(screen.getByRole("button", { name: "Reveal solution" }));
    expect(await screen.findByText("Time complexity")).toBeTruthy();
    expect(fetchPaths).toEqual(["/api/v1/coding-challenges/distinct-in-order/solution"]);
  });

  it("shows loading, error, retry and maps a locked 403 response", async () => {
    let resolveSolution: (value: CodingSolutionView) => void = () => undefined;
    const pendingSolution = new Promise<CodingSolutionView>((resolve) => {
      resolveSolution = resolve;
    });
    installApiMock(
      () => {
        throw new Error("unexpected request");
      },
      () => pendingSolution,
    );
    render(
      <CodingLab
        challenges={challenges}
        initialHistory={{ "distinct-in-order": [historyItem({ status: "passed" })] }}
      />,
    );
    const loading = await screen.findByText("Loading reference solution.");
    expect(loading.getAttribute("role")).toBe("status");
    resolveSolution(solutionView("distinct-in-order"));
    expect(await screen.findByText("Time complexity")).toBeTruthy();
    cleanup();

    let solutionAttempts = 0;
    installApiMock(
      () => {
        throw new Error("unexpected request");
      },
      () => {
        solutionAttempts += 1;
        if (solutionAttempts === 1) {
          return Promise.reject(new Error("offline"));
        }
        return solutionView("distinct-in-order");
      },
    );
    render(
      <CodingLab
        challenges={challenges}
        initialHistory={{ "distinct-in-order": [historyItem({ status: "passed" })] }}
      />,
    );
    const errorText = await screen.findByText("Couldn't load the reference solution. Try again.");
    expect(errorText.getAttribute("role")).toBe("alert");
    const retry = screen.getByRole("button", { name: "Retry" });
    expect(retry.className.split(/\s+/)).toContain("min-h-11");
    fireEvent.click(retry);
    expect(await screen.findByText("Time complexity")).toBeTruthy();
    cleanup();

    installApiMock(
      () => {
        throw new Error("unexpected request");
      },
      () =>
        Promise.reject(
          new ApiError(
            403,
            "Run tests on this challenge at least once to unlock the reference solution.",
            "CODING_SOLUTION_LOCKED",
          ),
        ),
    );
    render(
      <CodingLab
        challenges={challenges}
        initialHistory={{
          "distinct-in-order": [historyItem({ status: "failed", passedTests: 1, totalTests: 4 })],
        }}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Reveal reference solution" }));
    await settle();
    fireEvent.click(screen.getByRole("button", { name: "Reveal solution" }));
    expect(
      await screen.findByText("Run tests at least once to unlock the reference solution."),
    ).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.queryByRole("button", { name: "Reveal reference solution" })).toBeNull();
  });

  it("offers reveal after a failed history load and keeps the locked state after a 403", async () => {
    let solutionCalls = 0;
    installApiMock(
      () => attempt(),
      () => {
        solutionCalls += 1;
        return Promise.reject(
          new ApiError(
            403,
            "Run tests on this challenge at least once to unlock the reference solution.",
            "CODING_SOLUTION_LOCKED",
          ),
        );
      },
    );
    render(<CodingLab challenges={challenges} historyLoadFailedKeys={["distinct-in-order"]} />);
    expect(screen.queryByText("Run tests at least once to unlock the reference solution.")).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Reveal reference solution" }));
    await settle();
    fireEvent.click(screen.getByRole("button", { name: "Reveal solution" }));
    expect(
      await screen.findByText("Run tests at least once to unlock the reference solution."),
    ).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.queryByRole("button", { name: "Reveal reference solution" })).toBeNull();
    expect(solutionCalls).toBe(1);

    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));
    await waitFor(() =>
      expect(screen.getAllByText("All tests passed.").length).toBeGreaterThan(0),
    );
    expect(screen.getByText("Run tests at least once to unlock the reference solution.")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Reveal reference solution" })).toBeNull();
    expect(screen.queryByText("Time complexity")).toBeNull();
    expect(solutionCalls).toBe(1);
  });

  it("reveals the reference solution after a failed history load without a server lock", async () => {
    installApiMock(() => {
      throw new Error("unexpected request");
    });
    render(<CodingLab challenges={challenges} historyLoadFailedKeys={["distinct-in-order"]} />);
    fireEvent.click(screen.getByRole("button", { name: "Reveal reference solution" }));
    await settle();
    fireEvent.click(screen.getByRole("button", { name: "Reveal solution" }));
    expect(await screen.findByText("Time complexity")).toBeTruthy();
  });

  it("ignores a stale solution response after switching challenges", async () => {
    let resolveSolution: (value: CodingSolutionView) => void = () => undefined;
    const pending = new Promise<CodingSolutionView>((resolve) => {
      resolveSolution = resolve;
    });
    let solutionCalls = 0;
    installApiMock(
      () => {
        throw new Error("unexpected request");
      },
      () => {
        solutionCalls += 1;
        return pending;
      },
    );
    render(
      <CodingLab
        challenges={challenges}
        initialHistory={{ "distinct-in-order": [historyItem({ status: "passed" })] }}
      />,
    );
    await waitFor(() => expect(solutionCalls).toBe(1));
    chooseProfile("ai-engineer");
    await screen.findByTestId("editor-coding/top-k-tokens.py");
    expect(screen.getByText("Change the starter code and run the tests to unlock the reference solution.")).toBeTruthy();
    expect(solutionCalls).toBe(1);

    await act(async () => {
      resolveSolution(solutionView("distinct-in-order"));
      await Promise.resolve();
    });

    expect(screen.getByText("Change the starter code and run the tests to unlock the reference solution.")).toBeTruthy();
    expect(screen.queryByText("Time complexity")).toBeNull();
    expect(solutionCalls).toBe(1);

    chooseProfile("dotnet-backend-engineer");
    await screen.findByTestId("editor-coding/distinct-in-order.cs");
    await waitFor(() => expect(solutionCalls).toBe(2));
    expect(await screen.findByText("Time complexity")).toBeTruthy();
  });

  describe("Compare with reference", () => {
    it("does not show a Compare with reference button before an attempt", async () => {
      render(<CodingLab challenges={challenges} />);
      expect(await screen.findByTestId("editor-coding/distinct-in-order.cs")).toBeTruthy();
      expect(screen.queryByRole("button", { name: "Compare with reference" })).toBeNull();
    });

    it("does not show a Compare with reference button when the server locks the solution", async () => {
      installApiMock(
        () => {
          throw new Error("unexpected request");
        },
        () =>
          Promise.reject(
            new ApiError(
              403,
              "Run tests on this challenge at least once to unlock the reference solution.",
              "CODING_SOLUTION_LOCKED",
            ),
          ),
      );
      render(
        <CodingLab
          challenges={challenges}
          initialHistory={{
            "distinct-in-order": [historyItem({ status: "failed", passedTests: 1, totalTests: 4 })],
          }}
        />,
      );
      fireEvent.click(screen.getByRole("button", { name: "Reveal reference solution" }));
      await settle();
      fireEvent.click(screen.getByRole("button", { name: "Reveal solution" }));
      expect(
        await screen.findByText("Run tests at least once to unlock the reference solution."),
      ).toBeTruthy();
      expect(screen.queryByRole("button", { name: "Compare with reference" })).toBeNull();
    });

    it("does not show a Compare with reference button before the solution loads", async () => {
      installApiMock(
        () => {
          throw new Error("unexpected request");
        },
        () => new Promise(() => {}),
      );
      render(
        <CodingLab
          challenges={challenges}
          initialHistory={{ "distinct-in-order": [historyItem({ status: "passed" })] }}
        />,
      );
      expect(await screen.findByText("Loading reference solution.")).toBeTruthy();
      expect(screen.queryByRole("button", { name: "Compare with reference" })).toBeNull();
    });

    it("does not show a Compare with reference button when the latest attempt code is blank", async () => {
      installApiMock(() => {
        throw new Error("unexpected request");
      });
      render(
        <CodingLab
          challenges={challenges}
          initialHistory={{
            "distinct-in-order": [historyItem({ status: "passed", code: "  " })],
          }}
        />,
      );
      await screen.findByRole("region", { name: "Reference solution code" });
      expect(screen.queryByRole("button", { name: "Compare with reference" })).toBeNull();
    });

    it("toggles the comparison region with aria-expanded and aria-controls", async () => {
      installApiMock(() => {
        throw new Error("unexpected request");
      });
      render(
        <CodingLab
          challenges={challenges}
          initialHistory={{ "distinct-in-order": [historyItem({ status: "passed" })] }}
        />,
      );
      await screen.findByRole("region", { name: "Reference solution code" });
      const button = screen.getByRole("button", { name: "Compare with reference" });
      expect(button.getAttribute("aria-expanded")).toBe("false");
      expect(button.getAttribute("aria-controls")).toBe("code-compare-distinct-in-order");
      expect(
        screen.queryByRole("region", { name: "Your latest attempt compared with the reference solution" }),
      ).toBeNull();

      fireEvent.click(button);
      expect(button.getAttribute("aria-expanded")).toBe("true");
      expect(
        screen.getByRole("region", { name: "Your latest attempt compared with the reference solution" }),
      ).toBeTruthy();

      fireEvent.click(button);
      expect(button.getAttribute("aria-expanded")).toBe("false");
      expect(
        screen.queryByRole("region", { name: "Your latest attempt compared with the reference solution" }),
      ).toBeNull();
    });

    it("renders the diff summary, markers and screen-reader labels", async () => {
      installApiMock(
        () => attempt(),
        (key) => ({ ...solutionView(key), referenceSolution: "a\nb" }),
      );
      render(
        <CodingLab
          challenges={challenges}
          initialHistory={{
            "distinct-in-order": [historyItem({ status: "passed", code: "a\nc" })],
          }}
        />,
      );
      await screen.findByRole("region", { name: "Reference solution code" });
      fireEvent.click(screen.getByRole("button", { name: "Compare with reference" }));

      expect(
        screen.getByText(
          "Lines only in the reference: 1. Lines only in your attempt: 1. Lines the same: 1.",
        ),
      ).toBeTruthy();
      const comparison = screen.getByRole("region", { name: "Code comparison" });
      expect(comparison.tabIndex).toBe(0);
      expect(comparison.className.split(/\s+/)).toContain("overflow-x-auto");
      expect(screen.getByText("Only in the reference:")).toBeTruthy();
      expect(screen.getByText("Only in your attempt:")).toBeTruthy();
      const plus = within(comparison).getByText("+");
      const minus = within(comparison).getByText("-");
      expect(plus.getAttribute("aria-hidden")).toBe("true");
      expect(minus.getAttribute("aria-hidden")).toBe("true");
    });

    it("shows the fallback message when the code is too long to compare", async () => {
      const longCode = Array.from({ length: 401 }, (_, index) => `line ${index}`).join("\n");
      installApiMock(() => {
        throw new Error("unexpected request");
      });
      render(
        <CodingLab
          challenges={challenges}
          initialHistory={{
            "distinct-in-order": [historyItem({ status: "passed", code: longCode })],
          }}
        />,
      );
      await screen.findByRole("region", { name: "Reference solution code" });
      fireEvent.click(screen.getByRole("button", { name: "Compare with reference" }));

      expect(screen.getByText("This code is too long or empty to compare here.")).toBeTruthy();
      expect(screen.queryByRole("region", { name: "Code comparison" })).toBeNull();
      expect(screen.queryByText(/Lines only in the reference/)).toBeNull();
    });

    it("does not make an API call when the comparison is toggled", async () => {
      installApiMock(() => {
        throw new Error("unexpected request");
      });
      render(
        <CodingLab
          challenges={challenges}
          initialHistory={{ "distinct-in-order": [historyItem({ status: "passed" })] }}
        />,
      );
      await screen.findByRole("region", { name: "Reference solution code" });
      const callCount = apiFetchMock.mock.calls.length;
      const button = screen.getByRole("button", { name: "Compare with reference" });
      fireEvent.click(button);
      fireEvent.click(button);
      expect(apiFetchMock.mock.calls.length).toBe(callCount);
    });

    it("keeps comparison open state per challenge", async () => {
      installApiMock(() => {
        throw new Error("unexpected request");
      });
      render(
        <CodingLab
          challenges={challenges}
          initialHistory={{
            "distinct-in-order": [historyItem({ status: "passed" })],
            "top-k-tokens": [
              historyItem({ id: "attempt-b", challengeKey: "top-k-tokens", status: "passed" }),
            ],
          }}
        />,
      );
      await screen.findByRole("region", { name: "Reference solution code" });
      fireEvent.click(screen.getByRole("button", { name: "Compare with reference" }));
      expect(
        screen.getByRole("region", { name: "Your latest attempt compared with the reference solution" }),
      ).toBeTruthy();

      chooseProfile("ai-engineer");
      await screen.findByTestId("editor-coding/top-k-tokens.py");
      const pythonButton = await screen.findByRole("button", { name: "Compare with reference" });
      expect(pythonButton.getAttribute("aria-expanded")).toBe("false");
      expect(screen.queryByRole("region", { name: "Your latest attempt compared with the reference solution" })).toBeNull();

      chooseProfile("dotnet-backend-engineer");
      await screen.findByTestId("editor-coding/distinct-in-order.cs");
      const csharpButton = screen.getByRole("button", { name: "Compare with reference" });
      expect(csharpButton.getAttribute("aria-expanded")).toBe("true");
      expect(
        screen.getByRole("region", { name: "Your latest attempt compared with the reference solution" }),
      ).toBeTruthy();
    });

    it("recomputes the diff after a new run while open", async () => {
      installApiMock((url) => {
        if (url === "/api/v1/coding-attempts") {
          return attempt({ id: "fresh-1" });
        }
        throw new Error(`unexpected ${url}`);
      });
      render(
        <CodingLab
          challenges={challenges}
          initialHistory={{ "distinct-in-order": [historyItem({ status: "passed" })] }}
        />,
      );
      await screen.findByRole("region", { name: "Reference solution code" });
      fireEvent.click(screen.getByRole("button", { name: "Compare with reference" }));
      expect(
        screen.getByText(
          "Lines only in the reference: 1. Lines only in your attempt: 1. Lines the same: 0.",
        ),
      ).toBeTruthy();

      const editor = (await screen.findByTestId(
        "editor-coding/distinct-in-order.cs",
      )) as HTMLTextAreaElement;
      fireEvent.change(editor, { target: { value: "reference code for distinct-in-order" } });
      fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));

      expect(
        await screen.findByText(
          "Lines only in the reference: 0. Lines only in your attempt: 0. Lines the same: 1.",
        ),
      ).toBeTruthy();
      expect(
        screen.getByRole("button", { name: "Compare with reference" }).getAttribute("aria-expanded"),
      ).toBe("true");
    });
  });

  it("highlights the focused challenge and falls back to starter code without history", async () => {
    const { container, rerender } = render(
      <CodingLab challenges={challenges} focusChallengeKey="top-k-tokens" />,
    );

    const editor = await screen.findByTestId("editor-coding/top-k-tokens.py");
    expect((editor as HTMLTextAreaElement).value).toContain("top_k_tokens");
    expect(container.querySelector("#challenge-top-k-tokens")?.className).toContain("ring-2");
    expect(container.querySelector("#challenge-top-k-tokens")?.className).toContain("ring-focus-ring");
    expect(container.querySelector("#challenge-distinct-in-order")).toBeNull();
    expect(screen.queryByRole("heading", { name: "Attempt history" })).toBeNull();
    expect(screen.queryByRole("button", { name: /Get feedback/ })).toBeNull();
    expect(screen.queryByText("All tests passed.")).toBeNull();

    rerender(<CodingLab challenges={challenges} focusChallengeKey="unknown" />);
    expect(container.querySelector(".ring-focus-ring")).toBeNull();
  });

  it("maps history rows to attempt views without code", () => {
    const row = historyItem({
      id: "history-1",
      code: "secret history code",
      status: "failed",
      passedTests: 2,
      totalTests: 4,
      feedback: feedback({ summary: "Mapped coach." }),
    });
    const mapped = toAttemptView(row);

    expect("code" in mapped).toBe(false);
    expect(mapped.id).toBe("history-1");
    expect(mapped.status).toBe("failed");
    expect(mapped.passedTests).toBe(2);
    expect(mapped.feedback?.summary).toBe("Mapped coach.");
  });

  it("applyFeedback ignores stale attempt ids", () => {
    const current = { "distinct-in-order": attempt({ id: "attempt-1" }) };
    const unchanged = applyFeedback(current, "distinct-in-order", "attempt-2", feedback());
    expect(unchanged).toBe(current);
    const updated = applyFeedback(current, "distinct-in-order", "attempt-1", feedback());
    expect(updated["distinct-in-order"].feedback?.summary).toBe("Coach summary.");
  });

  it("puts Career Profile, Challenge, Language and Difficulty in one labelled toolbar", () => {
    render(<CodingLab challenges={challenges} />);

    const toolbar = screen.getByRole("group", { name: "Coding Lab controls" });
    for (const label of ["Career Profile", "Challenge", "Language", "Difficulty"]) {
      expect(within(toolbar).getByLabelText(label)).toBeTruthy();
      expect(within(toolbar).getByRole("combobox", { name: label })).toBeTruthy();
    }
    expect(within(toolbar).getAllByRole("combobox")).toHaveLength(4);
    // Filters come first, then the Challenge they narrow, on its own full-width row below 2xl
    // so long titles are not cut off at tablet widths.
    expect(
      within(toolbar)
        .getAllByRole("combobox")
        .map((select) => select.getAttribute("aria-label")),
    ).toEqual(["Career Profile", "Language", "Difficulty", "Challenge"]);
    const challengeField = within(toolbar).getByRole("combobox", { name: "Challenge" }).closest("label")!;
    expect(challengeField.className.split(/\s+/)).toEqual(
      expect.arrayContaining(["col-span-2", "sm:col-span-3", "2xl:col-span-1"]),
    );
  });

  it("puts the problem in the left column and the editor, Run tests and results in the right column", async () => {
    installApiMock(() => attempt());
    render(<CodingLab challenges={challenges} />);

    const editor = await screen.findByTestId("editor-coding/distinct-in-order.cs");
    const card = editor.closest("[data-slot='card']") as HTMLElement;
    expect(card).toBeTruthy();
    expect(card.id).toBe("challenge-distinct-in-order");
    const content = card.querySelector("[data-slot='card-content']") as HTMLElement;
    expect(content.className).toContain("xl:grid-cols-2");
    const left = content.children[0] as HTMLElement;
    const right = content.children[1] as HTMLElement;

    const title = within(left).getByRole("heading", {
      name: "Distinct values in order",
      level: 2,
    });
    const examples = within(left).getByRole("heading", { name: "Examples", level: 3 });
    const hints = within(left).getByRole("heading", { name: "Hints", level: 3 });
    expect(left.contains(screen.getByText("Implement DistinctInOrder."))).toBe(true);
    expect(left.contains(examples)).toBe(true);
    expect(left.contains(hints)).toBe(true);

    const run = within(right).getByRole("button", {
      name: "Run tests for Distinct values in order",
    });
    expect(right.contains(editor)).toBe(true);
    expect(title.compareDocumentPosition(examples) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(examples.compareDocumentPosition(hints) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(hints.compareDocumentPosition(editor) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(editor.compareDocumentPosition(run) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();

    fireEvent.click(run);
    await waitFor(() => {
      expect(
        screen
          .getAllByRole("status")
          .some((panel) => panel.textContent?.includes("All tests passed.")),
      ).toBe(true);
    });
    const resultPanel = screen
      .getAllByRole("status")
      .find((panel) => panel.textContent?.includes("All tests passed.")) as HTMLElement;
    expect(right.contains(resultPanel)).toBe(true);
    expect(run.compareDocumentPosition(resultPanel) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("keeps a short editor and the whole Run tests button near the top in limited mode", async () => {
    installApiMock(() => {
      throw new Error("unexpected request");
    });
    render(
      <AiAccessProvider initialAiAccess={limitedAccess} initialAiConsentState="current">
        <CodingLab challenges={challenges} />
      </AiAccessProvider>,
    );

    expect(screen.getByRole("group", { name: "Coding Lab controls" })).toBeTruthy();
    const notice = document.querySelector("[data-feature='coding']") as HTMLElement;
    expect(notice).toBeTruthy();
    const editor = await screen.findByTestId("editor-coding/distinct-in-order.cs");
    expect(editor.getAttribute("data-height")).toBe("18rem");
    const card = editor.closest("[data-slot='card']") as HTMLElement;
    expect(card).toBeTruthy();
    expect(
      card.compareDocumentPosition(notice) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Run tests for Distinct values in order" }),
    ).toBeTruthy();
  });

  it("keeps the first example open and puts the other examples in one closed disclosure", () => {
    const multiExample: CodingChallenge = {
      ...hardChallenge,
      examples: [
        { input: "one", output: "1", explanation: "First case." },
        { input: "two", output: "2", explanation: "Second case." },
        { input: "three", output: "3", explanation: "Third case." },
      ],
    };
    render(<CodingLab challenges={[multiExample]} />);

    expect(screen.getByText("Example 1").closest("details")).toBeNull();
    const summary = screen.getByText("More examples (2)");
    const details = summary.closest("details") as HTMLDetailsElement;
    expect(details).toBeTruthy();
    expect(details.open).toBe(false);
    expect(details.className).toContain("group/section");
    expect(summary.querySelector("svg")?.getAttribute("class")).toContain(
      "group-open/section:rotate-90",
    );
    expect(within(details).getByText("Example 2")).toBeTruthy();
    expect(within(details).getByText("Example 3")).toBeTruthy();
  });
});

describe("CodingLab Signal Points", () => {
  const seen = "Points are not available for this challenge because you have already seen its reference solution.";

  async function runAndShow(signalPoints: CodingAttemptView["signalPoints"]) {
    installApiMock(() => attempt({ signalPoints }));
    render(<CodingLab challenges={challenges} />);
    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));
    await screen.findByRole("list", { name: "Test results" });
  }

  it("shows the points that a pass earned and the new tier", async () => {
    await runAndShow({ earned: 10, newTier: "Silver" });

    expect(screen.getByText("+10 Signal Points")).toBeTruthy();
    expect(screen.getByText("You reached Silver on .NET Backend Engineer.")).toBeTruthy();
  });

  it("says why a pass after the reference solution earns nothing", async () => {
    await runAndShow({ earned: 0, reason: "solution_opened" });

    expect(screen.getByText(seen)).toBeTruthy();
    expect(screen.queryByText(/Signal Points/)).toBeNull();
  });

  it.each([[null], [{ earned: 0, reason: "already_earned" as const }]])(
    "shows no note for %o",
    async (signalPoints) => {
      await runAndShow(signalPoints);

      expect(screen.queryByText(/Signal Points|Points are not available|You reached/)).toBeNull();
    },
  );

  it("warns that opening the solution ends the points of the challenge", () => {
    installApiMock(() => null);
    render(
      <CodingLab
        challenges={challenges}
        initialHistory={{ "distinct-in-order": [historyItem({ status: "failed" })] }}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Reveal reference solution" }));

    expect(
      screen.getByText("Opening the solution means this challenge can no longer earn Signal Points."),
    ).toBeTruthy();
  });
});

describe("CodingLab next challenge", () => {
  const second: CodingChallenge = {
    ...challenges[0],
    key: "chunk-by-size",
    title: "Chunk by size",
    difficulty: "medium",
  };

  function renderWith(status: "passed" | "failed", key = "distinct-in-order") {
    installApiMock(() => null);
    render(
      <CodingLab
        challenges={[...challenges, second]}
        initialHistory={{ [key]: [historyItem({ challengeKey: key, status })] }}
        focusChallengeKey={key}
      />,
    );
  }

  it("opens and focuses the next challenge of the same profile after a pass", () => {
    renderWith("passed");

    fireEvent.click(screen.getByRole("button", { name: "Next challenge" }));

    expect((screen.getByLabelText("Challenge") as HTMLSelectElement).value).toBe("chunk-by-size");
    expect(document.activeElement).toBe(
      screen.getByRole("heading", { level: 2, name: "Chunk by size" }),
    );
  });

  it("only offers to skip after a failing run", () => {
    renderWith("failed");

    expect(screen.queryByRole("button", { name: "Next challenge" })).toBeNull();
    expect(screen.getByRole("button", { name: "Skip to next challenge" })).toBeTruthy();
  });

  it("says when the last challenge is passed", () => {
    renderWith("passed", "chunk-by-size");

    expect(screen.queryByRole("button", { name: /next challenge/i })).toBeNull();
    expect(screen.getByText(/That was the last challenge for \.NET Backend Engineer/)).toBeTruthy();
  });

  it("names the filters when they hide the rest of the profile", () => {
    renderWith("passed");

    fireEvent.change(screen.getByLabelText("Difficulty"), { target: { value: "easy" } });

    expect(screen.queryByRole("button", { name: "Next challenge" })).toBeNull();
    expect(screen.getByText(/last challenge matching these filters/)).toBeTruthy();
  });
});

describe("CodingLab unsaved code", () => {
  const editorId = "editor-coding/distinct-in-order.cs";
  const starter = challenges[0].starterCode;
  const type = (value: string) =>
    fireEvent.change(screen.getByTestId(editorId), { target: { value } });
  const runTests = () =>
    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));

  it("warns for edited code on any challenge until it matches the starter again", async () => {
    const { unmount } = render(<CodingLab challenges={challenges} />);
    await screen.findByTestId(editorId);
    expect(hasUnsavedChanges()).toBe(false);

    type("my csharp");
    expect(hasUnsavedChanges()).toBe(true);
    const unload = new Event("beforeunload", { cancelable: true });
    window.dispatchEvent(unload);
    expect(unload.defaultPrevented).toBe(true);

    // The visible challenge is untouched, the hidden one is not.
    chooseProfile("ai-engineer");
    expect(hasUnsavedChanges()).toBe(true);
    const python = await screen.findByTestId("editor-coding/top-k-tokens.py");
    fireEvent.change(python, { target: { value: "my python" } });
    fireEvent.change(python, { target: { value: challenges[1].starterCode } });
    expect(hasUnsavedChanges()).toBe(true);

    chooseProfile("dotnet-backend-engineer");
    await screen.findByTestId(editorId);
    type(`${starter}\n`);
    expect(hasUnsavedChanges()).toBe(false);
    type("   ");
    expect(hasUnsavedChanges()).toBe(false);

    type("my csharp");
    unmount();
    expect(hasUnsavedChanges()).toBe(false);
  });

  it("stops warning once a run saves the code, and for code loaded from history", async () => {
    let fail = true;
    installApiMock(() => {
      if (fail) throw new Error("down");
      return attempt({ id: "attempt-2", status: "failed" });
    });
    render(
      <CodingLab
        challenges={challenges}
        initialHistory={{ "distinct-in-order": [historyItem()] }}
      />,
    );
    await screen.findByTestId(editorId);
    expect(hasUnsavedChanges()).toBe(false);

    type("new code\n");
    runTests();
    await screen.findByRole("alert");
    expect(hasUnsavedChanges()).toBe(true);

    fail = false;
    runTests();
    await waitFor(() => expect(hasUnsavedChanges()).toBe(false));

    type("newer code");
    expect(hasUnsavedChanges()).toBe(true);
    fireEvent.click(
      screen.getByRole("button", { name: "Load attempt 2 for Distinct values in order" }),
    );
    expect(hasUnsavedChanges()).toBe(false);
  });
});

describe("CodingLab rating and return date", () => {
  const second: CodingChallenge = {
    ...challenges[0],
    key: "chunk-by-size",
    title: "Chunk by size",
  };
  const note = "Next time, write it again from a blank editor without hints.";

  function ratingView(rating: string, nextReviewAt = "2099-01-10T00:00:00Z") {
    return { id: "attempt-1", rating, ratedAt: "2026-12-25T00:00:00Z", nextReviewAt };
  }

  function renderRows(rows: CodingAttemptHistoryView[], save: () => unknown = () => null) {
    installApiMock(save);
    render(
      <CodingLab
        challenges={[...challenges, second]}
        initialHistory={{ "distinct-in-order": rows }}
      />,
    );
  }

  const choice = (name: "Needs practice" | "Got it") =>
    screen.getByRole("button", { name }) as HTMLButtonElement;
  const pressed = (name: "Needs practice" | "Got it") => choice(name).getAttribute("aria-pressed");
  const noChoice = () => {
    expect(screen.queryByRole("button", { name: "Needs practice" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Got it" })).toBeNull();
  };

  it("offers the choice after a passing run, saves it and says when it returns", async () => {
    let resolveSave: (value: unknown) => void = () => undefined;
    installApiMock((_url, init) =>
      init?.method === "POST"
        ? attempt()
        : new Promise((resolve) => {
            resolveSave = resolve;
          }),
    );
    render(<CodingLab challenges={[...challenges, second]} />);
    noChoice();

    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));
    await screen.findByRole("button", { name: "Needs practice" });
    expect(pressed("Needs practice")).toBe("false");
    expect(pressed("Got it")).toBe("false");
    expect(screen.queryByText(note)).toBeNull();

    choice("Needs practice").focus();
    fireEvent.click(choice("Needs practice"));
    await waitFor(() => expect(choice("Needs practice").disabled).toBe(true));
    expect(choice("Got it").disabled).toBe(true);
    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        "/api/v1/coding-attempts/attempt-1/rating",
        expect.objectContaining({ method: "PUT", body: JSON.stringify({ rating: "needs-practice" }) }),
      ),
    );

    await act(async () => resolveSave(ratingView("needs-practice")));
    expect(pressed("Needs practice")).toBe("true");
    expect(choice("Needs practice").disabled).toBe(false);
    expect(screen.getByText("Saved. Back in Today's review on Jan 10, 2099.")).toBeTruthy();
    expect(screen.getByText(note)).toBeTruthy();
    expect(document.activeElement).toBe(screen.getByRole("button", { name: "Next challenge" }));
  });

  it("hides the old answer when opened from review, until a run, then links back", async () => {
    const solved = historyItem({ rating: "got-it", code: "old answer" });
    installApiMock((_url, init) =>
      init?.method === "POST" ? attempt({ id: "attempt-2" }) : ratingView("got-it"),
    );
    render(
      <CodingLab
        challenges={[...challenges, second]}
        initialHistory={{ "distinct-in-order": [solved] }}
        focusChallengeKey="distinct-in-order"
        fromReview
      />,
    );
    const editor = await screen.findByTestId("editor-coding/distinct-in-order.cs");
    expect((editor as HTMLTextAreaElement).value).toBe(challenges[0].starterCode);
    noChoice();
    expect(screen.queryByText("All tests passed.")).toBeNull();
    expect(screen.queryByRole("heading", { name: "Attempt history" })).toBeNull();
    expect(screen.queryByRole("heading", { name: "Reference solution" })).toBeNull();

    const run = screen.getByRole("button", { name: "Run tests for Distinct values in order" });
    run.focus();
    fireEvent.click(run);
    await screen.findByRole("button", { name: "Got it" });
    expect(document.activeElement?.id).toBe("result-distinct-in-order");
    expect(screen.getByRole("heading", { name: "Attempt history" })).toBeTruthy();
    expect(screen.queryByRole("link", { name: "Back to today's review" })).toBeNull();

    choice("Got it").focus();
    fireEvent.click(choice("Got it"));
    const back = await screen.findByRole("link", { name: "Back to today's review" });
    expect(back.getAttribute("href")).toBe("/review");
    // One solid primary: the way back, not another run.
    const solidRun = screen.getByRole("button", { name: "Run tests for Distinct values in order" });
    expect(solidRun.className.split(/\s+/)).not.toContain("bg-primary");
    expect(document.activeElement).toBe(back);
  });

  it("starts from the starter code for a linked challenge that needs practice", async () => {
    installApiMock(() => null);
    render(
      <CodingLab
        challenges={challenges}
        initialHistory={{
          "distinct-in-order": [historyItem({ rating: "needs-practice", code: "old answer" })],
        }}
        focusChallengeKey="distinct-in-order"
      />,
    );
    const editor = await screen.findByTestId("editor-coding/distinct-in-order.cs");
    expect((editor as HTMLTextAreaElement).value).toBe(challenges[0].starterCode);
    noChoice();
    expect(screen.queryByRole("heading", { name: "Attempt history" })).toBeNull();
  });

  it("shows a saved rating as pressed after a reload, and a second choice overwrites it", async () => {
    renderRows([historyItem({ rating: "needs-practice", ratedAt: "2026-12-20T00:00:00Z" })], () =>
      ratingView("got-it", "2000-01-01T00:00:00Z"),
    );
    expect(pressed("Needs practice")).toBe("true");
    expect(pressed("Got it")).toBe("false");
    expect(screen.getByText(note)).toBeTruthy();
    expect(screen.queryByText(/^Saved\./)).toBeNull();

    fireEvent.click(choice("Got it"));

    expect(await screen.findByText("Saved. It's in Today's review now.")).toBeTruthy();
    expect(pressed("Got it")).toBe("true");
    expect(pressed("Needs practice")).toBe("false");
    expect(screen.queryByText(note)).toBeNull();
  });

  it("saves the pressed rating again after a reload, so a due item can move on", async () => {
    renderRows([historyItem({ rating: "got-it" })], () => ratingView("got-it"));

    fireEvent.click(choice("Got it"));

    expect(await screen.findByText(/^Saved\./)).toBeTruthy();
    fireEvent.click(choice("Got it"));
    expect(nonSolutionCalls()).toHaveLength(1);
  });

  it("shows no choice for a failed run", () => {
    renderRows([historyItem({ status: "failed", passedTests: 1 })]);

    noChoice();
    expect(screen.queryByText(note)).toBeNull();
  });

  it("shows the choice for the latest attempt only", () => {
    renderRows([
      historyItem({ id: "attempt-2", rating: "got-it" }),
      historyItem({ id: "attempt-1", rating: "needs-practice" }),
    ]);

    fireEvent.click(screen.getByRole("button", { name: "Load attempt 2 for Distinct values in order" }));
    noChoice();
    expect(screen.queryByText(note)).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Load attempt 1 for Distinct values in order" }));
    expect(pressed("Got it")).toBe("true");
  });

  it("keeps the choice available when the save fails", async () => {
    let fail = true;
    renderRows([historyItem()], () => {
      if (fail) throw new Error("offline");
      return ratingView("got-it");
    });

    choice("Got it").focus();
    fireEvent.click(choice("Got it"));

    expect((await screen.findByRole("alert")).textContent).toBe(
      "Couldn't save your rating. Try again.",
    );
    expect(pressed("Got it")).toBe("false");
    expect(choice("Got it").disabled).toBe(false);
    expect(document.activeElement).toBe(choice("Got it"));
    expect(screen.queryByText(/^Saved\./)).toBeNull();

    fail = false;
    fireEvent.click(choice("Got it"));
    expect(await screen.findByText(/^Saved\./)).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("keeps a rating with its own challenge when the learner switches during the save", async () => {
    let resolveSave: (value: unknown) => void = () => undefined;
    installApiMock(
      () =>
        new Promise((resolve) => {
          resolveSave = resolve;
        }),
    );
    render(
      <CodingLab
        challenges={[...challenges, second]}
        initialHistory={{
          "distinct-in-order": [historyItem()],
          "chunk-by-size": [historyItem({ id: "attempt-9", challengeKey: "chunk-by-size" })],
        }}
      />,
    );
    const select = screen.getByLabelText("Challenge");

    fireEvent.click(choice("Needs practice"));
    await waitFor(() => expect(choice("Needs practice").disabled).toBe(true));
    fireEvent.change(select, { target: { value: "chunk-by-size" } });
    expect(choice("Needs practice").disabled).toBe(false);
    await act(async () => resolveSave(ratingView("needs-practice")));

    expect(pressed("Needs practice")).toBe("false");
    expect(screen.queryByText(/^Saved\./)).toBeNull();
    expect(screen.queryByText(note)).toBeNull();

    fireEvent.change(select, { target: { value: "distinct-in-order" } });
    expect(pressed("Needs practice")).toBe("true");
    expect(screen.getByText(/^Saved\./)).toBeTruthy();
  });
});

describe("Coding Lab certificate lines", () => {
  const failedRun = { "distinct-in-order": [historyItem({ status: "failed" })] };
  const lastOne = "That was the last one. You can create your certificate.";
  const general = "Opening it can also cost you the certificate for this track.";

  function openConfirm() {
    fireEvent.click(screen.getByRole("button", { name: "Reveal reference solution" }));
  }

  async function runTests() {
    fireEvent.click(screen.getByRole("button", { name: "Run tests for Distinct values in order" }));
    await settle();
    await settle();
  }

  it("warns before an opening that costs the challenge (R39, R46)", async () => {
    certificatesMock.mockResolvedValue(certificateList(track({ openedBeforePass: ["b"] })));
    render(<CodingLab challenges={challenges} initialHistory={failedRun} />);
    await settle();
    openConfirm();

    expect(
      screen.getByText("This is the last one that you can open and still earn the certificate for this track."),
    ).toBeTruthy();
    expect(certificatesMock.mock.calls[0][0]).toBe(
      "/api/v1/certificates?careerProfileKey=dotnet-backend-engineer",
    );
  });

  it("holds the reveal while the certificate state loads (R47)", async () => {
    certificatesMock.mockReturnValue(new Promise(() => {}));
    installApiMock(() => attempt());
    render(<CodingLab challenges={challenges} initialHistory={failedRun} />);
    openConfirm();

    expect(screen.getByText("Checking your certificate…")).toBeTruthy();
    const reveal = screen.getByRole("button", { name: "Reveal solution" });
    expect(reveal.getAttribute("aria-disabled")).toBe("true");
    fireEvent.click(reveal);
    await settle();
    expect(apiFetchMock).not.toHaveBeenCalled();
    expect(screen.getByRole("button", { name: "Reveal solution" })).toBeTruthy();
  });

  it("warns in general when the state fails, and run and reveal still work (R40, R42)", async () => {
    certificatesMock.mockRejectedValue(new Error("down"));
    installApiMock(() => attempt({ status: "failed" }));
    render(<CodingLab challenges={challenges} initialHistory={failedRun} />);
    await settle();
    openConfirm();

    expect(screen.getByText(general)).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Reveal solution" }));
    expect(await screen.findByRole("region", { name: "Reference solution code" })).toBeTruthy();
    await runTests();
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/coding-attempts", expect.anything());
  });

  it("gives the general sentence after ten seconds (R48)", async () => {
    const controller = new AbortController();
    const timeout = vi.spyOn(AbortSignal, "timeout").mockReturnValue(controller.signal);
    certificatesMock.mockImplementation(
      (_url: string, init?: RequestInit) =>
        new Promise((_resolve, reject) => {
          init?.signal?.addEventListener("abort", () => reject(new Error("timeout")));
        }),
    );
    render(<CodingLab challenges={challenges} initialHistory={failedRun} />);
    openConfirm();
    await act(async () => controller.abort());

    expect(timeout).toHaveBeenCalledWith(10_000);
    expect(screen.getByText(general)).toBeTruthy();
    timeout.mockRestore();
  });

  it("asks once when certificates are off (R49)", async () => {
    installApiMock(() => attempt({ status: "failed" }));
    render(<CodingLab challenges={challenges} initialHistory={failedRun} />);
    await settle();
    openConfirm();
    expect(screen.queryByText("Checking your certificate…")).toBeNull();
    expect(screen.queryByText(general)).toBeNull();

    await runTests();
    expect(certificatesMock).toHaveBeenCalledTimes(1);
  });

  it("loads the state of the chosen profile and reloads after an opening (R46)", async () => {
    certificatesMock.mockResolvedValue(certificateList(track()));
    installApiMock(() => attempt());
    render(<CodingLab challenges={challenges} initialHistory={failedRun} />);
    await settle();
    openConfirm();
    fireEvent.click(screen.getByRole("button", { name: "Reveal solution" }));
    await screen.findByRole("region", { name: "Reference solution code" });
    await settle();
    expect(certificatesMock).toHaveBeenCalledTimes(2);

    chooseProfile("ai-engineer");
    await settle();
    expect(certificatesMock.mock.lastCall?.[0]).toBe(
      "/api/v1/certificates?careerProfileKey=ai-engineer",
    );
  });

  it("says when a run earned the certificate (R41)", async () => {
    certificatesMock
      .mockResolvedValueOnce(certificateList(track()))
      .mockResolvedValue(certificateList(track({ state: "earned" })));
    installApiMock(() => attempt());
    render(<CodingLab challenges={challenges} />);
    await settle();
    await runTests();

    expect(await screen.findByText(lastOne)).toBeTruthy();
    expect(
      screen.getByRole("link", { name: "Create my certificate" }).getAttribute("href"),
    ).toBe("/progress?profile=dotnet-backend-engineer#certificates");
  });

  it("says nothing when the certificate was already earned (R41)", async () => {
    certificatesMock.mockResolvedValue(certificateList(track({ state: "earned" })));
    installApiMock(() => attempt());
    render(<CodingLab challenges={challenges} />);
    await settle();
    await runTests();

    expect(screen.getByRole("list", { name: "Test results" })).toBeTruthy();
    expect(screen.queryByText(lastOne)).toBeNull();
  });

  it("reloads the certificate state after an opening whose answer is lost", async () => {
    certificatesMock.mockResolvedValue(certificateList(track()));
    installApiMock(() => attempt(), () => Promise.reject(new Error("connection lost")));
    render(<CodingLab challenges={challenges} initialHistory={failedRun} />);
    await settle();
    openConfirm();
    fireEvent.click(screen.getByRole("button", { name: "Reveal solution" }));
    await settle();

    expect(certificatesMock).toHaveBeenCalledTimes(2);
  });

  it("holds the reveal of another challenge while an opening is on its way", async () => {
    certificatesMock.mockResolvedValue(certificateList(track()));
    installApiMock(() => attempt(), () => new Promise(() => {}));
    const second = { ...challenges[0], key: "second", title: "Second challenge" };
    render(
      <CodingLab
        challenges={[challenges[0], second]}
        initialHistory={{ ...failedRun, second: [historyItem({ challengeKey: "second", status: "failed" })] }}
      />,
    );
    await settle();
    openConfirm();
    fireEvent.click(screen.getByRole("button", { name: "Reveal solution" }));
    fireEvent.change(screen.getByLabelText("Challenge"), { target: { value: "second" } });
    await settle();
    openConfirm();

    expect(screen.getByText("Checking your certificate…")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Reveal solution" }).getAttribute("aria-disabled")).toBe("true");
  });

  it("warns in general when the state answer has no body", async () => {
    certificatesMock.mockResolvedValue(undefined);
    render(<CodingLab challenges={challenges} initialHistory={failedRun} />);
    await settle();
    openConfirm();

    expect(screen.getByText(general)).toBeTruthy();
  });

  it("announces the certificate line that replaces the check", async () => {
    let answer: (view: CertificateListView) => void = () => {};
    certificatesMock.mockReturnValue(new Promise<CertificateListView>((resolve) => (answer = resolve)));
    render(<CodingLab challenges={challenges} initialHistory={failedRun} />);
    openConfirm();
    const status = screen.getByText("Checking your certificate…").closest("[role='status']");
    expect(status).toBeTruthy();

    await act(async () => answer(certificateList(track({ openedBeforePass: ["b"] }))));
    expect(status!.isConnected).toBe(true);
    expect(status!.textContent).toContain("still earn the certificate");
  });

  const second = { ...challenges[0], key: "second", title: "Second challenge" };
  const revealHeld = () =>
    screen.getByRole("button", { name: "Reveal solution" }).getAttribute("aria-disabled");

  it("does not hold the reveal for the solution of a passed challenge", async () => {
    certificatesMock.mockResolvedValue(certificateList(track({ passedKeys: ["distinct-in-order"] })));
    installApiMock(() => attempt(), () => new Promise(() => {}));
    render(
      <CodingLab
        challenges={[challenges[0], second]}
        initialHistory={{
          "distinct-in-order": [historyItem()],
          second: [historyItem({ challengeKey: "second", status: "failed" })],
        }}
      />,
    );
    await settle();
    fireEvent.change(screen.getByLabelText("Challenge"), { target: { value: "second" } });
    await settle();
    openConfirm();

    expect(revealHeld()).toBe("false");
  });

  it("does not hold the reveal for an opening in another track", async () => {
    certificatesMock.mockResolvedValue(certificateList(track()));
    installApiMock(() => attempt(), () => new Promise(() => {}));
    render(
      <CodingLab
        challenges={challenges}
        initialHistory={{
          ...failedRun,
          "top-k-tokens": [historyItem({ challengeKey: "top-k-tokens", status: "failed" })],
        }}
      />,
    );
    await settle();
    openConfirm();
    fireEvent.click(screen.getByRole("button", { name: "Reveal solution" }));
    chooseProfile("ai-engineer");
    await settle();
    openConfirm();

    expect(revealHeld()).toBe("false");
  });

  it("keeps the earned line when a later check fails (R41)", async () => {
    certificatesMock
      .mockResolvedValueOnce(certificateList(track()))
      .mockResolvedValueOnce(certificateList(track({ state: "earned" })))
      .mockRejectedValue(new Error("down"));
    installApiMock(() => attempt());
    render(<CodingLab challenges={challenges} />);
    await settle();
    await runTests();
    await settle();

    expect(certificatesMock).toHaveBeenCalledTimes(3);
    expect(screen.getByText(lastOne)).toBeTruthy();
  });
});
