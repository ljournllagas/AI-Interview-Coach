// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import type { PrepBank, PrepBankProgressRow } from "@/lib/prep-bank/types";

import { PrepBankPanel } from "./prep-bank-panel";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const progressPath = "/api/v1/prep-bank-progress";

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
  await screen.findByRole("group", { name: "Filter prep questions by status" });
}

beforeEach(() => {
  apiFetchMock.mockReset();
  apiFetchMock.mockResolvedValue([]);
});

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("PrepBankPanel", () => {
  it("renders every question, filters by level and competency, and reveals answer, rubric and source", async () => {
    renderPanel();
    await waitReady();

    expect(
      screen.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeTruthy();
    expect(screen.getByText(/3 questions across 2 competencies/)).toBeTruthy();
    expect(screen.getByText(/Write a draft answer, reveal the model answer/)).toBeTruthy();
    expect(screen.getByText("Showing 3 of 3 questions for AI Engineer.")).toBeTruthy();
    expect(screen.getByText("Explain how tokens shape model behaviour.")).toBeTruthy();
    expect(screen.getByText(/Debug a request that overflows the context window\./)).toBeTruthy();
    expect(
      screen.getByText(/Design a chunking evaluation for a production RAG pipeline\./),
    ).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Mid (1)" }));
    expect(screen.getByText("Showing 1 of 3 questions for AI Engineer.")).toBeTruthy();
    expect(
      screen.getByRole("heading", {
        level: 3,
        name: "Debug a request that overflows the context window.",
      }),
    ).toBeTruthy();
    expect(screen.queryByText("Explain how tokens shape model behaviour.")).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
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

    fireEvent.click(screen.getByRole("button", { name: "All levels (3)" }));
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

    fireEvent.click(screen.getByRole("button", { name: "Mid (1)" }));
    expect(screen.queryByRole("region", { name: "Model answer" })).toBeNull();
    expect(
      screen.getByRole("heading", {
        level: 3,
        name: "Debug a request that overflows the context window.",
      }),
    ).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "All levels (3)" }));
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
      "scroll-mt-32",
    );
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe(
      "ai.rag-ingestion-chunking",
    );
    expect(screen.getByText("Showing 1 of 3 questions for AI Engineer.")).toBeTruthy();
    expect(
      screen.getByRole("heading", {
        level: 3,
        name: "Design a chunking evaluation for a production RAG pipeline.",
      }),
    ).toBeTruthy();
    expect(screen.getByRole("button", { name: "All levels (3)" }).getAttribute("aria-pressed")).toBe(
      "true",
    );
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

    fireEvent.click(screen.getByRole("button", { name: "Senior (1)" }));
    expect(screen.getByRole("button", { name: "Senior (1)" }).getAttribute("aria-pressed")).toBe(
      "true",
    );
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
    expect(screen.getByRole("button", { name: "Senior (1)" }).getAttribute("aria-pressed")).toBe(
      "true",
    );
    expect(applied).toHaveBeenCalledTimes(1);
  });

  it("renders loading state with one status region, hidden filters and markers, and disabled practice controls", async () => {
    const load = deferred<PrepBankProgressRow[]>();
    apiFetchMock.mockReturnValueOnce(load.promise);
    renderPanel();

    const panel = screen.getByRole("region", { name: "Interview Prep Bank" });
    expect(within(panel).getByRole("status").textContent).toBe("Loading saved practice progress.");
    expect(within(panel).getAllByRole("status")).toHaveLength(1);
    expect(screen.queryByLabelText("Prep Bank practice updates")).toBeNull();
    expect(screen.queryByRole("group", { name: "Filter prep questions by status" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Saved only" })).toBeNull();
    expect(screen.queryByText("Not practiced")).toBeNull();
    expect(screen.queryByText("Saved")).toBeNull();

    const textarea = screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement;
    expect(textarea.disabled).toBe(true);
    expect(textarea.getAttribute("maxlength")).toBe("2000");
    expect((screen.getByRole("button", { name: "Save draft" }) as HTMLButtonElement).disabled).toBe(
      true,
    );
    expect(
      (screen.getByRole("button", { name: "Save question" }) as HTMLButtonElement).disabled,
    ).toBe(true);
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    expect((screen.getByRole("button", { name: "Needs practice" }) as HTMLButtonElement).disabled).toBe(
      true,
    );
    expect((screen.getByRole("button", { name: "Got it" }) as HTMLButtonElement).disabled).toBe(true);

    await act(async () => {
      load.resolve([]);
    });
    expect(
      await screen.findByRole("group", { name: "Filter prep questions by status" }),
    ).toBeTruthy();
    expect(screen.queryByText("Loading saved practice progress.")).toBeNull();
    expect(
      (screen.getByRole("button", { name: "Needs practice" }) as HTMLButtonElement).disabled,
    ).toBe(false);
    expect(screen.getAllByText("Not practiced").length).toBeGreaterThan(0);
  });

  it("shows progress error, retries through loading and success, and stays in error on repeated failure", async () => {
    apiFetchMock.mockReset();
    const secondLoad = deferred<PrepBankProgressRow[]>();
    const retryLoad = deferred<PrepBankProgressRow[]>();
    apiFetchMock
      .mockRejectedValueOnce(new Error("offline"))
      .mockReturnValueOnce(secondLoad.promise)
      .mockReturnValueOnce(retryLoad.promise);
    renderPanel();

    expect(
      (await screen.findByRole("alert")).textContent,
    ).toBe("Couldn't load saved practice progress. Try again.");
    const retry = screen.getByRole("button", { name: "Retry prep practice progress" });
    expect(retry.className).toContain("min-h-11");
    expect(screen.queryByRole("group", { name: "Filter prep questions by status" })).toBeNull();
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
    apiFetchMock.mockReturnValueOnce(load.promise);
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
    expect(screen.getAllByText("Needs review").length).toBeGreaterThan(0);
    expect(screen.getAllByText("Saved").length).toBeGreaterThan(0);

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
      if (path.startsWith(`${progressPath}/`) && init?.method === "PUT") return put.promise;
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();

    const textarea = screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement;
    expect(textarea.value).toBe("Stored draft");
    const saveDraft = screen.getByRole("button", { name: "Save draft" }) as HTMLButtonElement;
    expect(saveDraft.disabled).toBe(true);

    fireEvent.change(textarea, { target: { value: "  Stored draft  " } });
    expect(saveDraft.disabled).toBe(true);
    fireEvent.change(textarea, { target: { value: "New draft" } });
    expect(saveDraft.disabled).toBe(false);

    fireEvent.click(saveDraft);
    expect(saveDraft.disabled).toBe(true);
    expect(screen.getByRole("button", { name: "Saving…" })).toBeTruthy();
    expect(textarea.disabled).toBe(true);
    expect(
      (screen.getByRole("button", { name: "Saved" }) as HTMLButtonElement).disabled,
    ).toBe(true);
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
    expect(saveDraft.disabled).toBe(true);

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
    const saveQuestion = screen.getByRole("button", { name: "Save question" });
    expect(saveQuestion.getAttribute("aria-pressed")).toBe("false");
    fireEvent.click(saveQuestion);
    expect(
      (await screen.findByRole("status", { name: "Prep Bank practice updates" })).textContent,
    ).toBe("Question saved.");
    expect(screen.getAllByText("Saved").length).toBeGreaterThan(0);
    expect(putCalls()[0]?.[1]).toEqual({
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ rating: "needs-practice", answerDraft: "Stored draft", saved: true }),
    });

    const savedButton = screen.getByRole("button", { name: "Saved" });
    expect(savedButton.getAttribute("aria-pressed")).toBe("true");
    fireEvent.click(savedButton);
    expect(
      (await screen.findByRole("status", { name: "Prep Bank practice updates" })).textContent,
    ).toBe("Question removed from saved.");
    expect(putCalls()[1]?.[1]).toEqual({
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ rating: "needs-practice", answerDraft: "Stored draft", saved: false }),
    });
    expect(screen.getByRole("button", { name: "Save question" }).getAttribute("aria-pressed")).toBe(
      "false",
    );

    fireEvent.click(screen.getByRole("button", { name: "Save question" }));
    expect(
      (await screen.findByRole("alert")).textContent,
    ).toBe("Couldn't update saved questions. Try again.");
    expect(screen.getByRole("button", { name: "Save question" }).getAttribute("aria-pressed")).toBe(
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
    const needsPractice = screen.getByRole("button", { name: "Needs practice" });
    const gotIt = screen.getByRole("button", { name: "Got it" });
    expect(needsPractice.getAttribute("aria-pressed")).toBe("false");
    expect(gotIt.getAttribute("aria-pressed")).toBe("false");
    expect(screen.queryByRole("button", { name: "Clear rating" })).toBeNull();
    expect(needsPractice.className).toContain("min-h-11");

    fireEvent.click(needsPractice);
    expect(
      (await screen.findByRole("status", { name: "Prep Bank practice updates" })).textContent,
    ).toBe("Saved rating: Needs practice. Status: Needs review.");
    expect(screen.getByRole("region", { name: "Model answer" })).toBeTruthy();
    expect(screen.getAllByText("Needs review").length).toBeGreaterThan(0);
    expect(screen.getByRole("button", { name: "Needs practice" }).getAttribute("aria-pressed")).toBe(
      "true",
    );
    expect(putCalls()[0]?.[1]).toEqual({
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ rating: "needs-practice", answerDraft: "Stored draft", saved: true }),
    });

    fireEvent.click(screen.getByRole("button", { name: "Needs practice" }));
    expect(putCalls()).toHaveLength(1);

    fireEvent.click(screen.getByRole("button", { name: "Got it" }));
    expect(
      (await screen.findByRole("status", { name: "Prep Bank practice updates" })).textContent,
    ).toBe("Saved rating: Got it. Status: Strong.");
    expect(screen.getAllByText("Strong").length).toBeGreaterThan(0);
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
      if (path.startsWith(`${progressPath}/`) && init?.method === "PUT") {
        putAttempt += 1;
        return putAttempt === 1 ? pendingPut.promise : pendingRetry.promise;
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    expect(screen.getAllByText("Strong").length).toBeGreaterThan(0);

    fireEvent.click(screen.getByRole("button", { name: "Needs practice" }));
    expect((screen.getByRole("button", { name: "Saving…" }) as HTMLButtonElement).disabled).toBe(
      true,
    );
    expect(
      (screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement).disabled,
    ).toBe(true);
    expect(
      (screen.getByRole("button", { name: "Saved" }) as HTMLButtonElement).disabled,
    ).toBe(true);
    expect(
      (screen.getByRole("button", { name: "Needs practice" }) as HTMLButtonElement).disabled,
    ).toBe(true);
    expect((screen.getByRole("button", { name: "Got it" }) as HTMLButtonElement).disabled).toBe(true);

    await act(async () => {
      pendingPut.reject(new Error("offline"));
    });
    expect(
      (await screen.findByRole("alert")).textContent,
    ).toBe("Couldn't save your rating. Try again.");
    expect(screen.getAllByText("Strong").length).toBeGreaterThan(0);
    expect(screen.getByRole("button", { name: "Got it" }).getAttribute("aria-pressed")).toBe("true");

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

    expect(screen.getByRole("button", { name: "All statuses (3)" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Not practiced (1)" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Needs review (1)" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Strong (1)" })).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Needs review (1)" }));
    expect(screen.getByText("Showing 1 of 3 questions for AI Engineer.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Needs review (1)" }).getAttribute("aria-pressed")).toBe(
      "true",
    );
    expect(screen.getByRole("button", { name: /1\. Explain how tokens/ })).toBeTruthy();
    expect(screen.queryByRole("button", { name: /2\. Debug a request/ })).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Saved only" }));
    expect(screen.getByRole("button", { name: "Saved only" }).getAttribute("aria-pressed")).toBe(
      "true",
    );
    expect(screen.getByRole("button", { name: "All statuses (1)" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Not practiced (0)" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Needs review (1)" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Strong (0)" })).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Saved only" }));
    fireEvent.click(screen.getByRole("button", { name: "All statuses (3)" }));
    fireEvent.click(screen.getByRole("button", { name: "Mid (1)" }));
    expect(screen.getByRole("button", { name: "All statuses (1)" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Strong (1)" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Not practiced (0)" })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "All levels (3)" }));
    fireEvent.change(screen.getByLabelText("Competency"), {
      target: { value: "ai.rag-ingestion-chunking" },
    });
    expect(screen.getByRole("button", { name: "All statuses (1)" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Not practiced (1)" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Strong (0)" })).toBeTruthy();
  });

  it("shows the empty-filter copy when filters exclude every question", async () => {
    mockProgressGet([]);
    renderPanel();
    await waitReady();
    fireEvent.click(screen.getByRole("button", { name: "Strong (0)" }));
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
      if (path.startsWith(`${progressPath}/`) && init?.method === "PUT") {
        savedRows = [rows[0], updatedRow, rows[2]];
        return updatedRow;
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();
    expect(screen.getByRole("button", { name: "Needs review (1)" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Strong (1)" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Not practiced (1)" })).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: /2\. Debug a request/ }));
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    expect(screen.getByRole("region", { name: "Model answer" })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Needs practice" }));
    await waitFor(() =>
      expect(screen.getByRole("button", { name: "Needs review (2)" })).toBeTruthy(),
    );
    expect(screen.getByRole("button", { name: "Strong (1)" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Not practiced (0)" })).toBeTruthy();
    expect(screen.getByRole("region", { name: "Model answer" })).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Needs review (2)" }));
    expect(screen.queryByRole("region", { name: "Model answer" })).toBeNull();
    expect(screen.getByRole("button", { name: "Needs review (2)" }).getAttribute("aria-pressed")).toBe(
      "true",
    );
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
      if (path.startsWith(`${progressPath}/`) && init?.method === "PUT") {
        savedRows = [rows[0], cleared, rows[2]];
        return cleared;
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderPanel();
    await waitReady();

    fireEvent.click(screen.getByRole("button", { name: "Needs review (2)" }));
    expect(
      screen.getByRole("heading", {
        level: 3,
        name: "Debug a request that overflows the context window.",
      }),
    ).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Reveal model answer" }));
    expect(screen.getByRole("region", { name: "Model answer" })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Clear rating" }));
    await waitFor(() =>
      expect(screen.getByRole("button", { name: "Needs review (1)" })).toBeTruthy(),
    );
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
    fireEvent.click(screen.getByRole("button", { name: "All levels (3)" }));
    fireEvent.change(screen.getByLabelText("Competency"), {
      target: { value: "ai.llm-mechanics" },
    });
    fireEvent.click(screen.getByRole("button", { name: "All statuses (2)" }));
    fireEvent.click(screen.getByRole("button", { name: "Saved only" }));
    fireEvent.click(screen.getByRole("button", { name: "Saved only" }));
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
    expect(calls).toBe(2);
    expect(
      (screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement).value,
    ).toBe("Stored per mount 2");
    expect(screen.queryByRole("region", { name: "Model answer" })).toBeNull();
  });
});
