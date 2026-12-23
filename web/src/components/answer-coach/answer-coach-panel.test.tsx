// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import type { AiAccess } from "@/lib/api/client";
import { getBootstrap, invalidateBootstrap } from "@/lib/api/client";
import type { AnswerCoachEvaluation } from "@/lib/answer-coach/types";
import { formatManilaDate } from "@/lib/dates";

import { AnswerCoachFeedback } from "./answer-coach-feedback";
import { AnswerCoachPanel } from "./answer-coach-panel";

vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  getBootstrap: vi.fn(),
  invalidateBootstrap: vi.fn(),
}));

const getBootstrapMock = vi.mocked(getBootstrap);
const invalidateBootstrapMock = vi.mocked(invalidateBootstrap);

function evaluation(overrides: Partial<AnswerCoachEvaluation> = {}): AnswerCoachEvaluation {
  return {
    id: "evaluation-1",
    source: "prep_bank",
    profileKey: "dotnet-backend-engineer",
    profileVersion: 3,
    sourceItemId: "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
    competencyKey: "dotnet.csharp-type-system",
    competencyDisplayName: "C# type system",
    question: "Explain boxing and unboxing.",
    targetLevel: "junior",
    judgedLevel: "junior",
    answer: "Boxing allocates on the heap.",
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
          evidence: "Mentions the heap allocation.",
        },
      ],
      strengths: ["Clear explanation."],
      weaknesses: ["Misses unboxing cost."],
      improvedAnswer: "A stronger answer.",
    },
    ...overrides,
  };
}

const missingKey: AiAccess = {
  keyState: "missing",
  keySource: "none",
  maskedKey: null,
  tier: null,
  limitedMode: true,
  aiAvailable: false,
};

const defaultPanelProps = {
  evaluation: null,
  loadState: "ready" as const,
  onRetryLoad: vi.fn(),
  pending: false,
  requestError: null,
  requestDisabled: false,
  helperId: "answer-coach-helper-1",
  helperText: "Save your draft, then get AI feedback.",
  onRequest: vi.fn(),
};

beforeEach(() => {
  getBootstrapMock.mockReset();
  invalidateBootstrapMock.mockReset();
});

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("AnswerCoachFeedback", () => {
  it("renders feedback sections, scores and plain text answer", () => {
    const row = evaluation();
    render(<AnswerCoachFeedback evaluation={row} />);

    const root = screen.getByLabelText("AI answer feedback");
    expect(root.querySelector("h4")?.textContent).toBe("AI feedback");
    expect(screen.getByText(`Evaluated ${formatManilaDate(row.evaluatedAt)}`)).toBeTruthy();

    const answerSection = screen.getByLabelText("Evaluated answer");
    expect(within(answerSection).getByRole("heading", { level: 4 }).textContent).toBe(
      "Evaluated answer",
    );
    expect(answerSection.textContent).toContain(row.answer);
    expect(within(answerSection).getByText(row.answer).className).toContain("whitespace-pre-wrap");

    const scoreSection = screen.getByLabelText("Dimension scores");
    expect(within(scoreSection).getByRole("heading", { level: 4 }).textContent).toBe(
      "Dimension scores",
    );
    const item = within(scoreSection).getByRole("listitem");
    expect(within(item).getByText("Technical Accuracy")).toBeTruthy();
    expect(within(item).getByText("Score: 8.0")).toBeTruthy();
    expect(within(item).getByText("Mentions the heap allocation.")).toBeTruthy();

    const worked = screen.getByLabelText("What worked");
    expect(within(worked).getByRole("heading", { level: 4 }).textContent).toBe("What worked");
    expect(within(worked).getByRole("listitem").textContent).toBe("Clear explanation.");

    const improve = screen.getByLabelText("What to improve");
    expect(within(improve).getByRole("heading", { level: 4 }).textContent).toBe("What to improve");
    expect(within(improve).getByRole("listitem").textContent).toBe("Misses unboxing cost.");

    const stronger = screen.getByLabelText("Stronger answer");
    expect(within(stronger).getByRole("heading", { level: 4 }).textContent).toBe(
      "Stronger answer",
    );
    expect(within(stronger).getByText("A stronger answer.").className).toContain(
      "whitespace-pre-wrap",
    );
  });

  it("labels unassessed dimensions and omits blank evidence", () => {
    render(
      <AnswerCoachFeedback
        evaluation={evaluation({
          feedback: {
            dimensions: [
              {
                key: "unassessed",
                displayName: "Unassessed",
                score: null,
                assessed: false,
                evidence: "   ",
              },
            ],
            strengths: [],
            weaknesses: [],
            improvedAnswer: "",
          },
        })}
      />,
    );

    const scoreSection = screen.getByLabelText("Dimension scores");
    const item = within(scoreSection).getByRole("listitem");
    expect(within(item).getByText("Score: Not assessed")).toBeTruthy();
    expect(item.querySelector("p")).toBeNull();
  });

  it("omits empty strengths, weaknesses and punctuation-only stronger answers", () => {
    render(
      <AnswerCoachFeedback
        evaluation={evaluation({
          feedback: {
            dimensions: [
              {
                key: "technical_accuracy",
                displayName: "Technical Accuracy",
                score: 7,
                assessed: true,
                evidence: "Evidence.",
              },
            ],
            strengths: [],
            weaknesses: [],
            improvedAnswer: "  ... !?  ",
          },
        })}
      />,
    );

    expect(screen.queryByLabelText("What worked")).toBeNull();
    expect(screen.queryByLabelText("What to improve")).toBeNull();
    expect(screen.queryByLabelText("Stronger answer")).toBeNull();
  });

  it("renders markdown and HTML literally without creating links or injected elements", () => {
    const answer = "<img src=x onerror=alert(1)> **bold** [link](https://example.com)";
    const improvedAnswer = "<script>alert(1)</script> ### Heading";
    const { container } = render(
      <AnswerCoachFeedback
        evaluation={evaluation({
          answer,
          feedback: {
            dimensions: [
              {
                key: "technical_accuracy",
                displayName: "Technical Accuracy",
                score: 6,
                assessed: true,
                evidence: "Evidence.",
              },
            ],
            strengths: ["**strength**"],
            weaknesses: [],
            improvedAnswer,
          },
        })}
      />,
    );

    expect(screen.getByText(answer)).toBeTruthy();
    expect(screen.getByText(improvedAnswer)).toBeTruthy();
    expect(screen.getByText("**strength**")).toBeTruthy();
    expect(container.querySelector("a")).toBeNull();
    expect(container.querySelector("img")).toBeNull();
    expect(container.querySelector("script")).toBeNull();
    expect(container.querySelectorAll("strong").length).toBe(0);
    expect(container.textContent).not.toContain("answer-eval-6");
    expect(container.textContent).not.toContain("modelId");
  });
});

