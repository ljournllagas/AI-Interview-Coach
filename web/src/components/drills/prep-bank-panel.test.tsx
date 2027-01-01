// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import { apiFetch } from "@/lib/api/client";
import { getBootstrap, invalidateBootstrap, type AiAccess } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { AnswerCoachEvaluation } from "@/lib/answer-coach/types";
import type { PrepBank, PrepBankProgressRow } from "@/lib/prep-bank/types";

import { PrepBankPanel, rubricSignalParts } from "./prep-bank-panel";

vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  getBootstrap: vi.fn(),
  invalidateBootstrap: vi.fn(),
}));

const apiFetchMock = vi.mocked(apiFetch);
const getBootstrapMock = vi.mocked(getBootstrap);
const invalidateBootstrapMock = vi.mocked(invalidateBootstrap);

const progressPath = "/api/v1/prep-bank-progress";
const coachPath = "/api/v1/answer-coach/evaluations";
const coachPostPrefix = "/api/v1/answer-coach/prep-bank/";

const bank: PrepBank = {
  profileKey: "ai-engineer",
  profileVersion: 2,
  items: [
    {
      id: "ai-engineer:ai.llm-mechanics:junior:1",
      competencyKey: "ai.llm-mechanics",
      competencyDisplayName: "How LLMs work",
      level: "junior",
      question: "Explain how tokens shape model behaviour.",
      modelAnswer: "Tokens are subword units and share the context window.",
      rubricSignal: "Technical Accuracy: explains tokens with a concrete example.",
      source: {
        title: "Tokens guide",
        publisher: "OpenAI",
        url: "https://example.org/tokens",
      },
    },
    {
      id: "ai-engineer:ai.llm-mechanics:mid:1",
      competencyKey: "ai.llm-mechanics",
      competencyDisplayName: "How LLMs work",
      level: "mid",
      question: "Debug a request that overflows the context window.",
      modelAnswer: "Measure input, history, tools and output against the limit.",
      rubricSignal: "Practical Application: describes measurement and mitigation.",
      source: {
        title: "Context windows",
        publisher: "Google Cloud",
        url: "https://example.org/context",
      },
    },
    {
      id: "ai-engineer:ai.rag-ingestion-chunking:senior:1",
      competencyKey: "ai.rag-ingestion-chunking",
      competencyDisplayName: "RAG ingestion, chunking and embeddings",
      level: "senior",
      question: "Design a chunking evaluation for a production RAG pipeline.",
      modelAnswer: "Compare chunk sizes against retrieval and answer quality metrics.",
      rubricSignal: "Depth of Knowledge: covers recall, precision and cost trade-offs.",
      source: {
        title: "Chunking evaluation",
        publisher: "LangChain",
        url: "https://example.org/chunking",
      },
    },
  ],
};

function progressRow(overrides: Partial<PrepBankProgressRow> = {}): PrepBankProgressRow {
  return {
    profileKey: "ai-engineer",
    profileVersion: 2,
    questionId: bank.items[0].id,
    competencyKey: "ai.llm-mechanics",
    rating: null,
    answerDraft: null,
    saved: false,
    updatedAt: "2026-12-21T10:00:00.000Z",
    ...overrides,
  };
}

function deferred<T>() {
  let resolve!: (value: T) => void;
  let reject!: (reason?: unknown) => void;
  const promise = new Promise<T>((res, rej) => {
    resolve = res;
    reject = rej;
  });
  return { promise, resolve, reject };
}

function mockProgressGet(rows: PrepBankProgressRow[]) {
  apiFetchMock.mockImplementation(async (path: string) => {
    if (path === progressPath) return rows;
    if (path === coachPath) return [];
    throw new Error(`unexpected apiFetch: ${path}`);
  });
}

function renderPanel(
  props: Partial<React.ComponentProps<typeof PrepBankPanel>> = {},
  view = bank,
) {
  return render(
    <PrepBankPanel
      profileName="AI Engineer"
      bank={view}
      loading={false}
      error={null}
      onRetry={() => undefined}
      {...props}
    />,
  );
}

function putCalls() {
  return apiFetchMock.mock.calls.filter(([, init]) => init?.method === "PUT");
}

async function waitReady() {
  await screen.findByLabelText("Status");
}

function chooseLevel(value: string) {
  fireEvent.change(screen.getByLabelText("Level"), { target: { value } });
}

function chooseStatus(value: string) {
  fireEvent.change(screen.getByLabelText("Status"), { target: { value } });
}

function optionText(label: "Level" | "Status", value: string): string | undefined {
  const select = screen.getByLabelText(label) as HTMLSelectElement;
  return [...select.options].find((option) => option.value === value)?.textContent ?? undefined;
}

function coachEvaluation(overrides: Partial<AnswerCoachEvaluation> = {}): AnswerCoachEvaluation {
  return {
    id: "coach-eval-1",
    source: "prep_bank",
    profileKey: "ai-engineer",
    profileVersion: 2,
    sourceItemId: bank.items[0].id,
    competencyKey: "ai.llm-mechanics",
    competencyDisplayName: "How LLMs work",
    question: bank.items[0].question,
    targetLevel: "junior",
    judgedLevel: "junior",
    answer: "Stored draft",
    answerId: "11111111-1111-1111-1111-111111111111",
    evaluatedAt: "2026-12-22T01:00:00.000Z",
    updatedAt: "2026-12-22T01:00:00.000Z",
    feedback: {
      dimensions: [
        {
          key: "technical_accuracy",
          displayName: "Technical Accuracy",
          score: 8,
          assessed: true,
          evidence: "Evidence.",
        },
      ],
      strengths: ["Clear."],
      weaknesses: ["Improve."],
      improvedAnswer: "Better answer.",
    },
    ...overrides,
  };
}

const activeAiAccess: AiAccess = {
  keyState: "active",
  keySource: "personal",
  maskedKey: null,
  tier: "unknown",
  limitedMode: false,
  aiAvailable: true,
};

function coachPostCalls() {
  return apiFetchMock.mock.calls.filter(
    ([path, init]) =>
      typeof path === "string" &&
      path.startsWith(coachPostPrefix) &&
      (init as RequestInit | undefined)?.method === "POST",
  );
}

function requestBody(call: unknown[]) {
  return JSON.parse(((call[1] as RequestInit).body as string) ?? "{}") as Record<string, unknown>;
}

function renderPanelWithAccess(
  aiAccess: AiAccess,
  props: Partial<React.ComponentProps<typeof PrepBankPanel>> = {},
  view = bank,
) {
  return render(
    <AiAccessProvider initialAiAccess={aiAccess}>
      <PrepBankPanel
        profileName="AI Engineer"
        bank={view}
        loading={false}
        error={null}
        onRetry={() => undefined}
        {...props}
      />
    </AiAccessProvider>,
  );
}

beforeEach(() => {
  apiFetchMock.mockReset();
  apiFetchMock.mockResolvedValue([]);
  getBootstrapMock.mockReset();
  invalidateBootstrapMock.mockReset();
  getBootstrapMock.mockResolvedValue({
    aiConsentState: "current",
    aiAccess: activeAiAccess,
  } as never);
});

afterEach(() => {
  cleanup();
  window.sessionStorage.clear();
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
});

const isOff = (button: HTMLElement) => button.getAttribute("aria-disabled") === "true";

function mockWideLayout(wide: boolean) {
  vi.stubGlobal("matchMedia", (query: string) => ({
    matches: wide && query.includes("1280px"),
    media: query,
    onchange: null,
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
    addListener: vi.fn(),
    removeListener: vi.fn(),
    dispatchEvent: vi.fn(),
  }));
}

/** Sends the open report form and returns what was named. */
async function sendReport(button: HTMLElement) {
  fireEvent.click(button);
  fireEvent.click(screen.getByRole("button", { name: "Send report" }));
  await screen.findByText("Report sent.");
  const [, init] = apiFetchMock.mock.calls.find(([path]) => path === "/api/v1/content-reports")!;
  const { contentType, contentId } = JSON.parse(String(init?.body));
  return { contentType, contentId };
}

