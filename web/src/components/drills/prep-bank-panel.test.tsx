// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import type { PrepBank } from "@/lib/prep-bank/types";

import { PrepBankPanel } from "./prep-bank-panel";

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

afterEach(cleanup);

describe("PrepBankPanel", () => {
  it("renders every question, filters by level and competency, and reveals answer, rubric and source", () => {
    render(
      <PrepBankPanel
        profileName="AI Engineer"
        bank={bank}
        loading={false}
        error={null}
        onRetry={() => undefined}
      />,
    );

    expect(
      screen.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeTruthy();
    expect(screen.getByText(/3 questions across 2 competencies/)).toBeTruthy();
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

  it("renders the revealed model answer as safe Markdown with code blocks and no raw HTML", () => {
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
    const { container } = render(
      <PrepBankPanel
        profileName="AI Engineer"
        bank={markdownBank}
        loading={false}
        error={null}
        onRetry={() => undefined}
      />,
    );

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

  it("hides a revealed answer when selecting another question and when returning to the first", () => {
    render(
      <PrepBankPanel
        profileName="AI Engineer"
        bank={bank}
        loading={false}
        error={null}
        onRetry={() => undefined}
      />,
    );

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

  it("hides a revealed answer when filters change", () => {
    render(
      <PrepBankPanel
        profileName="AI Engineer"
        bank={bank}
        loading={false}
        error={null}
        onRetry={() => undefined}
      />,
    );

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

  it("shows loading, error with retry and empty states", () => {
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
    expect(screen.getByText("No prep questions are available for this Career Profile yet.")).toBeTruthy();
  });

  it("applies valid initial competency and question once and exposes the anchor", () => {
    const applied = vi.fn();
    render(
      <PrepBankPanel
        profileName="AI Engineer"
        bank={bank}
        loading={false}
        error={null}
        onRetry={() => undefined}
        initialCompetencyKey="ai.rag-ingestion-chunking"
        initialQuestionId="ai-engineer:ai.rag-ingestion-chunking:senior:1"
        onInitialPrefillApplied={applied}
      />,
    );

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

  it("falls back to all competencies and the first question for unknown initial values", () => {
    const applied = vi.fn();
    render(
      <PrepBankPanel
        profileName="AI Engineer"
        bank={bank}
        loading={false}
        error={null}
        onRetry={() => undefined}
        initialCompetencyKey="missing.competency"
        initialQuestionId="missing-question"
        onInitialPrefillApplied={applied}
      />,
    );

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
});