describe("AnswerCoachPanel", () => {
  it("renders the disclosure, helper, loading state and disabled request button", () => {
    render(<AnswerCoachPanel {...defaultPanelProps} loadState="loading" />);

    const panel = screen.getByLabelText("AI answer coach");
    expect(panel.querySelector("h4")?.textContent).toBe("AI answer coach");
    expect(
      screen.getByText(
        "Uses your Gemini API key and monthly AI budget. Your question, answer and rubric guidance are sent to Gemini only when you request feedback.",
      ),
    ).toBeTruthy();
    expect(screen.getByRole("status").textContent).toBe("Loading saved AI feedback.");
    const helper = document.getElementById("answer-coach-helper-1");
    expect(helper?.textContent).toBe("Save your draft, then get AI feedback.");
    expect(helper?.className).toContain("text-sm");

    const button = screen.getByRole("button", { name: "Get AI feedback" });
    expect(button.getAttribute("aria-describedby")).toBe("answer-coach-helper-1");
    expect(button.getAttribute("aria-busy")).toBe("false");
    expect(button.className).toContain("min-h-11");
    expect((button as HTMLButtonElement).disabled).toBe(true);
    expect(screen.queryByLabelText("AI answer feedback")).toBeNull();
  });

  it("renders the load error with a 44px retry control", () => {
    const onRetryLoad = vi.fn();
    render(
      <AnswerCoachPanel
        {...defaultPanelProps}
        loadState="error"
        evaluation={evaluation()}
        onRetryLoad={onRetryLoad}
      />,
    );

    const alert = screen.getByRole("alert");
    expect(alert.textContent).toBe("Couldn't load saved AI feedback. Try again.");
    const retry = screen.getByRole("button", { name: "Retry saved AI feedback" });
    expect(retry.className).toContain("min-h-11");
    fireEvent.click(retry);
    expect(onRetryLoad).toHaveBeenCalledTimes(1);
    expect(screen.queryByLabelText("AI answer feedback")).toBeNull();
  });

  it("enables the request button, calls onRequest and renders the saved feedback", () => {
    const onRequest = vi.fn();
    render(
      <AnswerCoachPanel
        {...defaultPanelProps}
        evaluation={evaluation()}
        onRequest={onRequest}
      />,
    );

    expect(screen.getByLabelText("AI answer feedback")).toBeTruthy();
    const button = screen.getByRole("button", { name: "Get new feedback" });
    expect((button as HTMLButtonElement).disabled).toBe(false);
    fireEvent.click(button);
    expect(onRequest).toHaveBeenCalledTimes(1);
    expect(screen.queryByRole("status")).toBeNull();
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("shows pending state and confirms prior feedback while a request runs", () => {
    render(
      <AnswerCoachPanel
        {...defaultPanelProps}
        evaluation={evaluation()}
        pending
      />,
    );

    const button = screen.getByRole("button", { name: "Getting feedback…" });
    expect(button.getAttribute("aria-busy")).toBe("true");
    expect((button as HTMLButtonElement).disabled).toBe(true);
    expect(screen.getByLabelText("AI answer feedback")).toBeTruthy();
  });

  it("shows the request error alert and keeps the prior feedback visible", () => {
    render(
      <AnswerCoachPanel
        {...defaultPanelProps}
        evaluation={evaluation()}
        requestError="Couldn't get AI feedback. Try again."
      />,
    );

    const alert = screen.getByRole("alert");
    expect(alert.textContent).toBe("Couldn't get AI feedback. Try again.");
    expect(screen.getByLabelText("AI answer feedback")).toBeTruthy();
  });

  it("disables the request button when requestDisabled is set", () => {
    const onRequest = vi.fn();
    render(
      <AnswerCoachPanel
        {...defaultPanelProps}
        requestDisabled
        onRequest={onRequest}
      />,
    );

    const button = screen.getByRole("button", { name: "Get AI feedback" });
    expect((button as HTMLButtonElement).disabled).toBe(true);
    fireEvent.click(button);
    expect(onRequest).not.toHaveBeenCalled();
  });

  it("shows only the title, compact limited-mode notice and saved feedback without a request button", () => {
    render(
      <AiAccessProvider initialAiAccess={missingKey} initialAiConsentState="current">
        <AnswerCoachPanel {...defaultPanelProps} evaluation={evaluation()} />
      </AiAccessProvider>,
    );

    const panel = screen.getByLabelText("AI answer coach");
    expect(within(panel).getByRole("heading", { level: 4, name: "AI answer coach" })).toBeTruthy();
    const notice = screen.getByRole("status");
    expect(notice.getAttribute("data-feature")).toBe("answer-coach");
    expect(notice.textContent).toContain("AI features need your own Gemini API key.");
    expect(within(notice).getByRole("link", { name: "Add Gemini API key" }).getAttribute("href")).toBe(
      "/settings#gemini-key",
    );
    expect(screen.queryByRole("button", { name: "Get AI feedback" })).toBeNull();
    expect(
      screen.queryByText(
        "Uses your Gemini API key and monthly AI budget. Your question, answer and rubric guidance are sent to Gemini only when you request feedback.",
      ),
    ).toBeNull();
    expect(document.getElementById("answer-coach-helper-1")).toBeNull();
    expect(screen.getByLabelText("AI answer feedback")).toBeTruthy();
  });

  it("points a consent-only compact limited-mode notice at the privacy settings section", () => {
    const activeKeyWithoutConsent: AiAccess = {
      ...missingKey,
      keyState: "active",
      keySource: "personal",
      maskedKey: "••••••••1234",
      tier: "paid",
      limitedMode: false,
    };
    render(
      <AiAccessProvider
        initialAiAccess={activeKeyWithoutConsent}
        initialAiConsentState="outdated"
      >
        <AnswerCoachPanel {...defaultPanelProps} evaluation={evaluation()} />
      </AiAccessProvider>,
    );

    const notice = screen.getByRole("status");
    expect(notice.textContent).toContain("The AI privacy notice was updated.");
    const consentLink = within(notice).getByRole("link", { name: "Review AI consent" });
    expect(consentLink.getAttribute("href")).toBe("/settings#privacy");
    expect(screen.queryByRole("link", { name: "Add Gemini API key" })).toBeNull();
    expect(screen.queryByRole("link", { name: "Accept AI consent" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Get AI feedback" })).toBeNull();
    expect(screen.getByLabelText("AI answer feedback")).toBeTruthy();
  });

  it("shows the saved feedback load error and retry button when AI is blocked and hides the loading text", () => {
    const onRetryLoad = vi.fn();
    const { unmount } = render(
      <AiAccessProvider initialAiAccess={missingKey} initialAiConsentState="current">
        <AnswerCoachPanel
          {...defaultPanelProps}
          loadState="error"
          onRetryLoad={onRetryLoad}
        />
      </AiAccessProvider>,
    );

    const panel = screen.getByLabelText("AI answer coach");
    expect(within(panel).getByRole("alert").textContent).toBe(
      "Couldn't load saved AI feedback. Try again.",
    );
    const retry = within(panel).getByRole("button", { name: "Retry saved AI feedback" });
    expect(retry.className).toContain("min-h-11");
    fireEvent.click(retry);
    expect(onRetryLoad).toHaveBeenCalledTimes(1);
    expect(screen.queryByRole("button", { name: "Get AI feedback" })).toBeNull();
    expect(within(panel).getByRole("status").textContent).toContain(
      "AI features need your own Gemini API key.",
    );

    unmount();
    render(
      <AiAccessProvider initialAiAccess={missingKey} initialAiConsentState="current">
        <AnswerCoachPanel {...defaultPanelProps} loadState="loading" />
      </AiAccessProvider>,
    );
    expect(screen.queryByText("Loading saved AI feedback.")).toBeNull();
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.queryByRole("button", { name: "Get AI feedback" })).toBeNull();
  });

  it("makes no API calls on render", () => {
    render(<AnswerCoachPanel {...defaultPanelProps} evaluation={evaluation()} />);

    expect(getBootstrapMock).not.toHaveBeenCalled();
    expect(invalidateBootstrapMock).not.toHaveBeenCalled();
  });
});