describe("PrepBankPanel", () => {
  it("R23 reports the revealed question by profile and question id", async () => {
    renderPanel();
    await waitReady();
    chooseLevel("mid");
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));

    expect(await sendReport(screen.getByRole("button", { name: "Report a problem" }))).toEqual({
      contentType: "prep_bank",
      contentId: "ai-engineer:ai-engineer:ai.llm-mechanics:mid:1",
    });
  });

  it("renders every question, filters by level and competency, and reveals answer, rubric and source", async () => {
    renderPanel();
    await waitReady();

    const prepHeading = screen.getByRole("heading", {
      level: 2,
      name: "Interview Prep Bank for AI Engineer",
    });
    expect(prepHeading).toBeTruthy();
    expect(prepHeading.querySelector("span")?.className).toContain("hidden");
    const intro = screen.getByText(/3 questions across 2 competencies/);
    expect(intro.className).toContain("max-w-2xl");
    // The reminder to draft first sits with Reveal, below the answer box.
    const hint = screen.getByText(/Draft your answer out loud or in notes/);
    expect(
      screen.getByRole("textbox").compareDocumentPosition(hint) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(screen.getByText("Showing 3 of 3 questions for AI Engineer.")).toBeTruthy();
    expect(screen.getByText("Explain how tokens shape model behaviour.")).toBeTruthy();
    expect(screen.getByText(/Debug a request that overflows the context window\./)).toBeTruthy();
    expect(
      screen.getByText(/Design a chunking evaluation for a production RAG pipeline\./),
    ).toBeTruthy();

    const filterRow = screen.getByRole("group", { name: "Filter prep questions" });
    for (const label of ["Level", "Competency", "Status"]) {
      const select = within(filterRow).getByLabelText(label) as HTMLSelectElement;
      expect(select.tagName).toBe("SELECT");
      expect(select.className).toContain("field-input");
    }
    expect(within(filterRow).getByRole("button", { name: "Bookmarked only" })).toBeTruthy();
    expect(optionText("Level", "all")).toBe("All levels (3)");
    expect(optionText("Level", "mid")).toBe("Mid (1)");
    expect(optionText("Status", "all")).toBe("All statuses (3)");
    expect(optionText("Status", "needs-review")).toBe("Needs practice (0)");
    const textarea = screen.getByLabelText(
      "Write your answer first (optional)",
    ) as HTMLTextAreaElement;
    expect(textarea.className).toContain("field-textarea");
    expect(textarea.className).not.toContain("field-input");

    chooseLevel("mid");
    expect(screen.getByText("Showing 1 of 3 questions for AI Engineer.")).toBeTruthy();
    expect(
      screen.getByRole("heading", {
        level: 3,
        name: "Debug a request that overflows the context window.",
      }),
    ).toBeTruthy();
    expect(screen.queryByText("Explain how tokens shape model behaviour.")).toBeNull();

    expect(screen.queryByRole("button", { name: "Report a problem" })).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    expect(screen.getByRole("button", { name: "Report a problem" })).toBeTruthy();
    expect(screen.getByRole("region", { name: "Model answer" }).textContent).toContain(
      "Measure input, history, tools and output against the limit.",
    );
    expect(screen.getByRole("region", { name: "Rubric signal" }).textContent).toContain(
      "Practical Application",
    );
    const source = screen.getByRole("link", { name: /Context windows/ });
    expect(source.getAttribute("href")).toBe("https://example.org/context");
    expect(source.getAttribute("target")).toBe("_blank");
    expect(source.getAttribute("rel")).toBe("noopener noreferrer");

    fireEvent.click(screen.getByRole("button", { name: "Hide answer" }));
    expect(screen.queryByRole("region", { name: "Model answer" })).toBeNull();

    chooseLevel("all");
    fireEvent.change(screen.getByLabelText("Competency"), {
      target: { value: "ai.rag-ingestion-chunking" },
    });
    expect(screen.getByText("Showing 1 of 3 questions for AI Engineer.")).toBeTruthy();
    expect(
      screen.getByRole("heading", {
        level: 3,
        name: "Design a chunking evaluation for a production RAG pipeline.",
      }),
    ).toBeTruthy();
  });

  it("offers the architect level only when the profile has architect questions", async () => {
    const { unmount } = renderPanel();
    await waitReady();
    expect(optionText("Level", "architect")).toBeUndefined();
    expect(
      screen.getByText(/3 questions across 2 competencies and junior, mid and senior levels\./),
    ).toBeTruthy();
    unmount();

    const architectItem = {
      ...bank.items[0],
      id: "ai-engineer:ai.llm-mechanics:architect:1",
      level: "architect",
      question: "Which model standard do you set for ten teams?",
    };
    renderPanel({}, { ...bank, items: [...bank.items, architectItem] });
    await waitReady();
    expect(optionText("Level", "architect")).toBe("Architect (1)");
    expect(
      screen.getByText(
        /4 questions across 2 competencies and junior, mid, senior and architect levels\./,
      ),
    ).toBeTruthy();

    chooseLevel("architect");
    expect(screen.getByText("Showing 1 of 4 questions for AI Engineer.")).toBeTruthy();
    expect(screen.getByRole("heading", { level: 3, name: architectItem.question })).toBeTruthy();
    expect(screen.getAllByText("Architect").length).toBeGreaterThan(0);
  });

  it("puts filters and the question list in closed phone disclosures and focuses the picked question", async () => {
    mockWideLayout(false);
    const scrollIntoView = vi.fn();
    Object.defineProperty(HTMLElement.prototype, "scrollIntoView", {
      configurable: true,
      writable: true,
      value: scrollIntoView,
    });
    renderPanel();
    await waitReady();

    const filtersSummary = screen.getByText("Filters");
    const filtersDisclosure = filtersSummary.closest("details");
    expect(filtersDisclosure?.open).toBe(false);

    const listSummary = screen.getByText(/^Question 1 of 3:/);
    const listDisclosure = listSummary.closest("details");
    expect(listDisclosure?.open).toBe(false);
    fireEvent.click(listSummary);
    expect(listDisclosure?.open).toBe(true);
    expect(screen.getByText("Choose another question")).toBeTruthy();

    const list = screen.getByRole("complementary", { name: "Prep question list" });
    expect(screen.getAllByRole("complementary", { name: "Prep question list" })).toHaveLength(1);
    fireEvent.click(within(list).getAllByRole("button")[1]);
    expect(listDisclosure?.open).toBe(false);
    expect(listSummary.textContent).toContain("Question 2 of 3: Debug a request");
    const heading = screen.getByRole("heading", {
      level: 3,
      name: "Debug a request that overflows the context window.",
    });
    expect(document.activeElement).toBe(heading);
    expect(scrollIntoView).toHaveBeenCalledWith({ block: "start" });

    fireEvent.click(filtersSummary);
    expect(filtersDisclosure?.open).toBe(true);
    chooseLevel("mid");
    expect(screen.getByText("Filters (1 active)")).toBeTruthy();
  });

  it("shows active filters in the closed phone Filters label for a deep link", async () => {
    mockWideLayout(false);
    renderPanel({
      initialCompetencyKey: "ai.rag-ingestion-chunking",
      initialQuestionId: "ai-engineer:ai.rag-ingestion-chunking:senior:1",
    });
    await waitReady();

    const summary = screen.getByText("Filters (1 active)");
    expect(summary.closest("details")?.open).toBe(false);
    expect(screen.getByText(/^Question 1 of 1: Design a chunking evaluation/)).toBeTruthy();
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe(
      "ai.rag-ingestion-chunking",
    );
  });

  it("keeps desktop filters and the question list visible without phone disclosures", async () => {
    mockWideLayout(true);
    renderPanel();
    await waitReady();

    expect(screen.queryByText("Filters")).toBeNull();
    expect(screen.queryByText(/^Question 1 of 3:/)).toBeNull();
    expect(screen.getAllByRole("group", { name: "Filter prep questions" })).toHaveLength(1);
    expect(screen.getAllByRole("complementary", { name: "Prep question list" })).toHaveLength(1);
    expect(screen.getByLabelText("Level")).toBeTruthy();
    expect(screen.getByLabelText("Competency")).toBeTruthy();
    expect(screen.getByLabelText("Status")).toBeTruthy();
  });

  it("renders the revealed model answer as safe Markdown with code blocks and no raw HTML", async () => {
    const markdownBank: PrepBank = {
      ...bank,
      items: [
        {
          ...bank.items[0],
          modelAnswer: [
            "**Summary.** This answer shows two code samples.",
            "",
            "Use a loop to print a value.",
            "",
            "```csharp",
            'Console.WriteLine("<script>window.__xss = 1</script>");',
            "```",
            "",
            "```python",
            'print("<img src=x onerror=window.__xss=1>")',
            "```",
          ].join("\n"),
        },
      ],
    };
    const { container } = renderPanel({}, markdownBank);
    await waitReady();

    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    const answer = screen.getByRole("region", { name: "Model answer" });
    expect(answer.querySelector("strong")?.textContent).toBe("Summary.");
    expect(answer.querySelector('pre[data-code-block="csharp"] code')?.textContent).toContain(
      'Console.WriteLine("<script>window.__xss = 1</script>");',
    );
    expect(answer.querySelector('pre[data-code-block="python"] code')?.textContent).toContain(
      'print("<img src=x onerror=window.__xss=1>")',
    );
    expect(container.querySelector("script")).toBeNull();
    expect(container.querySelector("img")).toBeNull();
  });

  it("hides a revealed answer when selecting another question and when returning to the first", async () => {
    renderPanel();
    await waitReady();

    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    expect(screen.getByRole("region", { name: "Model answer" })).toBeTruthy();
    const secondQuestion = screen.getByRole("button", {
      name: /2\. Debug a request that overflows the context window/,
    });
    fireEvent.click(secondQuestion);
    expect(screen.queryByRole("region", { name: "Model answer" })).toBeNull();
    fireEvent.click(
      screen.getByRole("button", { name: /1\. Explain how tokens shape model behaviour/ }),
    );
    expect(
      screen.getByRole("heading", {
        level: 3,
        name: "Explain how tokens shape model behaviour.",
      }),
    ).toBeTruthy();
    expect(screen.queryByRole("region", { name: "Model answer" })).toBeNull();
  });

  it("hides a revealed answer when filters change", async () => {
    renderPanel();
    await waitReady();

    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    expect(screen.getByRole("region", { name: "Model answer" })).toBeTruthy();

    chooseLevel("mid");
    expect(screen.queryByRole("region", { name: "Model answer" })).toBeNull();
    expect(
      screen.getByRole("heading", {
        level: 3,
        name: "Debug a request that overflows the context window.",
      }),
    ).toBeTruthy();

    chooseLevel("all");
    fireEvent.change(screen.getByLabelText("Competency"), {
      target: { value: "ai.llm-mechanics" },
    });
    expect(screen.getByText("Showing 2 of 3 questions for AI Engineer.")).toBeTruthy();
    expect(screen.getByLabelText("Competency").querySelector("option")?.textContent).toBe(
      "All competencies (2)",
    );
    expect(screen.queryByRole("region", { name: "Model answer" })).toBeNull();
  });

  it("shows loading, error with retry and empty states", async () => {
    const retry = vi.fn();
    const { rerender } = render(
      <PrepBankPanel
        profileName="AI Engineer"
        bank={null}
        loading={true}
        error={null}
        onRetry={retry}
      />,
    );
    expect(screen.getByText("Loading prep questions...").getAttribute("aria-busy")).toBe("true");

    rerender(
      <PrepBankPanel
        profileName="AI Engineer"
        bank={null}
        loading={false}
        error="Couldn't load the prep bank. Try again."
        onRetry={retry}
      />,
    );
    expect(screen.getByRole("alert").textContent).toBe(
      "Couldn't load the prep bank. Try again.",
    );
    fireEvent.click(screen.getByRole("button", { name: "Retry prep bank" }));
    expect(retry).toHaveBeenCalledTimes(1);

    rerender(
      <PrepBankPanel
        profileName="AI Engineer"
        bank={null}
        loading={false}
        error={null}
        onRetry={retry}
      />,
    );
    expect(
      screen.getByText("No prep questions are available for this Career Profile yet."),
    ).toBeTruthy();
    await waitFor(() =>
      expect(screen.queryByText("Loading saved practice progress.")).toBeNull(),
    );
  });

  it("applies valid initial competency and question once and exposes the anchor", async () => {
    const applied = vi.fn();
    renderPanel({
      initialCompetencyKey: "ai.rag-ingestion-chunking",
      initialQuestionId: "ai-engineer:ai.rag-ingestion-chunking:senior:1",
      onInitialPrefillApplied: applied,
    });
    await waitReady();

    expect(screen.getByRole("region", { name: "Interview Prep Bank" }).id).toBe("prep-bank");
    expect(screen.getByRole("region", { name: "Interview Prep Bank" }).className).toContain(
      "scroll-mt-12",
    );
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe(
      "ai.rag-ingestion-chunking",
    );
    expect((screen.getByLabelText("Level") as HTMLSelectElement).value).toBe("all");
    expect((screen.getByLabelText("Status") as HTMLSelectElement).value).toBe("all");
    expect(screen.getByRole("button", { name: "Bookmarked only" }).getAttribute("aria-pressed")).toBe(
      "false",
    );
    expect(screen.getByText("Showing 1 of 3 questions for AI Engineer.")).toBeTruthy();
    expect(
      screen.getByRole("heading", {
        level: 3,
        name: "Design a chunking evaluation for a production RAG pipeline.",
      }),
    ).toBeTruthy();
    expect(applied).toHaveBeenCalledTimes(1);
    expect(screen.queryByRole("region", { name: "Model answer" })).toBeNull();
  });

  it("falls back to all competencies and the first question for unknown initial values", async () => {
    const applied = vi.fn();
    renderPanel({
      initialCompetencyKey: "missing.competency",
      initialQuestionId: "missing-question",
      onInitialPrefillApplied: applied,
    });
    await waitReady();

    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe("all");
    expect(
      screen.getByRole("heading", {
        level: 3,
        name: "Explain how tokens shape model behaviour.",
      }),
    ).toBeTruthy();
    expect(applied).toHaveBeenCalledTimes(1);
  });

  it("applies a pending initial prefill when a null bank later loads and never reapplies", async () => {
    const applied = vi.fn();
    const { rerender } = render(
      <PrepBankPanel
        profileName="AI Engineer"
        bank={null}
        loading={true}
        error={null}
        onRetry={() => undefined}
        initialCompetencyKey="ai.llm-mechanics"
        initialQuestionId="ai-engineer:ai.llm-mechanics:mid:1"
        onInitialPrefillApplied={applied}
      />,
    );
    expect(screen.getByText("Loading prep questions...")).toBeTruthy();
    expect(applied).not.toHaveBeenCalled();

    rerender(
      <PrepBankPanel
        profileName="AI Engineer"
        bank={bank}
        loading={false}
        error={null}
        onRetry={() => undefined}
        initialCompetencyKey="ai.llm-mechanics"
        initialQuestionId="ai-engineer:ai.llm-mechanics:mid:1"
        onInitialPrefillApplied={applied}
      />,
    );
    expect(
      await screen.findByRole("heading", {
        level: 3,
        name: "Debug a request that overflows the context window.",
      }),
    ).toBeTruthy();
    await waitReady();
    await waitFor(() =>
      expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe(
        "ai.llm-mechanics",
      ),
    );
    expect(applied).toHaveBeenCalledTimes(1);

    chooseLevel("senior");
    expect((screen.getByLabelText("Level") as HTMLSelectElement).value).toBe("senior");
    rerender(
      <PrepBankPanel
        profileName="AI Engineer"
        bank={bank}
        loading={false}
        error={null}
        onRetry={() => undefined}
        initialCompetencyKey="ai.llm-mechanics"
        initialQuestionId="ai-engineer:ai.llm-mechanics:mid:1"
        onInitialPrefillApplied={applied}
      />,
    );
    expect((screen.getByLabelText("Level") as HTMLSelectElement).value).toBe("senior");
    expect(applied).toHaveBeenCalledTimes(1);
  });

  it("applies a new non-null prefill after mount without losing each question's draft", async () => {
    const applied = vi.fn();
    const props = {
      profileName: "AI Engineer",
      bank,
      loading: false,
      error: null,
      onRetry: () => undefined,
      onInitialPrefillApplied: applied,
    };
    const { rerender } = renderPanel(props);
    await waitReady();
    const draft = () =>
      screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement;
    expect(
      screen.getByRole("heading", {
        level: 3,
        name: "Explain how tokens shape model behaviour.",
      }),
    ).toBeTruthy();
    fireEvent.change(draft(), { target: { value: "First draft" } });

    rerender(
      <PrepBankPanel
        {...props}
        initialCompetencyKey="ai.llm-mechanics"
        initialQuestionId="ai-engineer:ai.llm-mechanics:mid:1"
      />,
    );
    expect(
      await screen.findByRole("heading", {
        level: 3,
        name: "Debug a request that overflows the context window.",
      }),
    ).toBeTruthy();
    await waitFor(() =>
      expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe(
        "ai.llm-mechanics",
      ),
    );
    expect(draft().value).toBe("");
    fireEvent.change(draft(), { target: { value: "Second draft" } });

    rerender(<PrepBankPanel {...props} />);
    fireEvent.click(screen.getByRole("button", { name: /^1\. Explain how tokens/ }));
    expect(
      screen.getByRole("heading", {
        level: 3,
        name: "Explain how tokens shape model behaviour.",
      }),
    ).toBeTruthy();
    expect(draft().value).toBe("First draft");

    rerender(
      <PrepBankPanel
        {...props}
        initialCompetencyKey="ai.llm-mechanics"
        initialQuestionId="ai-engineer:ai.llm-mechanics:mid:1"
      />,
    );
    expect(
      await screen.findByRole("heading", {
        level: 3,
        name: "Debug a request that overflows the context window.",
      }),
    ).toBeTruthy();
    expect(draft().value).toBe("Second draft");
    expect(applied).toHaveBeenCalledTimes(2);
  });

  it("renders loading state with progress and coach statuses, hidden filters and markers, and disabled practice controls", async () => {
    const load = deferred<PrepBankProgressRow[]>();
    apiFetchMock.mockImplementation(async (path: string) =>
      path === progressPath ? load.promise : [],
    );
    renderPanel();

    const panel = screen.getByRole("region", { name: "Interview Prep Bank" });
    const statuses = within(panel).getAllByRole("status").map((node) => node.textContent);
    expect(statuses).toContain("Loading saved practice progress.");
    expect(statuses).toContain("Loading saved AI feedback.");
    expect(within(panel).getAllByRole("status")).toHaveLength(2);
    expect(screen.queryByLabelText("Prep Bank practice updates")).toBeNull();
    expect(screen.queryByLabelText("Status")).toBeNull();
    expect(screen.queryByRole("button", { name: "Bookmarked only" })).toBeNull();
    expect(screen.queryByText("Not practiced")).toBeNull();
    expect(screen.queryByText("Bookmarked")).toBeNull();

    const textarea = screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement;
    expect(textarea.disabled).toBe(true);
    expect(textarea.getAttribute("maxlength")).toBe("2000");
    expect(isOff(screen.getByRole("button", { name: "Save draft" }))).toBe(true);
    expect(
      isOff(screen.getByRole("button", { name: "Bookmark" }))).toBe(true);
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    expect(isOff(screen.getByRole("button", { name: "Needs practice" }))).toBe(true);
    expect(isOff(screen.getByRole("button", { name: "Got it" }))).toBe(true);

    await act(async () => {
      load.resolve([]);
    });
    expect(await screen.findByLabelText("Status")).toBeTruthy();
    expect(screen.queryByText("Loading saved practice progress.")).toBeNull();
    expect(
      isOff(screen.getByRole("button", { name: "Needs practice" }))).toBe(false);
    expect(screen.getAllByText("Not practiced").length).toBeGreaterThan(0);
  });

  it("shows list status pills only for rated questions and keeps Not practiced in the detail panel", async () => {
    mockProgressGet([
      progressRow({ questionId: bank.items[0].id, rating: "needs-practice", saved: false }),
      progressRow({ questionId: bank.items[1].id, rating: "got-it", saved: false }),
    ]);
    renderPanel();
    await waitReady();

    const list = screen.getByRole("complementary", { name: "Prep question list" });
    const buttons = within(list).getAllByRole("button");
    expect(buttons).toHaveLength(3);
    expect(within(buttons[0]).getByText("Needs practice")).toBeTruthy();
    expect(buttons[0].textContent).toContain("Needs practice");
    expect(within(buttons[1]).getByText("Got it")).toBeTruthy();
    expect(buttons[1].textContent).toContain("Got it");
    expect(within(buttons[2]).queryByText("Not practiced")).toBeNull();
    expect(buttons[2].textContent).not.toContain("Not practiced");

    fireEvent.click(buttons[2]);
    expect(screen.getByRole("heading", { level: 3, name: bank.items[2].question })).toBeTruthy();
    expect(screen.getAllByText("Not practiced")).toHaveLength(1);
  });

  it("shows progress error, retries through loading and success, and stays in error on repeated failure", async () => {
    apiFetchMock.mockReset();
    const secondLoad = deferred<PrepBankProgressRow[]>();
    const retryLoad = deferred<PrepBankProgressRow[]>();
    let progressCalls = 0;
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === coachPath) return [];
      if (path !== progressPath) throw new Error(`unexpected apiFetch: ${path}`);
      progressCalls += 1;
      if (progressCalls === 1) throw new Error("offline");
      return progressCalls === 2 ? secondLoad.promise : retryLoad.promise;
    });
    renderPanel();

    expect(
      (await screen.findByRole("alert")).textContent,
    ).toBe("Couldn't load saved practice progress. Try again.");
    const retry = screen.getByRole("button", { name: "Retry prep practice progress" });
    expect(retry.className).toContain("min-h-11");
    expect(screen.queryByLabelText("Status")).toBeNull();
    expect(screen.queryByText("Not practiced")).toBeNull();
    expect(
      (screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement).disabled,
    ).toBe(true);

    fireEvent.click(retry);
    expect(await screen.findByText("Loading saved practice progress.")).toBeTruthy();
    await act(async () => {
      secondLoad.reject(new Error("offline"));
    });
    expect(
      (await screen.findByRole("alert")).textContent,
    ).toBe("Couldn't load saved practice progress. Try again.");

    fireEvent.click(screen.getByRole("button", { name: "Retry prep practice progress" }));
    expect(await screen.findByText("Loading saved practice progress.")).toBeTruthy();
    await act(async () => {
      retryLoad.resolve([]);
    });
    await waitReady();
    expect(screen.queryByText("Couldn't load saved practice progress. Try again.")).toBeNull();
  });

  it("initializes untyped drafts from stored answers without overwriting typed text and keeps local drafts per question", async () => {
    const load = deferred<PrepBankProgressRow[]>();
    apiFetchMock.mockReset();
    apiFetchMock.mockImplementation(async (path: string) =>
      path === progressPath ? load.promise : [],
    );
    renderPanel();

    const textarea = () =>
      screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement;
    fireEvent.change(textarea(), { target: { value: "Typed while loading" } });

    await act(async () => {
      load.resolve([
        progressRow({ answerDraft: "Stored draft", rating: "needs-practice", saved: true }),
        progressRow({
          questionId: bank.items[1].id,
          competencyKey: "ai.llm-mechanics",
          answerDraft: "Stored second",
        }),
      ]);
    });
    await waitReady();
    expect(textarea().value).toBe("Typed while loading");
    expect(screen.getAllByText("Needs practice").length).toBeGreaterThan(0);
    expect(screen.getAllByText("Bookmarked").length).toBeGreaterThan(0);

    fireEvent.click(screen.getByRole("button", { name: /2\. Debug a request/ }));
    expect(textarea().value).toBe("Stored second");
    fireEvent.change(textarea(), { target: { value: "Local second" } });
    fireEvent.click(screen.getByRole("button", { name: /1\. Explain how tokens/ }));
    expect(textarea().value).toBe("Typed while loading");
    fireEvent.click(screen.getByRole("button", { name: /2\. Debug a request/ }));
    expect(textarea().value).toBe("Local second");
  });

  it("saves drafts with full replacement bodies, pending states, announcements and failure handling", async () => {
    const stored = progressRow({ answerDraft: "Stored draft", rating: "needs-practice", saved: true });
    apiFetchMock.mockReset();
    const put = deferred<PrepBankProgressRow>();
    apiFetchMock.mockImplementation(async (path, init) => {
      if (path === progressPath) return [stored];
      if (path === coachPath) return [];
      if (path.startsWith(`${progressPath}/`) && init?.method === "PUT") return put.promise;
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();

    const textarea = screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement;
    expect(textarea.value).toBe("Stored draft");
    const saveDraft = screen.getByRole("button", { name: "Save draft" }) as HTMLButtonElement;
    expect(isOff(saveDraft)).toBe(true);

    fireEvent.change(textarea, { target: { value: "  Stored draft  " } });
    expect(isOff(saveDraft)).toBe(true);
    fireEvent.change(textarea, { target: { value: "New draft" } });
    expect(isOff(saveDraft)).toBe(false);

    fireEvent.click(saveDraft);
    expect(isOff(saveDraft)).toBe(true);
    expect(screen.getByRole("button", { name: "Saving…" })).toBeTruthy();
    expect(textarea.disabled).toBe(true);
    expect(
      isOff(screen.getByRole("button", { name: "Bookmarked" }))).toBe(true);
    const putCall = putCalls()[0];
    expect(putCall?.[0]).toBe(`${progressPath}/ai-engineer/ai-engineer%3Aai.llm-mechanics%3Ajunior%3A1`);
    expect(putCall?.[1]).toEqual({
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ rating: "needs-practice", answerDraft: "New draft", saved: true }),
    });

    await act(async () => {
      put.resolve(progressRow({ answerDraft: "New draft", rating: "needs-practice", saved: true }));
    });
    expect(
      (await screen.findByRole("status", { name: "Prep Bank practice updates" })).textContent,
    ).toBe("Draft answer saved.");
    expect(textarea.value).toBe("New draft");
    expect(isOff(saveDraft)).toBe(true);

    apiFetchMock.mockRejectedValueOnce(new Error("offline"));
    fireEvent.change(textarea, { target: { value: "Unsaved draft" } });
    fireEvent.click(screen.getByRole("button", { name: "Save draft" }));
    expect(
      (await screen.findByRole("alert")).textContent,
    ).toBe("Couldn't save your draft. Try again.");
    expect(textarea.value).toBe("Unsaved draft");

    fireEvent.click(screen.getByRole("button", { name: /2\. Debug a request/ }));
    fireEvent.click(screen.getByRole("button", { name: /1\. Explain how tokens/ }));
    expect(screen.queryByRole("alert")).toBeNull();
    expect(textarea.value).toBe("Unsaved draft");
  });

  it("keeps the draft editor and Save draft outside the revealed conditional", async () => {
    const saved = progressRow({ answerDraft: "Draft before reveal" });
    mockProgressGet([saved]);
    renderPanel();
    await waitReady();

    const textarea = screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement;
    fireEvent.change(textarea, { target: { value: "Typed before reveal" } });
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    expect(screen.getByRole("region", { name: "Model answer" })).toBeTruthy();
    expect(textarea.value).toBe("Typed before reveal");
    expect(screen.getByRole("button", { name: "Save draft" })).toBeTruthy();
  });

  it("toggles saved with full replacement preserving stored draft and announces save states", async () => {
    const stored = progressRow({ rating: "needs-practice", answerDraft: "Stored draft", saved: false });
    apiFetchMock.mockReset();
    const responses: PrepBankProgressRow[] = [
      progressRow({ rating: "needs-practice", answerDraft: "Stored draft", saved: true }),
      progressRow({ rating: "needs-practice", answerDraft: "Stored draft", saved: false }),
    ];
    apiFetchMock.mockImplementation(async (path, init) => {
      if (path === progressPath) return [stored];
      if (path === coachPath) return [];
      if (path.startsWith(`${progressPath}/`) && init?.method === "PUT") {
        const next = responses.shift();
        if (!next) throw new Error("offline");
        return next;
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();

    fireEvent.change(screen.getByLabelText("Write your answer first (optional)"), {
      target: { value: "Unsaved local text" },
    });
    const saveQuestion = screen.getByRole("button", { name: "Bookmark" });
    expect(saveQuestion.getAttribute("aria-pressed")).toBe("false");
    fireEvent.click(saveQuestion);
    expect(
      (await screen.findByRole("status", { name: "Prep Bank practice updates" })).textContent,
    ).toBe("Question bookmarked.");
    expect(screen.getAllByText("Bookmarked").length).toBeGreaterThan(0);
    expect(putCalls()[0]?.[1]).toEqual({
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ rating: "needs-practice", answerDraft: "Stored draft", saved: true }),
    });

    const savedButton = screen.getByRole("button", { name: "Bookmarked" });
    expect(savedButton.getAttribute("aria-pressed")).toBe("true");
    fireEvent.click(savedButton);
    expect(
      (await screen.findByRole("status", { name: "Prep Bank practice updates" })).textContent,
    ).toBe("Bookmark removed.");
    expect(putCalls()[1]?.[1]).toEqual({
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ rating: "needs-practice", answerDraft: "Stored draft", saved: false }),
    });
    expect(screen.getByRole("button", { name: "Bookmark" }).getAttribute("aria-pressed")).toBe(
      "false",
    );

    fireEvent.click(screen.getByRole("button", { name: "Bookmark" }));
    expect(
      (await screen.findByRole("alert")).textContent,
    ).toBe("Couldn't update your bookmarks. Try again.");
    expect(screen.getByRole("button", { name: "Bookmark" }).getAttribute("aria-pressed")).toBe(
      "false",
    );
  });

  it("allows self-rating only after reveal, sends full replacements, clears ratings and preserves reveal", async () => {
    const stored = progressRow({ answerDraft: "Stored draft", saved: true });
    apiFetchMock.mockReset();
    const responses = [
      progressRow({ rating: "needs-practice", answerDraft: "Stored draft", saved: true }),
      progressRow({ rating: "got-it", answerDraft: "Stored draft", saved: true }),
      progressRow({ rating: null, answerDraft: "Stored draft", saved: true }),
    ];
    apiFetchMock.mockImplementation(async (path, init) => {
      if (path === progressPath) return [stored];
      if (path === coachPath) return [];
      if (path.startsWith(`${progressPath}/`) && init?.method === "PUT") {
        const next = responses.shift();
        if (!next) throw new Error("offline");
        return next;
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();

    expect(screen.queryByRole("button", { name: "Needs practice" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Got it" })).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    const modelHeading = screen.getByRole("heading", { level: 4, name: "Model answer" });
    expect(modelHeading.getAttribute("tabindex")).toBe("-1");
    expect(document.activeElement).toBe(modelHeading);
    const needsPractice = screen.getByRole("button", { name: "Needs practice" });
    const gotIt = screen.getByRole("button", { name: "Got it" });
    expect(needsPractice.getAttribute("aria-pressed")).toBe("false");
    expect(gotIt.getAttribute("aria-pressed")).toBe("false");
    expect(screen.queryByRole("button", { name: "Clear rating" })).toBeNull();
    expect(needsPractice.className).toContain("min-h-11");

    fireEvent.click(needsPractice);
    expect(
      (await screen.findByRole("status", { name: "Prep Bank practice updates" })).textContent,
    ).toBe(
      "Saved rating: Needs practice. Next time, add: explains tokens with a concrete example.",
    );
    expect(screen.getByRole("region", { name: "Model answer" })).toBeTruthy();
    expect(screen.getAllByText("Needs practice").length).toBeGreaterThan(0);
    expect(screen.getByRole("button", { name: "Needs practice" }).getAttribute("aria-pressed")).toBe(
      "true",
    );
    expect(putCalls()[0]?.[1]).toEqual({
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        rating: "needs-practice",
        answerDraft: "Stored draft",
        saved: true,
        rated: true,
      }),
    });

    fireEvent.click(screen.getByRole("button", { name: "Needs practice" }));
    expect(putCalls()).toHaveLength(1);

    fireEvent.click(screen.getByRole("button", { name: "Got it" }));
    expect(
      (await screen.findByRole("status", { name: "Prep Bank practice updates" })).textContent,
    ).toBe("Saved rating: Got it.");
    expect(screen.getAllByText("Got it").length).toBeGreaterThan(0);
    expect(screen.getByRole("button", { name: "Got it" }).getAttribute("aria-pressed")).toBe("true");

    const clear = screen.getByRole("button", { name: "Clear rating" });
    expect(clear.className).toContain("min-h-11");
    fireEvent.click(clear);
    expect(
      (await screen.findByRole("status", { name: "Prep Bank practice updates" })).textContent,
    ).toBe("Rating cleared. Status: Not practiced.");
    expect(screen.getAllByText("Not practiced").length).toBeGreaterThan(0);
    expect(screen.getByRole("button", { name: "Needs practice" }).getAttribute("aria-pressed")).toBe(
      "false",
    );
    expect(screen.getByRole("button", { name: "Got it" }).getAttribute("aria-pressed")).toBe("false");
    expect(screen.getByRole("region", { name: "Model answer" })).toBeTruthy();
    expect(putCalls()[2]?.[1]).toEqual({
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ rating: null, answerDraft: "Stored draft", saved: true }),
    });
  });

  it("keeps previous status on rating failure, disables all practice actions while pending and clears errors on question change", async () => {
    const stored = progressRow({ rating: "got-it", answerDraft: "Stored draft", saved: true });
    apiFetchMock.mockReset();
    const pendingPut = deferred<PrepBankProgressRow>();
    const pendingRetry = deferred<PrepBankProgressRow>();
    let putAttempt = 0;
    apiFetchMock.mockImplementation(async (path, init) => {
      if (path === progressPath) return [stored];
      if (path === coachPath) return [];
      if (path.startsWith(`${progressPath}/`) && init?.method === "PUT") {
        putAttempt += 1;
        return putAttempt === 1 ? pendingPut.promise : pendingRetry.promise;
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();
    // A rated question is not the start question (R35).
    fireEvent.click(screen.getByRole("button", { name: /1\. Explain how tokens/ }));
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    expect(screen.getAllByText("Got it").length).toBeGreaterThan(0);

    fireEvent.click(screen.getByRole("button", { name: "Needs practice" }));
    expect(isOff(screen.getByRole("button", { name: "Saving…" }))).toBe(true);
    expect(
      (screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement).disabled,
    ).toBe(true);
    expect(
      isOff(screen.getByRole("button", { name: "Bookmarked" }))).toBe(true);
    expect(
      isOff(screen.getByRole("button", { name: "Needs practice" }))).toBe(true);
    expect(isOff(screen.getByRole("button", { name: "Got it" }))).toBe(true);

    await act(async () => {
      pendingPut.reject(new Error("offline"));
    });
    expect(
      (await screen.findByRole("alert")).textContent,
    ).toBe("Couldn't save your rating. Try again.");
    expect(screen.getAllByText("Got it").length).toBeGreaterThan(0);
    expect(screen.getByText("Last time: Got it")).toBeTruthy();
    expect(screen.queryByText(/^Saved\./)).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Needs practice" }));
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.getByRole("button", { name: "Saving…" })).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: /2\. Debug a request/ }));
    expect(screen.queryByRole("alert")).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: /1\. Explain how tokens/ }));
    expect(screen.queryByRole("alert")).toBeNull();
    await act(async () => {
      pendingRetry.resolve(
        progressRow({ rating: "needs-practice", answerDraft: "Stored draft", saved: true }),
      );
    });
  });

  it("combines status and saved filters with level and competency, updates counts after rating and resets reveal", async () => {
    mockProgressGet([
      progressRow({ rating: "needs-practice", saved: true }),
      progressRow({ questionId: bank.items[1].id, rating: "got-it", saved: false }),
      progressRow({
        questionId: bank.items[2].id,
        competencyKey: "ai.rag-ingestion-chunking",
        rating: null,
        saved: false,
      }),
    ]);
    renderPanel();
    await waitReady();

    expect(optionText("Status", "all")).toBe("All statuses (3)");
    expect(optionText("Status", "not-practiced")).toBe("Not practiced (1)");
    expect(optionText("Status", "needs-review")).toBe("Needs practice (1)");
    expect(optionText("Status", "strong")).toBe("Got it (1)");

    chooseStatus("needs-review");
    expect(screen.getByText("Showing 1 of 3 questions for AI Engineer.")).toBeTruthy();
    expect((screen.getByLabelText("Status") as HTMLSelectElement).value).toBe("needs-review");
    expect(screen.getByRole("button", { name: /1\. Explain how tokens/ })).toBeTruthy();
    expect(screen.queryByRole("button", { name: /2\. Debug a request/ })).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Bookmarked only" }));
    expect(screen.getByRole("button", { name: "Bookmarked only" }).getAttribute("aria-pressed")).toBe(
      "true",
    );
    expect(optionText("Status", "all")).toBe("All statuses (1)");
    expect(optionText("Status", "not-practiced")).toBe("Not practiced (0)");
    expect(optionText("Status", "needs-review")).toBe("Needs practice (1)");
    expect(optionText("Status", "strong")).toBe("Got it (0)");

    fireEvent.click(screen.getByRole("button", { name: "Bookmarked only" }));
    chooseStatus("all");
    chooseLevel("mid");
    expect(optionText("Status", "all")).toBe("All statuses (1)");
    expect(optionText("Status", "strong")).toBe("Got it (1)");
    expect(optionText("Status", "not-practiced")).toBe("Not practiced (0)");
    chooseLevel("all");
    fireEvent.change(screen.getByLabelText("Competency"), {
      target: { value: "ai.rag-ingestion-chunking" },
    });
    expect(optionText("Status", "all")).toBe("All statuses (1)");
    expect(optionText("Status", "not-practiced")).toBe("Not practiced (1)");
    expect(optionText("Status", "strong")).toBe("Got it (0)");
  });

  it("shows the empty-filter copy when filters exclude every question", async () => {
    mockProgressGet([]);
    renderPanel();
    await waitReady();
    chooseStatus("strong");
    expect(
      screen.getByText(
        "No prep questions match these filters. Choose another level, competency or status filter.",
      ),
    ).toBeTruthy();
  });

  it("updates counts after a rating save and hides reveal when the selected question leaves a status filter", async () => {
    const rows = [
      progressRow({ questionId: bank.items[0].id, rating: "got-it", saved: false }),
      progressRow({ questionId: bank.items[1].id, rating: null, saved: false }),
      progressRow({
        questionId: bank.items[2].id,
        competencyKey: "ai.rag-ingestion-chunking",
        rating: "needs-practice",
        saved: false,
      }),
    ];
    apiFetchMock.mockReset();
    let savedRows = rows;
    const updatedRow = progressRow({
      questionId: bank.items[1].id,
      rating: "needs-practice",
      saved: false,
    });
    apiFetchMock.mockImplementation(async (path, init) => {
      if (path === progressPath) return savedRows;
      if (path === coachPath) return [];
      if (path.startsWith(`${progressPath}/`) && init?.method === "PUT") {
        savedRows = [rows[0], updatedRow, rows[2]];
        return updatedRow;
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();
    expect(optionText("Status", "needs-review")).toBe("Needs practice (1)");
    expect(optionText("Status", "strong")).toBe("Got it (1)");
    expect(optionText("Status", "not-practiced")).toBe("Not practiced (1)");

    fireEvent.click(screen.getByRole("button", { name: /2\. Debug a request/ }));
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    expect(screen.getByRole("region", { name: "Model answer" })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Needs practice" }));
    await waitFor(() => expect(optionText("Status", "needs-review")).toBe("Needs practice (2)"));
    expect(optionText("Status", "strong")).toBe("Got it (1)");
    expect(optionText("Status", "not-practiced")).toBe("Not practiced (0)");
    expect(screen.getByRole("region", { name: "Model answer" })).toBeTruthy();

    chooseStatus("needs-review");
    expect(screen.queryByRole("region", { name: "Model answer" })).toBeNull();
    expect((screen.getByLabelText("Status") as HTMLSelectElement).value).toBe("needs-review");
    expect(
      screen.getByRole("heading", {
        level: 3,
        name: "Debug a request that overflows the context window.",
      }),
    ).toBeTruthy();
  });

  it("hides reveal for fallback selection when a clear makes the selected question leave the filter", async () => {
    const rows = [
      progressRow({ questionId: bank.items[0].id, rating: "got-it", saved: false }),
      progressRow({ questionId: bank.items[1].id, rating: "needs-practice", saved: false }),
      progressRow({ questionId: bank.items[2].id, rating: "needs-practice", saved: false }),
    ];
    let savedRows = rows;
    const cleared = progressRow({ questionId: bank.items[1].id, rating: null, saved: false });
    apiFetchMock.mockReset();
    apiFetchMock.mockImplementation(async (path, init) => {
      if (path === progressPath) return savedRows;
      if (path === coachPath) return [];
      if (path.startsWith(`${progressPath}/`) && init?.method === "PUT") {
        savedRows = [rows[0], cleared, rows[2]];
        return cleared;
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();

    chooseStatus("needs-review");
    expect(
      screen.getByRole("heading", {
        level: 3,
        name: "Debug a request that overflows the context window.",
      }),
    ).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    expect(screen.getByRole("region", { name: "Model answer" })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Clear rating" }));
    await waitFor(() => expect(optionText("Status", "needs-review")).toBe("Needs practice (1)"));
    expect(screen.queryByRole("region", { name: "Model answer" })).toBeNull();
    expect(
      screen.getByRole("heading", {
        level: 3,
        name: "Design a chunking evaluation for a production RAG pipeline.",
      }),
    ).toBeTruthy();
  });

  it("refetches only on remount and resets local draft and action state", async () => {
    let calls = 0;
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === coachPath) return [];
      if (path !== progressPath) throw new Error(`unexpected apiFetch: ${path}`);
      calls += 1;
      return [
        progressRow({ answerDraft: `Stored per mount ${calls}`, rating: "got-it", saved: false }),
      ];
    });
    const first = renderPanel();
    await waitReady();
    expect(calls).toBe(1);
    const textarea = screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement;
    fireEvent.change(textarea, { target: { value: "Typed locally" } });
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    fireEvent.click(screen.getByRole("button", { name: "Hide answer" }));
    fireEvent.click(screen.getByRole("button", { name: /2\. Debug a request/ }));
    chooseLevel("all");
    fireEvent.change(screen.getByLabelText("Competency"), {
      target: { value: "ai.llm-mechanics" },
    });
    chooseStatus("all");
    fireEvent.click(screen.getByRole("button", { name: "Bookmarked only" }));
    fireEvent.click(screen.getByRole("button", { name: "Bookmarked only" }));
    expect(calls).toBe(1);

    first.rerender(
      <PrepBankPanel
        profileName="AI Engineer"
        bank={bank}
        loading={false}
        error={null}
        onRetry={() => undefined}
      />,
    );
    expect(calls).toBe(1);

    first.unmount();
    renderPanel();
    await waitReady();
    // A rated question is not the start question (R35).
    fireEvent.click(screen.getByRole("button", { name: /1\. Explain how tokens/ }));
    expect(calls).toBe(2);
    expect(
      (screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement).value,
    ).toBe("Stored per mount 2");
    expect(screen.queryByRole("region", { name: "Model answer" })).toBeNull();
  });

  it("renders saved feedback with a unique helper id after the draft block and ignores stale rows", async () => {
    const stored = progressRow({
      answerDraft: "Stored draft",
      rating: "needs-practice",
      saved: true,
    });
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === progressPath) return [stored];
      if (path === coachPath) {
        return [
          coachEvaluation(),
          coachEvaluation({
            sourceItemId: "ai-engineer:removed:junior:1",
            id: "stale",
            answer: "Stale answer",
          }),
        ];
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();
    const feedback = await screen.findByLabelText("AI answer feedback");
    expect(within(feedback).getByText("Stored draft")).toBeTruthy();
    expect(screen.queryByText("Stale answer")).toBeNull();

    const helperId = `prep-bank-answer-coach-helper-${bank.items[0].id}`;
    expect(document.getElementById(helperId)?.textContent).toBe(
      "Feedback uses your saved draft. Your draft and rating stay the same.",
    );
    const button = screen.getByRole("button", { name: "Get new feedback" });
    expect(button.getAttribute("aria-describedby")).toBe(helperId);
    expect((button as HTMLButtonElement).disabled).toBe(false);

    const panel = screen.getByRole("region", { name: "AI answer coach" });
    const saveDraftButton = screen.getByRole("button", { name: "Save draft" });
    const revealButton = screen.getByRole("button", { name: "Reveal model answer" });
    expect(
      saveDraftButton.compareDocumentPosition(revealButton) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      revealButton.compareDocumentPosition(panel) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(coachPostCalls()).toHaveLength(0);
  });

  it("orders the draft save actions, reveal, revealed content and rating before the answer coach", async () => {
    renderPanel();
    await waitReady();
    await waitFor(() => expect(screen.queryByText("Loading saved AI feedback.")).toBeNull());

    const textarea = screen.getByLabelText("Write your answer first (optional)");
    const saveDraft = screen.getByRole("button", { name: "Save draft" });
    const saveQuestion = screen.getByRole("button", { name: "Bookmark" });
    const reveal = screen.getByRole("button", { name: "Reveal model answer" });
    expect(reveal.className.split(/\s+/)).toContain("bg-primary");
    const panel = screen.getByRole("region", { name: "AI answer coach" });
    expect(
      textarea.compareDocumentPosition(saveDraft) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      saveDraft.compareDocumentPosition(saveQuestion) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      saveQuestion.compareDocumentPosition(reveal) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      reveal.compareDocumentPosition(panel) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();

    fireEvent.click(reveal);
    const modelAnswer = screen.getByRole("region", { name: "Model answer" });
    const rating = screen.getByRole("region", { name: "Rate this answer" });
    expect(
      reveal.compareDocumentPosition(modelAnswer) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      modelAnswer.compareDocumentPosition(rating) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      rating.compareDocumentPosition(panel) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
  });

  it("never shows raw backticks in question text and renders the full question with inline code", async () => {
    const backtickBank: PrepBank = {
      ...bank,
      items: [
        {
          ...bank.items[0],
          question: "How does `async/await` handle a `Task<T>` result?",
        },
        ...bank.items.slice(1),
      ],
    };
    const { container } = renderPanel({}, backtickBank);
    await waitReady();

    const row = screen.getByRole("button", {
      name: /1\. How does async\/await handle a Task<T> result\?/,
    });
    expect(row.textContent).not.toContain("`");
    expect([...row.querySelectorAll("code")].map((node) => node.textContent)).toEqual([
      "async/await",
      "Task<T>",
    ]);

    const questionHeading = screen.getByRole("heading", {
      level: 3,
      name: "How does async/await handle a Task<T> result?",
    });
    expect(questionHeading.textContent).not.toContain("`");
    const code = [...questionHeading.querySelectorAll("code")].map((node) => node.textContent);
    expect(code).toEqual(["async/await", "Task<T>"]);
    const codeNodes = [...questionHeading.querySelectorAll("code")];
    for (const node of codeNodes) {
      expect(node.className).toContain("font-mono");
      expect(node.className).toContain("text-[0.9em]");
      expect(node.className).not.toContain("text-xs");
    }
    expect(questionHeading.tagName).toBe("H3");
    expect(questionHeading.querySelector("button")).toBeNull();
    expect(container.querySelector("script")).toBeNull();

    chooseLevel("all");
    const list = screen.getByRole("complementary", { name: "Prep question list" });
    expect(list.textContent).not.toContain("`");
  });

  it("keeps the inline-code scale local to the question heading", async () => {
    const codeBank: PrepBank = {
      ...bank,
      items: [
        {
          ...bank.items[0],
          question: "How does `async/await` work?",
          modelAnswer: "Use `async/await` here.",
        },
        ...bank.items.slice(1),
      ],
    };
    const { container } = renderPanel({}, codeBank);
    await waitReady();
    const heading = screen.getByRole("heading", { level: 3, name: "How does async/await work?" });
    expect(heading.querySelector("code")?.className).toContain("text-[0.9em]");
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    const bodyCode = container.querySelector(
      'section[aria-label="Model answer"] [data-markdown-view] code',
    );
    expect(bodyCode?.className).not.toContain("text-[0.9em]");
  });

  it("requires a saved unchanged draft before requesting feedback", async () => {
    let saved = progressRow({ answerDraft: null, rating: null, saved: false });
    apiFetchMock.mockImplementation(async (path: string, init) => {
      if (path === progressPath) return [saved];
      if (path === coachPath) return [];
      if (path.startsWith(`${progressPath}/`) && init?.method === "PUT") {
        saved = progressRow({ answerDraft: "New saved draft", rating: null, saved: false });
        return saved;
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();
    await waitFor(() => expect(screen.queryByText("Loading saved AI feedback.")).toBeNull());

    const helperId = `prep-bank-answer-coach-helper-${bank.items[0].id}`;
    expect(document.getElementById(helperId)?.textContent).toBe(
      "Save your draft, then get AI feedback.",
    );
    const requestButton = () =>
      screen.getByRole("button", { name: "Get AI feedback" }) as HTMLButtonElement;
    expect(requestButton().disabled).toBe(true);
    const textarea = screen.getByLabelText(
      "Write your answer first (optional)",
    ) as HTMLTextAreaElement;
    fireEvent.change(textarea, { target: { value: "New saved draft" } });
    expect(requestButton().disabled).toBe(true);

    fireEvent.click(screen.getByRole("button", { name: "Save draft" }));
    await waitFor(() =>
      expect(document.getElementById(helperId)?.textContent).toBe(
        "Feedback uses your saved draft. Your draft and rating stay the same.",
      ),
    );
    expect(requestButton().disabled).toBe(false);

    fireEvent.change(textarea, { target: { value: "Edited locally" } });
    expect(document.getElementById(helperId)?.textContent).toBe(
      "Save your draft, then get AI feedback.",
    );
    expect(requestButton().disabled).toBe(true);
    expect(coachPostCalls()).toHaveLength(0);
  });

  it("shows a retry when saved feedback fails to load without blocking key-free controls", async () => {
    const stored = progressRow({
      answerDraft: "Stored draft",
      rating: "needs-practice",
      saved: true,
    });
    let coachCalls = 0;
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === progressPath) return [stored];
      if (path === coachPath) {
        coachCalls += 1;
        if (coachCalls === 1) throw new Error("offline");
        return [];
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();
    expect((await screen.findByRole("alert")).textContent).toBe(
      "Couldn't load saved AI feedback. Try again.",
    );
    const retry = screen.getByRole("button", { name: "Retry saved AI feedback" });
    expect(retry.className).toContain("min-h-11");
    const blockedButton = screen.getByRole("button", {
      name: "Get AI feedback",
    }) as HTMLButtonElement;
    expect(blockedButton.disabled).toBe(true);

    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    expect(screen.getByRole("region", { name: "Model answer" })).toBeTruthy();

    fireEvent.click(retry);
    await waitFor(() =>
      expect(
        (
          screen.getByRole("button", { name: "Get AI feedback" }) as HTMLButtonElement
        ).disabled,
      ).toBe(false),
    );
  });

  it("requests feedback for the saved draft, reuses the answer id on retry and rotates it after success", async () => {
    let stored = progressRow({
      answerDraft: "Stored draft",
      rating: "needs-practice",
      saved: true,
    });
    const firstPost = deferred<unknown>();
    const secondPost = deferred<unknown>();
    let postCount = 0;
    apiFetchMock.mockImplementation(async (path: string, init) => {
      if (path === progressPath) return [stored];
      if (path === coachPath) return [];
      if (path.startsWith(`${progressPath}/`) && init?.method === "PUT") {
        stored = progressRow({
          answerDraft: "New draft",
          rating: "needs-practice",
          saved: true,
        });
        return stored;
      }
      if (path.startsWith(coachPostPrefix) && init?.method === "POST") {
        postCount += 1;
        const posted = JSON.parse(String(init.body)) as { answerId: string };
        if (postCount === 1) return firstPost.promise;
        if (postCount === 2) return secondPost.promise;
        return coachEvaluation({
          answer: "New draft",
          answerId: posted.answerId,
        });
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();
    await waitFor(() => expect(screen.queryByText("Loading saved AI feedback.")).toBeNull());

    const button = () => screen.getByRole("button", { name: "Get AI feedback" }) as HTMLButtonElement;
    fireEvent.click(button());
    const firstCall = coachPostCalls()[0];
    expect(firstCall?.[0]).toBe(
      `${coachPostPrefix}ai-engineer/ai-engineer%3Aai.llm-mechanics%3Ajunior%3A1/evaluations`,
    );
    expect(firstCall?.[1]).toEqual({
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        answerId: requestBody(firstCall)?.answerId,
        answer: "Stored draft",
      }),
    });
    expect(requestBody(firstCall)).not.toHaveProperty("question");
    const firstAnswerId = requestBody(firstCall)?.answerId as string;

    await act(async () => {
      firstPost.reject(new ApiError(502, "The AI provider returned an error.", "AI_PROVIDER_ERROR"));
    });
    expect((await screen.findByRole("alert")).textContent).toBe(
      "The AI provider returned an error.",
    );
    expect(
      (screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement).value,
    ).toBe("Stored draft");
    expect(screen.queryByLabelText("AI answer feedback")).toBeNull();
    expect(putCalls()).toHaveLength(0);

    fireEvent.click(button());
    const secondCall = coachPostCalls()[1];
    expect(requestBody(secondCall)?.answerId).toBe(firstAnswerId);
    expect(requestBody(secondCall)?.answer).toBe("Stored draft");
    const pendingButton = screen.getByRole("button", { name: "Getting feedback…" });
    expect(pendingButton.getAttribute("aria-busy")).toBe("true");
    expect((pendingButton as HTMLButtonElement).disabled).toBe(true);

    await act(async () => {
      secondPost.resolve(coachEvaluation({ answer: "Stored draft", answerId: firstAnswerId }));
    });
    expect(await screen.findByLabelText("AI answer feedback")).toBeTruthy();
    await waitFor(() =>
      expect(
        screen.getByRole("status", { name: "Prep Bank practice updates" }).textContent,
      ).toBe("AI feedback ready."),
    );
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.getByRole("button", { name: "Get new feedback" })).toBeTruthy();

    const textarea = screen.getByLabelText(
      "Write your answer first (optional)",
    ) as HTMLTextAreaElement;
    fireEvent.change(textarea, { target: { value: "New draft" } });
    fireEvent.click(screen.getByRole("button", { name: "Save draft" }));
    await waitFor(() =>
      expect(
        screen.getByRole("status", { name: "Prep Bank practice updates" }).textContent,
      ).toBe("Draft answer saved."),
    );
    expect(putCalls()).toHaveLength(1);

    fireEvent.click(screen.getByRole("button", { name: "Get new feedback" }));
    await waitFor(() => expect(coachPostCalls()).toHaveLength(3));
    const thirdCall = coachPostCalls()[2];
    expect(requestBody(thirdCall)?.answer).toBe("New draft");
    expect(requestBody(thirdCall)?.answerId).not.toBe(firstAnswerId);
    expect(String(requestBody(thirdCall)?.answerId)).toMatch(
      /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/,
    );
    expect(putCalls()).toHaveLength(1);
    expect(screen.getAllByText("Needs practice").length).toBeGreaterThan(0);
  });

  it("scopes pending state and announcements to the selected question", async () => {
    const storedRows = [
      progressRow({ answerDraft: "Draft one", rating: "needs-practice", saved: true }),
      progressRow({
        questionId: bank.items[1].id,
        competencyKey: "ai.llm-mechanics",
        answerDraft: "Draft two",
        rating: null,
        saved: false,
      }),
    ];
    const pending = deferred<unknown>();
    let pendingAnswerId = "";
    apiFetchMock.mockImplementation(async (path: string, init) => {
      if (path === progressPath) return storedRows;
      if (path === coachPath) return [];
      if (path.startsWith(coachPostPrefix) && init?.method === "POST") {
        pendingAnswerId = (JSON.parse(String(init.body)) as { answerId: string }).answerId;
        return pending.promise;
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();
    await waitFor(() => expect(screen.queryByText("Loading saved AI feedback.")).toBeNull());
    fireEvent.click(screen.getByRole("button", { name: "Get AI feedback" }));
    expect(screen.getByRole("button", { name: "Getting feedback…" }).getAttribute("aria-busy")).toBe(
      "true",
    );

    fireEvent.click(screen.getByRole("button", { name: /2\. Debug a request/ }));
    const otherButton = screen.getByRole("button", {
      name: "Get AI feedback",
    }) as HTMLButtonElement;
    expect(otherButton.getAttribute("aria-busy")).toBe("false");
    expect(otherButton.disabled).toBe(true);

    await act(async () => {
      pending.resolve(coachEvaluation({ answer: "Draft one", answerId: pendingAnswerId }));
    });
    expect(screen.queryByLabelText("AI answer feedback")).toBeNull();
    expect(
      screen.getByRole("status", { name: "Prep Bank practice updates" }).textContent,
    ).toBe("");

    fireEvent.click(screen.getByRole("button", { name: /1\. Explain how tokens/ }));
    expect(await screen.findByLabelText("AI answer feedback")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Get new feedback" })).toBeTruthy();
  });

  it("scopes source-gone and generic failures by question and refreshes AI access on key errors", async () => {
    const storedRows = [
      progressRow({ answerDraft: "Draft one", rating: "needs-practice", saved: true }),
      progressRow({
        questionId: bank.items[1].id,
        competencyKey: "ai.llm-mechanics",
        answerDraft: "Draft two",
        rating: null,
        saved: false,
      }),
    ];
    const failures: unknown[] = [
      new ApiError(404, "Career Profile not found.", "CAREER_PROFILE_NOT_FOUND"),
      new ApiError(400, "One or more validation errors occurred.", undefined, {
        questionId: ["Choose an interview prep question."],
      }),
      new ApiError(502, "The AI provider returned output that could not be used.", "AI_OUTPUT_INVALID"),
      new Error("offline"),
      new ApiError(409, "Your Gemini API key was rejected by Google. Replace it in Settings.", "GEMINI_KEY_INVALID"),
      new ApiError(403, "AI consent is required.", "CONSENT_REQUIRED"),
    ];
    let failureIndex = 0;
    apiFetchMock.mockImplementation(async (path: string, init) => {
      if (path === progressPath) return storedRows;
      if (path === coachPath) return [];
      if (path.startsWith(coachPostPrefix) && init?.method === "POST") {
        const failure = failures[failureIndex] ?? new Error("offline");
        failureIndex += 1;
        throw failure;
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanelWithAccess(activeAiAccess);
    await waitReady();
    await waitFor(() => expect(screen.queryByText("Loading saved AI feedback.")).toBeNull());

    const expected = [
      "This Prep Bank question is no longer available for AI feedback. Your draft and rating are unchanged.",
      "This Prep Bank question is no longer available for AI feedback. Your draft and rating are unchanged.",
      "The AI provider returned output that could not be used.",
      "Couldn't get AI feedback. Try again.",
      "Your Gemini API key was rejected by Google. Replace it in Settings.",
      "AI consent is required.",
    ];
    for (const message of expected) {
      fireEvent.click(screen.getByRole("button", { name: "Get AI feedback" }));
      expect((await screen.findByRole("alert")).textContent).toBe(message);
    }

    expect(invalidateBootstrapMock).toHaveBeenCalledTimes(2);
    expect(getBootstrapMock).toHaveBeenCalledTimes(2);
    expect(
      (screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement).value,
    ).toBe("Draft one");

    fireEvent.click(screen.getByRole("button", { name: /2\. Debug a request/ }));
    expect(screen.queryByRole("alert")).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: /1\. Explain how tokens/ }));
    expect(screen.queryByRole("alert")).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Get AI feedback" }));
    expect((await screen.findByRole("alert")).textContent).toBe(
      "Couldn't get AI feedback. Try again.",
    );
    chooseLevel("senior");
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("ignores a coach response after unmount", async () => {
    const stored = progressRow({ answerDraft: "Stored draft", rating: null, saved: false });
    const pending = deferred<unknown>();
    apiFetchMock.mockImplementation(async (path: string, init) => {
      if (path === progressPath) return [stored];
      if (path === coachPath) return [];
      if (path.startsWith(coachPostPrefix) && init?.method === "POST") return pending.promise;
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    const { unmount } = renderPanel();
    await waitReady();
    await waitFor(() => expect(screen.queryByText("Loading saved AI feedback.")).toBeNull());
    fireEvent.click(screen.getByRole("button", { name: "Get AI feedback" }));
    expect(coachPostCalls()).toHaveLength(1);
    unmount();
    await act(async () => {
      pending.resolve(coachEvaluation());
    });
    expect(coachPostCalls()).toHaveLength(1);
  });

  it("shows the compact limited-mode notice in the answer coach panel without a request button", async () => {
    const stored = progressRow({ answerDraft: "Stored draft", rating: null, saved: false });
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === progressPath) return [stored];
      if (path === coachPath) return [];
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    const missingKey: AiAccess = {
      keyState: "missing",
      keySource: "none",
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    };
    renderPanelWithAccess(missingKey);
    await waitReady();
    await waitFor(() => expect(screen.queryByText("Loading saved AI feedback.")).toBeNull());

    const panel = screen.getByRole("region", { name: "AI answer coach" });
    const notice = within(panel).getByRole("status");
    expect(notice.getAttribute("data-feature")).toBe("answer-coach");
    expect(notice.textContent).toContain("AI features need your own Gemini API key.");
    expect(
      within(panel).getByRole("link", { name: "Add Gemini API key" }).getAttribute("href"),
    ).toBe("/settings#gemini-key");
    expect(within(panel).queryByRole("button", { name: "Get AI feedback" })).toBeNull();
    expect(within(panel).queryByText(/Uses your Gemini API key and monthly AI budget/)).toBeNull();
    expect(coachPostCalls()).toHaveLength(0);
  });

  it("keeps one Add Gemini API key link after reveal", async () => {
    renderPanelWithAccess({
      keyState: "missing",
      keySource: "none",
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    });
    await waitReady();
    await waitFor(() => expect(screen.queryByText("Loading saved AI feedback.")).toBeNull());
    expect(screen.getAllByRole("link", { name: "Add Gemini API key" })).toHaveLength(1);

    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));

    expect(screen.getAllByRole("link", { name: "Add Gemini API key" })).toHaveLength(1);
    expect(screen.queryByRole("region", { name: "AI answer coach" })).toBeNull();
  });

  it("keeps focus on Save draft and Bookmark while saving, and ignores a second press", async () => {
    const put = deferred<PrepBankProgressRow>();
    apiFetchMock.mockImplementation(async (path, init) => {
      if (init?.method === "PUT") return put.promise;
      return [];
    });
    renderPanel();
    await waitReady();
    fireEvent.change(screen.getByLabelText("Write your answer first (optional)"), {
      target: { value: "Mine" },
    });

    for (const [name, pending] of [["Save draft", "Saving…"], ["Bookmark", "Bookmark"]]) {
      const button = screen.getByRole("button", { name });
      button.focus();
      fireEvent.click(button);
      expect(screen.getByRole("button", { name: pending })).toBe(button);
      expect(button.hasAttribute("disabled")).toBe(false);
      expect(isOff(button)).toBe(true);
      fireEvent.click(button);
      expect(putCalls()).toHaveLength(1);
      expect(document.activeElement).toBe(button);
      await act(async () => {
        put.resolve(progressRow({ answerDraft: "Mine", rating: null, saved: false }));
      });
      expect(document.activeElement).toBe(button);
      apiFetchMock.mockClear();
    }
  });

  it("moves focus to a rating button after Clear rating, or the question when it leaves the list", async () => {
    apiFetchMock.mockImplementation(async (path, init) => {
      if (path === progressPath) return [progressRow({ rating: "got-it" })];
      if (init?.method === "PUT") return progressRow({ rating: null });
      return [];
    });
    renderPanel();
    await waitReady();
    // A rated question is not the start question (R35).
    fireEvent.click(screen.getByRole("button", { name: /1\. Explain how tokens/ }));
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    const clear = screen.getByRole("button", { name: "Clear rating" });
    clear.focus();
    await act(async () => {
      fireEvent.click(clear);
    });

    expect(screen.queryByRole("button", { name: "Clear rating" })).toBeNull();
    expect(document.activeElement).toBe(screen.getByRole("button", { name: "Needs practice" }));

    cleanup();
    renderPanel();
    await waitReady();
    fireEvent.change(screen.getByLabelText("Status"), { target: { value: "strong" } });
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    await act(async () => {
      const again = screen.getByRole("button", { name: "Clear rating" });
      again.focus();
      fireEvent.click(again);
    });
    expect(screen.getByText(/No prep questions match these filters/)).toBeTruthy();
  });

  it("skips from above the question to the answer box", async () => {
    renderPanel();
    await waitReady();
    fireEvent.click(screen.getByRole("link", { name: "Skip to answer" }));
    expect(document.activeElement).toBe(
      screen.getByLabelText("Write your answer first (optional)"),
    );
  });

  it("renders the grounded explainer only after reveal, after the rubric signal and before the source", async () => {
    const first = bank.items[0];
    const explainerPath = `/api/v1/explainer/prep-bank/ai-engineer/${encodeURIComponent(first.id)}`;
    apiFetchMock.mockImplementation(async (path: string, init?: RequestInit) => {
      if (path === progressPath) return [];
      if (path === coachPath) return [];
      if (path === explainerPath && init?.method === "POST") {
        return {
          mode: "simpler",
          explanation: "Prep explanation.",
          citations: [
            {
              kind: "prep_bank",
              sourceId: `prep_bank:ai-engineer:${first.id}`,
              label: `Prep Bank: ${first.question}`,
            },
          ],
        };
      }

      throw new Error(`unexpected apiFetch: ${path}`);
    });
    const { container } = renderPanel();
    await waitReady();
    await waitFor(() => expect(screen.queryByText("Loading saved AI feedback.")).toBeNull());

    expect(container.querySelector('section[aria-label="Explain this"]')).toBeNull();
    expect(apiFetchMock.mock.calls.some(([path]) => String(path).startsWith("/api/v1/explainer/"))).toBe(false);

    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    const explainer = container.querySelector(
      'section[aria-label="Explain this"]',
    ) as HTMLElement;
    expect(explainer).not.toBeNull();
    expect(apiFetchMock.mock.calls.some(([path]) => String(path).startsWith("/api/v1/explainer/"))).toBe(false);

    const rubric = screen.getByRole("region", { name: "Rubric signal" });
    const source = screen.getByRole("region", { name: "Source" });
    expect(rubric.compareDocumentPosition(explainer) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(explainer.compareDocumentPosition(source) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();

    fireEvent.click(
      screen.getByRole("button", { name: `Explain this simply for Prep Bank: ${first.question}` }),
    );
    expect(await screen.findByText("Prep explanation.")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith(explainerPath, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ mode: "simpler" }),
    });
    expect(screen.getByText(`Prep Bank: ${first.question}`)).toBeTruthy();
  });

  it("resets the explainer through key when switching Prep Bank questions without calling AI", async () => {
    const first = bank.items[0];
    const second = bank.items[1];
    const firstPath = `/api/v1/explainer/prep-bank/ai-engineer/${encodeURIComponent(first.id)}`;
    apiFetchMock.mockImplementation(async (path: string, init?: RequestInit) => {
      if (path === progressPath) return [];
      if (path === coachPath) return [];
      if (path === firstPath && init?.method === "POST") {
        return {
          mode: "simpler",
          explanation: "First prep explanation.",
          citations: [
            {
              kind: "prep_bank",
              sourceId: `prep_bank:ai-engineer:${first.id}`,
              label: `Prep Bank: ${first.question}`,
            },
          ],
        };
      }

      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();
    await waitFor(() => expect(screen.queryByText("Loading saved AI feedback.")).toBeNull());
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    fireEvent.click(
      screen.getByRole("button", { name: `Explain this simply for Prep Bank: ${first.question}` }),
    );
    expect(await screen.findByText("First prep explanation.")).toBeTruthy();
    const explainerCalls = () =>
      apiFetchMock.mock.calls.filter(([path]) => String(path).startsWith("/api/v1/explainer/"));
    expect(explainerCalls()).toHaveLength(1);

    fireEvent.click(screen.getByRole("button", { name: /2\. Debug a request/ }));
    expect(screen.queryByText("First prep explanation.")).toBeNull();
    expect(document.querySelector('section[aria-label="Explain this"]')).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));

    expect(screen.queryByText("First prep explanation.")).toBeNull();
    expect(document.querySelector('section[aria-label="Explain this"]')).not.toBeNull();
    expect(
      screen.getByRole("button", {
        name: `Explain this simply for Prep Bank: ${second.question}`,
      }),
    ).toBeTruthy();
    expect(explainerCalls()).toHaveLength(1);
  });
  it("starts the level filter at the learner's default target level with all levels one click away", async () => {
    renderPanel({ defaultLevel: "senior" });
    await waitReady();
    expect((screen.getByLabelText("Level") as HTMLSelectElement).value).toBe("senior");
    expect(
      screen.getByText(
        "Showing 1 of 3 questions for AI Engineer, starting at your target level: Senior.",
      ),
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", {
        level: 3,
        name: "Design a chunking evaluation for a production RAG pipeline.",
      }),
    ).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Show all levels" }));
    expect((screen.getByLabelText("Level") as HTMLSelectElement).value).toBe("all");
    expect(screen.getByText("Showing 3 of 3 questions for AI Engineer.")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Show all levels" })).toBeNull();
  });

  it("keeps all levels when the default level has no questions or is not a learning level", async () => {
    const { unmount } = renderPanel({ defaultLevel: "architect" });
    await waitReady();
    expect((screen.getByLabelText("Level") as HTMLSelectElement).value).toBe("all");
    unmount();
    renderPanel({ defaultLevel: "ai_assessed" });
    await waitReady();
    expect((screen.getByLabelText("Level") as HTMLSelectElement).value).toBe("all");
    expect(screen.queryByRole("button", { name: "Show all levels" })).toBeNull();
  });

  it("remembers an explicit level choice for the account in this tab", async () => {
    const { unmount } = renderPanel({ defaultLevel: "senior", accountKey: "acct1" });
    await waitReady();
    chooseLevel("mid");
    unmount();

    const second = renderPanel({ defaultLevel: "senior", accountKey: "acct1" });
    await waitReady();
    await waitFor(() =>
      expect((screen.getByLabelText("Level") as HTMLSelectElement).value).toBe("mid"),
    );
    second.unmount();

    renderPanel({ defaultLevel: "senior", accountKey: "acct2" });
    await waitReady();
    expect((screen.getByLabelText("Level") as HTMLSelectElement).value).toBe("senior");
  });

  it("lets a deep link show its question at any level", async () => {
    renderPanel({
      defaultLevel: "senior",
      initialCompetencyKey: "ai.llm-mechanics",
      initialQuestionId: bank.items[0].id,
    });
    await waitReady();
    expect((screen.getByLabelText("Level") as HTMLSelectElement).value).toBe("all");
    expect(
      screen.getByRole("heading", { level: 3, name: "Explain how tokens shape model behaviour." }),
    ).toBeTruthy();
  });

  it("splits a rubric signal into its dimensions and checklist points", () => {
    expect(
      rubricSignalParts(
        "Technical Accuracy and Depth of Knowledge: The interviewer checks that you define `List<T>`. You should describe boxing. You should link generics.",
      ),
    ).toEqual({
      dimensions: "Technical Accuracy and Depth of Knowledge",
      points: [
        "The interviewer checks that you define `List<T>`.",
        "You should describe boxing.",
        "You should link generics.",
      ],
    });
    expect(rubricSignalParts("No dimension label here.")).toEqual({
      dimensions: null,
      points: ["No dimension label here."],
    });
  });

  it("turns the revealed rubric signal into a checklist that suggests a rating without saving it", async () => {
    const twoPoint: PrepBank = {
      ...bank,
      items: [
        {
          ...bank.items[0],
          rubricSignal: "Technical Accuracy: You should define tokens. You should give an example.",
        },
      ],
    };
    renderPanel({}, twoPoint);
    await waitReady();
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    const signal = screen.getByRole("region", { name: "Rubric signal" });
    expect(within(signal).getByText("Technical Accuracy")).toBeTruthy();
    const boxes = within(signal).getAllByRole("checkbox");
    expect(boxes).toHaveLength(2);

    fireEvent.click(boxes[0]);
    const needs = screen.getByRole("button", { name: "Needs practice" });
    expect(needs.getAttribute("aria-describedby")).toBe(
      `prep-suggested-rating-${twoPoint.items[0].id}`,
    );
    expect(document.getElementById(`prep-suggested-rating-${twoPoint.items[0].id}`)?.textContent).toBe(
      "Suggested",
    );
    // The suggestion is spelled out once, in the checklist status.
    expect(screen.queryByText(/Suggested from your ticks/)).toBeNull();
    expect(screen.getAllByText(/Suggested rating:/)).toHaveLength(1);

    fireEvent.click(boxes[1]);
    expect(screen.getByRole("button", { name: "Got it" }).getAttribute("aria-describedby")).toBe(
      `prep-suggested-rating-${twoPoint.items[0].id}`,
    );
    expect(screen.getByRole("button", { name: "Needs practice" }).getAttribute("aria-describedby")).toBeNull();
    expect(putCalls()).toHaveLength(0);

    fireEvent.click(screen.getByRole("button", { name: "Hide answer" }));
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    expect(
      within(screen.getByRole("region", { name: "Rubric signal" }))
        .getAllByRole("checkbox")
        .every((box) => !(box as HTMLInputElement).checked),
    ).toBe(true);
  });

  it("saves the stored rating again, ends with the next weak question and keeps it listed", async () => {
    const [first, second] = bank.items;
    apiFetchMock.mockImplementation(async (path, init) => {
      if (path === progressPath) {
        return [
          progressRow({ questionId: first.id, rating: "needs-practice" }),
          progressRow({ questionId: second.id, rating: "needs-practice" }),
        ];
      }
      if (path === coachPath) return [];
      if (init?.method === "PUT") {
        return {
          ...progressRow({ questionId: first.id, rating: "got-it" }),
          nextReviewAt: "2026-01-01T00:00:00.000Z",
        };
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();
    chooseStatus("needs-review");
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    expect(screen.getByText("Last time: Needs practice")).toBeTruthy();
    const gotIt = screen.getByRole("button", { name: "Got it" });
    gotIt.focus();
    fireEvent.click(gotIt);

    const next = await screen.findByRole("button", { name: "Next weak question" });
    expect(screen.getByRole("link", { name: "Today's review" }).getAttribute("href")).toBe("/review");
    expect(screen.getByRole("button", { name: "Got it" }).getAttribute("aria-pressed")).toBe("true");
    await waitFor(() => expect(document.activeElement).toBe(next));
    expect(screen.queryByText(/^Last time/)).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Got it" }));
    expect(putCalls()).toHaveLength(1);

    fireEvent.click(next);
    const heading = screen.getByRole("heading", { level: 3, name: second.question });
    expect(document.activeElement).toBe(heading);
    expect(screen.queryByText(/^Saved\./)).toBeNull();
  });
});

describe("PrepBankPanel Next time note", () => {
  it("guides after Needs practice, announces it and drops it after Got it", async () => {
    apiFetchMock.mockImplementation(async (path, init) => {
      if (path === progressPath || path === coachPath) return [];
      if (init?.method === "PUT") {
        const body = JSON.parse(String(init.body));
        return progressRow({ questionId: bank.items[0].id, rating: body.rating });
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    fireEvent.click(screen.getByRole("button", { name: "Needs practice" }));

    const text = "Next time, add:";
    const note = await screen.findByText(text);
    expect(note.closest('[aria-label="Rate this answer"]')).toBeTruthy();
    expect(screen.getByRole("status", { name: "Prep Bank practice updates" }).textContent).toContain(
      text,
    );

    const gotIt = screen.getByRole("button", { name: "Got it" });
    await waitFor(() => expect(gotIt.hasAttribute("disabled")).toBe(false));
    fireEvent.click(gotIt);
    await waitFor(() => expect(screen.queryByText(text)).toBeNull());
    expect(
      screen.getByRole("status", { name: "Prep Bank practice updates" }).textContent,
    ).not.toContain("Next time");
  });
});

describe("PrepBankPanel start question (R35, R36)", () => {
  // Three questions with easy ids; the first is junior, the last senior.
  const three = {
    ...bank,
    items: ["a", "b", "c"].map((id, index) => ({
      ...bank.items[0],
      id,
      question: `Question ${id}?`,
      competencyKey: index === 0 ? "one" : "two",
      competencyDisplayName: index === 0 ? "One" : "Two",
    })),
  };
  const rated = (questionId: string, rating: "needs-practice" | "got-it") =>
    progressRow({ questionId, rating });
  const shown = () => screen.getByRole("heading", { level: 3, name: /^Question/ }).textContent;

  it("opens the first weak question, then the first unrated one", async () => {
    mockProgressGet([rated("a", "got-it"), rated("c", "needs-practice")]);
    renderPanel({}, three);
    await waitReady();
    expect(shown()).toBe("Question c?");
    // A later filter change works as before: the first question that the filters show.
    fireEvent.change(screen.getByLabelText("Competency"), { target: { value: "two" } });
    expect(shown()).toBe("Question b?");
    cleanup();

    mockProgressGet([rated("a", "got-it")]);
    renderPanel({}, three);
    await waitReady();
    expect(shown()).toBe("Question b?");
  });

  it("keeps the named question, and applies a competency link before the rule", async () => {
    mockProgressGet([rated("a", "needs-practice"), rated("c", "needs-practice")]);
    renderPanel({ initialQuestionId: "b" }, three);
    await waitReady();
    expect(shown()).toBe("Question b?");
    cleanup();

    renderPanel({ initialCompetencyKey: "two" }, three);
    await waitReady();
    expect(shown()).toBe("Question c?");
  });

  it("does not move a learner who revealed or picked while ratings load", async () => {
    for (const engage of [
      () => fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" })),
      () => fireEvent.click(screen.getAllByRole("button", { name: /Question a/ })[0]),
    ]) {
      const held = deferred<PrepBankProgressRow[]>();
      apiFetchMock.mockImplementation(async (path: string) =>
        path === progressPath ? held.promise : [],
      );
      renderPanel({}, three);
      engage();
      await act(async () => held.resolve([rated("c", "needs-practice")]));
      await waitReady();
      expect(shown()).toBe("Question a?");
      cleanup();
    }
  });
});
