// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { CareerProfileRubricStudy } from "@/lib/career-profiles/types";
import type { Star } from "@/lib/interviews/types";
import type {
  PracticeDrillEvaluation,
  PracticeDrillView,
} from "@/lib/practice/types";

import { PracticeDrillRoom } from "./practice-drill-room";

const replace = vi.fn();

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace, push: vi.fn(), refresh: vi.fn() }),
}));

vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  invalidateBootstrap: vi.fn(),
}));

const apiFetchMock = vi.mocked(apiFetch);
const generatedAnswerId = "00000000-0000-4000-8000-000000000001";

function evaluation(overrides: Partial<PracticeDrillEvaluation> = {}): PracticeDrillEvaluation {
  return {
    dimensions: [
      {
        key: "technical_accuracy",
        displayName: "Technical Accuracy",
        score: 8,
        assessed: true,
        evidence: "New evidence.",
      },
    ],
    strengths: ["Clearer"],
    weaknesses: ["Still vague"],
    improvedAnswer: "New improved answer.",
    ...overrides,
  };
}

function originalEvaluation(): PracticeDrillEvaluation {
  return {
    dimensions: [
      {
        key: "technical_accuracy",
        displayName: "Technical Accuracy",
        score: 5,
        assessed: true,
        evidence: "Old evidence.",
      },
    ],
    strengths: ["Old strength"],
    weaknesses: ["Old weakness"],
    improvedAnswer: "Old improved answer.",
  };
}

function drill(overrides: Partial<PracticeDrillView> = {}): PracticeDrillView {
  return {
    id: "drill-1",
    status: "ready",
    sourceKind: "interview",
    sourceInterviewId: "interview-1",
    sourceTurnId: "turn-1",
    sourcePrepBriefId: null,
    sourceQuestionIndex: null,
    sourceJobDescriptionId: null,
    sourceJobInterviewId: null,
    sourceJobInterviewQuestionId: null,
    sourceInterviewTitle: "Senior .NET Engineer",
    careerProfileKey: "dotnet-backend-engineer",
    careerProfileDisplayName: ".NET Backend Engineer",
    profileVersionNumber: 2,
    competencyKey: "dotnet.async-concurrency",
    competencyDisplayName: "Async and concurrency",
    question: "How do you prevent deadlocks?",
    questionType: "concept",
    targetLevel: "senior",
    judgedLevel: "senior",
    answer: null,
    answerId: null,
    answeredAt: null,
    evaluatedAt: null,
    evaluation: null,
    original: null,
    createdAt: "2026-12-16T00:00:00Z",
    updatedAt: "2026-12-16T00:00:00Z",
    ...overrides,
  };
}

function answeredDrill(overrides: Partial<PracticeDrillView> = {}): PracticeDrillView {
  return drill({
    status: "answered",
    answer: "New answer.",
    answerId: generatedAnswerId,
    answeredAt: "2026-12-16T00:01:00Z",
    ...overrides,
  });
}

function evaluatedDrill(overrides: Partial<PracticeDrillView> = {}): PracticeDrillView {
  return drill({
    status: "evaluated",
    answer: "New answer.",
    answerId: generatedAnswerId,
    answeredAt: "2026-12-16T00:01:00Z",
    evaluatedAt: "2026-12-16T00:01:05Z",
    evaluation: evaluation(),
    original: { answer: "Old answer.", evaluation: originalEvaluation() },
    ...overrides,
  });
}

function comparedDrill(): PracticeDrillView {
  return evaluatedDrill({
    evaluation: {
      dimensions: [
        {
          key: "technical_accuracy",
          displayName: "Technical Accuracy",
          score: 8,
          assessed: true,
          evidence: "New evidence.",
        },
        {
          key: "depth_of_knowledge",
          displayName: "Depth of Knowledge",
          score: 4,
          assessed: true,
          evidence: "New depth.",
        },
        {
          key: "leadership",
          displayName: "Leadership",
          score: null,
          assessed: false,
          evidence: "",
        },
        {
          key: "testing",
          displayName: "Testing",
          score: 4,
          assessed: true,
          evidence: "New testing.",
        },
      ],
      strengths: ["Clearer"],
      weaknesses: ["Still vague"],
      improvedAnswer: "New improved answer.",
    },
    original: {
      answer: "Old answer.",
      evaluation: {
        dimensions: [
          {
            key: "technical_accuracy",
            displayName: "Technical Accuracy",
            score: 5,
            assessed: true,
            evidence: "Old evidence.",
          },
          {
            key: "depth_of_knowledge",
            displayName: "Depth of Knowledge",
            score: 4,
            assessed: true,
            evidence: "Old depth.",
          },
          {
            key: "delivery",
            displayName: "Delivery",
            score: 6,
            assessed: true,
            evidence: "Old delivery.",
          },
          {
            key: "testing",
            displayName: "Testing",
            score: 7,
            assessed: true,
            evidence: "Old testing.",
          },
        ],
        strengths: ["Old strength"],
        weaknesses: ["Old weakness"],
        improvedAnswer: "Old improved answer.",
      },
    },
  });
}

function rubricFixture(): CareerProfileRubricStudy {
  return {
    key: "dotnet-backend-engineer",
    version: 2,
    rubricVersion: "1",
    dimensions: [
      { key: "technical_accuracy", displayName: "Technical Accuracy" },
      { key: "depth_of_knowledge", displayName: "Depth of Knowledge" },
      { key: "leadership", displayName: "Leadership" },
      { key: "delivery", displayName: "Delivery" },
      { key: "testing", displayName: "Testing" },
    ].map(({ key, displayName }) => ({
      key,
      displayName,
      weight: 0.2,
      evidenceRequirement: "",
      anchors: [
        { band: "1-2", description: "Basic." },
        { band: "3-4", description: "Developing." },
        { band: "5-6", description: "Solid." },
        { band: "7-8", description: "Strong." },
        { band: "9-10", description: "Exceptional." },
      ],
    })),
  };
}

beforeEach(() => {
  apiFetchMock.mockReset();
  replace.mockReset();
  vi.spyOn(globalThis.crypto, "randomUUID").mockReturnValue(
    generatedAnswerId as ReturnType<typeof crypto.randomUUID>,
  );
});

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("PracticeDrillRoom", () => {
  it("shows_the_compact_ai_notice_when_ai_is_blocked", () => {
  const { container } = render(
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
      <PracticeDrillRoom initialDrill={drill()} />
    </AiAccessProvider>,
  );

  const notice = container.querySelector('[data-feature="practice"]') as HTMLElement;
  expect(notice).toBeTruthy();
  expect(notice.textContent).toContain("AI features need your own Gemini API key.");
  expect(notice.textContent).not.toContain("You're in limited mode");
  expect(
    within(notice).getByRole("link", { name: "Add Gemini API key" }).getAttribute("href"),
  ).toBe("/settings#gemini-key");
  expect(within(notice).queryByRole("link", { name: "Get a Gemini API key" })).toBeNull();
});

it("ready_state_shows_question_and_hides_original_answer_and_improved_answer", () => {    render(
      <PracticeDrillRoom
        initialDrill={drill({
          targetLevel: "ai_assessed",
          judgedLevel: "mid",
          original: { answer: "Old answer.", evaluation: originalEvaluation() },
        })}
      />,
    );

    expect(screen.getByRole("heading", { name: "Practice drill" })).toBeTruthy();
    expect(screen.getByText("Senior .NET Engineer")).toBeTruthy();
    expect(screen.getByText(".NET Backend Engineer")).toBeTruthy();
    expect(screen.getByText("Async and concurrency")).toBeTruthy();
    expect(screen.getByText("Target: AI-assessed")).toBeTruthy();
    expect(screen.getByText("Judged at: Mid-level")).toBeTruthy();
    expect(screen.getByText("How do you prevent deadlocks?")).toBeTruthy();
    expect(screen.getByLabelText("Your answer")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Send answer" })).toBeTruthy();
    expect(screen.queryByText("Old answer.")).toBeNull();
    expect(screen.queryByText("Old improved answer.")).toBeNull();
    expect(screen.queryByText("Old strength")).toBeNull();
    expect(screen.queryByText("Old weakness")).toBeNull();
    expect(screen.queryByText("Your submitted answer")).toBeNull();
    expect(screen.getByRole("link", { name: "Back to report" }).getAttribute("href")).toBe(
      "/interviews/interview-1#report-questions",
    );
  });

  it("labels the question card and offers a closed first-answer review in the ready state", () => {
    render(
      <PracticeDrillRoom
        rubric={rubricFixture()}
        initialDrill={drill({
          original: {
            answer: "Old answer.",
            evaluation: {
              ...originalEvaluation(),
              dimensions: [
                {
                  key: "technical_accuracy",
                  displayName: "Technical Accuracy",
                  score: 5,
                  assessed: true,
                  evidence: "Old evidence.",
                },
                {
                  key: "testing",
                  displayName: "Testing",
                  score: 3,
                  assessed: true,
                  evidence: "Old testing.",
                },
                {
                  key: "leadership",
                  displayName: "Leadership",
                  score: null,
                  assessed: false,
                  evidence: "",
                },
                {
                  key: "delivery",
                  displayName: "Delivery",
                  score: 8,
                  assessed: true,
                  evidence: "Old delivery.",
                },
              ],
            },
          },
        })}
      />,
    );

    expect(screen.getByText("Interview question")).toBeTruthy();
    const summary = screen.getByText("Your first answer and what to improve");
    const details = summary.closest("details") as HTMLDetailsElement;
    expect(details.open).toBe(false);
    expect(screen.queryByText("Old answer.")).toBeNull();
    expect(
      summary.compareDocumentPosition(screen.getByLabelText("Your answer")) &
        Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();

    details.open = true;
    fireEvent(details, new Event("toggle"));

    expect(screen.getByText("Old answer.")).toBeTruthy();
    expect(screen.getByText("Old weakness")).toBeTruthy();
    const focus = screen.getByRole("heading", { name: "Rubric focus" }).parentElement as HTMLElement;
    const focusItems = within(focus).getAllByRole("listitem").map((item) => item.textContent);
    expect(focusItems).toEqual([
      "Testing · first score 3.0To reach band 5-6: Solid.",
      "Technical Accuracy · first score 5.0To reach band 7-8: Strong.",
    ]);
    expect(screen.queryByText("Old improved answer.")).toBeNull();
    expect(screen.queryByText("Old strength")).toBeNull();
  });

  it("shows the first answer and what to improve from the API's ready payload, which withholds the stronger answer", () => {
    // GET /practice-drills/{id} returns `original` in the ready state with improvedAnswer "".
    render(
      <PracticeDrillRoom
        initialDrill={drill({
          status: "ready",
          original: { answer: "Old answer.", evaluation: { ...originalEvaluation(), improvedAnswer: "" } },
        })}
      />,
    );
    const details = screen
      .getByText("Your first answer and what to improve")
      .closest("details") as HTMLDetailsElement;
    details.open = true;
    fireEvent(details, new Event("toggle"));
    expect(screen.getByText("Old answer.")).toBeTruthy();
    expect(screen.getByRole("heading", { name: "What to improve" })).toBeTruthy();
    expect(screen.getByText("Old weakness")).toBeTruthy();
    expect(screen.queryByText(/Stronger answer/)).toBeNull();
  });

  it("omits the first-answer review when the drill has no original answer", () => {
    render(<PracticeDrillRoom initialDrill={drill({ original: null })} />);
    expect(screen.queryByText("Your first answer and what to improve")).toBeNull();
  });

  it("shows the Gemini tier note beside the AI action, not as a page banner", () => {
    const { container } = render(
      <AiAccessProvider
        initialAiAccess={{
          keyState: "active",
          keySource: "personal",
          maskedKey: null,
          tier: "free",
          limitedMode: false,
          aiAvailable: true,
        }}
        initialAiConsentState="current"
      >
        <PracticeDrillRoom initialDrill={drill()} />
      </AiAccessProvider>,
    );
    const tier = screen.getByText("Gemini key is on the free tier");
    const send = screen.getByRole("button", { name: "Send answer" });
    expect(send.compareDocumentPosition(tier) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    const question = screen.getByText("Interview question");
    expect(question.compareDocumentPosition(tier) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(container.querySelectorAll("details")).toHaveLength(1);
  });

  it("renders the practice drill question with inline code and no raw backticks", () => {
    render(
      <PracticeDrillRoom
        initialDrill={drill({
          question: "How does `async/await` handle `Task<T>`?",
        })}
      />,
    );

    const code = screen.getByText("async/await", { selector: "code" });
    const question = code.closest("p");
    expect(question?.textContent).toBe("How does async/await handle Task<T>?");
    expect(question?.textContent).not.toContain("`");
    expect([...question!.querySelectorAll("code")].map((node) => node.textContent)).toEqual([
      "async/await",
      "Task<T>",
    ]);
  });

  it("submit_posts_answer_with_generated_id_then_shows_before_after", async () => {
    apiFetchMock.mockResolvedValueOnce(comparedDrill());
    render(<PracticeDrillRoom initialDrill={drill()} />);
    fireEvent.change(screen.getByLabelText("Your answer"), {
      target: { value: "New answer." },
    });

    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/practice-drills/drill-1/answers", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ answerId: generatedAnswerId, text: "New answer." }),
      }),
    );
    await waitFor(() => expect(screen.getByText("Before and after")).toBeTruthy());
    const comparison = screen.getByRole("list", { name: "Dimension comparison" });
    const rows = within(comparison).getAllByRole("listitem");
    const rowFor = (name: string) => {
      const row = rows.find((item) => within(item).queryByText(name) !== null);
      expect(row).toBeTruthy();
      return row!;
    };

    const technical = rowFor("Technical Accuracy");
    expect(within(technical).getByText("5.0")).toBeTruthy();
    expect(within(technical).getByText("8.0")).toBeTruthy();
    expect(within(technical).getByText("+3")).toBeTruthy();

    const depth = rowFor("Depth of Knowledge");
    expect(within(depth).getAllByText("4.0")).toHaveLength(2);
    expect(within(depth).getByText("0")).toBeTruthy();

    const leadership = rowFor("Leadership");
    expect(within(leadership).getAllByText("Not assessed")).toHaveLength(2);
    expect(within(leadership).getByText("Not comparable")).toBeTruthy();

    const delivery = rowFor("Delivery");
    expect(within(delivery).getByText("6.0")).toBeTruthy();
    expect(within(delivery).getByText("Not assessed")).toBeTruthy();
    expect(within(delivery).getByText("Not comparable")).toBeTruthy();

    const testing = rowFor("Testing");
    expect(within(testing).getByText("7.0")).toBeTruthy();
    expect(within(testing).getByText("4.0")).toBeTruthy();
    expect(within(testing).getByText("-3")).toBeTruthy();
    expect(screen.getByText("Old answer.", { selector: "p" })).toBeTruthy();
    expect(screen.getByText("New answer.", { selector: "p" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "What worked" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "What to improve" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Stronger answer" })).toBeTruthy();
    expect(screen.getByText("New improved answer.")).toBeTruthy();
    expect(screen.getByRole("link", { name: "Back to report" }).getAttribute("href")).toBe(
      "/interviews/interview-1#report-questions",
    );
  });

  it("before_and_after_shows_new_answer_diff", () => {
    const base = comparedDrill();
    render(
      <PracticeDrillRoom
        initialDrill={{
          ...base,
          answer: "New answer. Shared.",
          original: { ...base.original!, answer: "Old answer. Shared." },
        }}
      />,
    );

    const diff = screen.getByRole("region", { name: "What the new answer adds" });
    expect(
      within(diff).getByRole("heading", { level: 4, name: "What the new answer adds" }),
    ).toBeTruthy();
    const changes = within(diff).getByRole("list", { name: "Answer changes" });
    expect(within(changes).getByText("Changed")).toBeTruthy();
    expect(within(changes).getByText("First answer:")).toBeTruthy();
    expect(within(changes).getByText("New answer:")).toBeTruthy();
    expect(within(changes).getByText("Old answer.").tagName).toBe("SPAN");
    expect(within(changes).getByText("New answer.", { selector: "span" }).tagName).toBe("SPAN");
    expect(changes.querySelector("del, ins")).toBeNull();
    const points = within(diff).getByRole("list", { name: "Added points" });
    expect(within(points).getByText("New answer.")).toBeTruthy();
    expect((screen.getByText("Full comparison").closest("details") as HTMLDetailsElement).open).toBe(
      false,
    );
    expect(screen.getByRole("heading", { name: "First answer" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "New answer" })).toBeTruthy();
  });

  it("standalone_evaluated_drill_shows_stronger_answer_diff", () => {
    render(
      <PracticeDrillRoom
        initialDrill={evaluatedDrill({
          original: null,
          answer: "Keep this. New answer.",
          evaluation: evaluation({ improvedAnswer: "Keep this. New improved answer." }),
        })}
      />,
    );

    const strongerHeading = screen.getByRole("heading", { name: "Stronger answer" });
    const diff = screen.getByRole("region", { name: "What the stronger answer adds" });
    expect(
      strongerHeading.compareDocumentPosition(diff) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(strongerHeading.closest("section")?.nextElementSibling).toBe(diff);
    const changes = within(diff).getByRole("list", { name: "Answer changes" });
    expect(within(changes).getByText("Changed")).toBeTruthy();
    expect(within(changes).getByText("Your answer:")).toBeTruthy();
    expect(within(changes).getByText("Stronger answer:")).toBeTruthy();
    expect(within(changes).getByText("New answer.").tagName).toBe("SPAN");
    expect(within(changes).getByText("New improved answer.").tagName).toBe("SPAN");
    expect(changes.querySelector("del, ins")).toBeNull();
    expect(screen.getByRole("list", { name: "Dimension scores" })).toBeTruthy();
  });

  it("omits_answer_diff_when_added_points_are_the_whole_new_or_stronger_answer", () => {
    const compared = render(<PracticeDrillRoom initialDrill={comparedDrill()} />);
    expect(screen.queryByRole("region", { name: "What the new answer adds" })).toBeNull();
    compared.unmount();

    render(<PracticeDrillRoom initialDrill={evaluatedDrill({ original: null })} />);
    expect(screen.queryByRole("region", { name: "What the stronger answer adds" })).toBeNull();
  });

  it("omits_answer_diff_for_empty_identical_or_punctuation_only_answers", () => {
    const punctuation = render(
      <PracticeDrillRoom
        initialDrill={evaluatedDrill({
          answer: "…",
          original: { answer: "Old answer.", evaluation: originalEvaluation() },
        })}
      />,
    );
    expect(screen.queryByRole("region", { name: "What the new answer adds" })).toBeNull();
    expect(screen.queryByRole("list", { name: "Added points" })).toBeNull();
    punctuation.unmount();

    const equal = render(
      <PracticeDrillRoom initialDrill={evaluatedDrill({ answer: "Old answer." })} />,
    );
    expect(screen.queryByRole("region", { name: "What the new answer adds" })).toBeNull();
    equal.unmount();

    const punctuationStandalone = render(
      <PracticeDrillRoom
        initialDrill={evaluatedDrill({
          original: null,
          evaluation: evaluation({ improvedAnswer: "…" }),
        })}
      />,
    );
    expect(screen.queryByRole("region", { name: "What the stronger answer adds" })).toBeNull();
    punctuationStandalone.unmount();

    render(
      <PracticeDrillRoom
        initialDrill={evaluatedDrill({ original: null, answer: "New improved answer." })}
      />,
    );
    expect(screen.queryByRole("region", { name: "What the stronger answer adds" })).toBeNull();
    expect(screen.queryByRole("list", { name: "Added points" })).toBeNull();
  });

  it("explains_rubric_bands_for_assessed_next_dimensions_in_the_comparison", () => {
    render(<PracticeDrillRoom initialDrill={comparedDrill()} rubric={rubricFixture()} />);

    const comparison = screen.getByRole("list", { name: "Dimension comparison" });
    const rows = within(comparison).getAllByRole("listitem");
    const rowFor = (name: string) => {
      const row = rows.find((item) => within(item).queryByText(name) !== null);
      expect(row).toBeTruthy();
      return row!;
    };

    const technical = rowFor("Technical Accuracy");
    expect(within(technical).getByText("Band 7-8: Strong.")).toBeTruthy();
    expect(within(technical).getByText("To reach band 9-10: Exceptional.")).toBeTruthy();

    const depth = rowFor("Depth of Knowledge");
    expect(within(depth).getByText("Band 3-4: Developing.")).toBeTruthy();
    expect(within(depth).getByText("To reach band 5-6: Solid.")).toBeTruthy();

    const leadership = rowFor("Leadership");
    expect(within(leadership).queryByText(/Rubric guidance/)).toBeNull();
    expect(leadership.querySelector('section[aria-label^="Rubric guidance for"]')).toBeNull();

    const delivery = rowFor("Delivery");
    expect(delivery.querySelector('section[aria-label^="Rubric guidance for"]')).toBeNull();

    const testing = rowFor("Testing");
    expect(within(testing).getByText("Band 3-4: Developing.")).toBeTruthy();
    expect(within(testing).getByText("To reach band 5-6: Solid.")).toBeTruthy();
  });

  it("explains_rubric_bands_for_assessed_dimensions_in_a_standalone_drill", () => {
    const standalone = evaluatedDrill({
      original: null,
      evaluation: {
        dimensions: [
          {
            key: "technical_accuracy",
            displayName: "Technical Accuracy",
            score: 8,
            assessed: true,
            evidence: "New evidence.",
          },
          {
            key: "leadership",
            displayName: "Leadership",
            score: null,
            assessed: false,
            evidence: "",
          },
        ],
        strengths: ["Clearer"],
        weaknesses: ["Still vague"],
        improvedAnswer: "New improved answer.",
      },
    });

    render(<PracticeDrillRoom initialDrill={standalone} rubric={rubricFixture()} />);

    const scores = screen.getByRole("list", { name: "Dimension scores" });
    const rows = within(scores).getAllByRole("listitem");
    const technical = rows.find((row) => within(row).queryByText("Technical Accuracy") !== null);
    expect(technical).toBeTruthy();
    expect(within(technical!).getByText("Band 7-8: Strong.")).toBeTruthy();
    expect(within(technical!).getByText("To reach band 9-10: Exceptional.")).toBeTruthy();

    const leadership = rows.find((row) => within(row).queryByText("Leadership") !== null);
    expect(leadership).toBeTruthy();
    expect(leadership!.querySelector('section[aria-label^="Rubric guidance for"]')).toBeNull();
  });

  it("adds_no_rubric_guidance_without_a_rubric_prop", () => {
    const first = render(<PracticeDrillRoom initialDrill={comparedDrill()} />);
    expect(first.container.querySelector('section[aria-label^="Rubric guidance for"]')).toBeNull();
    expect(screen.getByText("Before and after")).toBeTruthy();
    first.unmount();

    const second = render(<PracticeDrillRoom initialDrill={comparedDrill()} rubric={null} />);
    expect(second.container.querySelector('section[aria-label^="Rubric guidance for"]')).toBeNull();
    expect(screen.getByText("Before and after")).toBeTruthy();
  });

  it("submit_failure_refreshes_to_retry_state_when_answer_saved", async () => {
    apiFetchMock
      .mockRejectedValueOnce(
        new ApiError(503, "The AI provider is temporarily unavailable. Try again.", "AI_PROVIDER_TEMPORARILY_UNAVAILABLE"),
      )
      .mockResolvedValueOnce(answeredDrill())
      .mockResolvedValueOnce(evaluatedDrill());
    render(<PracticeDrillRoom initialDrill={drill()} />);
    fireEvent.change(screen.getByLabelText("Your answer"), {
      target: { value: "New answer." },
    });
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    expect((await screen.findByRole("alert")).textContent).toContain(
      "The AI provider is temporarily unavailable. Try again.",
    );
    await waitFor(() => expect(screen.getByRole("button", { name: "Retry evaluation" })).toBeTruthy());
    expect(screen.getByText("Your submitted answer")).toBeTruthy();
    expect(screen.getByText("New answer.")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenNthCalledWith(2, "/api/v1/practice-drills/drill-1");

    fireEvent.click(screen.getByRole("button", { name: "Retry evaluation" }));

    await waitFor(() => expect(screen.getByText("Before and after")).toBeTruthy());
    expect(apiFetchMock).toHaveBeenNthCalledWith(3, "/api/v1/practice-drills/drill-1/evaluate", {
      method: "POST",
    });
  });

  it("failed_retry_shows_alert_and_re_enables_action", async () => {
    apiFetchMock.mockRejectedValueOnce(new Error("boom"));
    render(<PracticeDrillRoom initialDrill={answeredDrill()} />);

    fireEvent.click(screen.getByRole("button", { name: "Retry evaluation" }));

    expect((await screen.findByRole("alert")).textContent).toContain(
      "Couldn't evaluate your answer. Retry evaluation. Try again.",
    );
    const button = screen.getByRole("button", { name: "Retry evaluation" }) as HTMLButtonElement;
    expect(button.disabled).toBe(false);
  });

  it("refresh_failure_keeps_draft_and_same_answer_id", async () => {
    apiFetchMock
      .mockRejectedValueOnce(new Error("network"))
      .mockRejectedValueOnce(new Error("refresh failed"))
      .mockResolvedValueOnce(evaluatedDrill());
    render(<PracticeDrillRoom initialDrill={drill()} />);
    fireEvent.change(screen.getByLabelText("Your answer"), {
      target: { value: "Draft answer." },
    });
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    expect((await screen.findByRole("alert")).textContent).toContain(
      "Couldn't refresh this practice drill. Your draft is kept. Try again.",
    );
    expect((screen.getByLabelText("Your answer") as HTMLTextAreaElement).value).toBe("Draft answer.");

    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));
    await waitFor(() => expect(screen.getByText("Before and after")).toBeTruthy());
    const firstPost = apiFetchMock.mock.calls[0][1]?.body;
    const secondPost = apiFetchMock.mock.calls[2][1]?.body;
    expect(firstPost).toBe(JSON.stringify({ answerId: generatedAnswerId, text: "Draft answer." }));
    expect(secondPost).toBe(firstPost);
  });

  it("refresh_shows_ready_drill_restores_form_with_draft_and_same_answer_id", async () => {
    apiFetchMock
      .mockRejectedValueOnce(new Error("network"))
      .mockResolvedValueOnce(drill())
      .mockResolvedValueOnce(evaluatedDrill());
    render(<PracticeDrillRoom initialDrill={drill()} />);
    fireEvent.change(screen.getByLabelText("Your answer"), {
      target: { value: "Draft answer." },
    });
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    expect((await screen.findByRole("alert")).textContent).toContain(
      "Couldn't submit your answer. Try again.",
    );
    expect((screen.getByLabelText("Your answer") as HTMLTextAreaElement).value).toBe("Draft answer.");

    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));
    await waitFor(() => expect(screen.getByText("Before and after")).toBeTruthy());
    expect(apiFetchMock.mock.calls[0][1]?.body).toBe(apiFetchMock.mock.calls[2][1]?.body);
  });

  it("refresh_404_replaces_form_with_error_and_history_link", async () => {
    apiFetchMock
      .mockRejectedValueOnce(new Error("network"))
      .mockRejectedValueOnce(new ApiError(404, "Practice drill not found.", "PRACTICE_DRILL_NOT_FOUND"));
    render(<PracticeDrillRoom initialDrill={drill()} />);
    fireEvent.change(screen.getByLabelText("Your answer"), {
      target: { value: "Draft answer." },
    });
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    expect((await screen.findByRole("alert")).textContent).toContain(
      "Practice drill not found.",
    );
    expect(screen.getByRole("link", { name: "Interview History" }).getAttribute("href")).toBe(
      "/interviews",
    );
    expect(screen.queryByRole("button", { name: "Send answer" })).toBeNull();
    expect(screen.queryByLabelText("Your answer")).toBeNull();
  });

  it("submit_button_busy_blocks_duplicate_clicks", async () => {
    apiFetchMock.mockImplementationOnce(() => new Promise(() => undefined));
    render(<PracticeDrillRoom initialDrill={drill()} />);
    fireEvent.change(screen.getByLabelText("Your answer"), {
      target: { value: "New answer." },
    });
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    await waitFor(() => expect(screen.getByRole("button", { name: "Sending…" })).toBeTruthy());
    const pending = screen.getByRole("button", { name: "Sending…" }) as HTMLButtonElement;
    expect(pending.disabled).toBe(true);
    expect(pending.getAttribute("aria-busy")).toBe("true");
    fireEvent.click(pending);
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
  });

  it("retry_evaluation_busy_blocks_duplicate_clicks", async () => {
    apiFetchMock.mockImplementationOnce(() => new Promise(() => undefined));
    render(<PracticeDrillRoom initialDrill={answeredDrill()} />);
    fireEvent.click(screen.getByRole("button", { name: "Retry evaluation" }));

    await waitFor(() => expect(screen.getByRole("button", { name: "Evaluating…" })).toBeTruthy());
    const pending = screen.getByRole("button", { name: "Evaluating…" }) as HTMLButtonElement;
    expect(pending.disabled).toBe(true);
    expect(pending.getAttribute("aria-busy")).toBe("true");
    fireEvent.click(pending);
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
  });

  it("try_again_busy_blocks_duplicate_clicks", async () => {
    apiFetchMock.mockImplementationOnce(() => new Promise(() => undefined));
    render(<PracticeDrillRoom initialDrill={evaluatedDrill()} />);
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));

    await waitFor(() => expect(screen.getByRole("button", { name: "Starting…" })).toBeTruthy());
    const pending = screen.getByRole("button", { name: "Starting…" }) as HTMLButtonElement;
    expect(pending.disabled).toBe(true);
    expect(pending.getAttribute("aria-busy")).toBe("true");
    fireEvent.click(pending);
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
  });

  it("try_again_creates_new_drill_and_replaces_route", async () => {
    apiFetchMock.mockResolvedValueOnce({ ...evaluatedDrill(), id: "drill-2" });
    render(<PracticeDrillRoom initialDrill={evaluatedDrill()} />);

    fireEvent.click(screen.getByRole("button", { name: "Try again" }));

    await waitFor(() => expect(replace).toHaveBeenCalledWith("/practice/drill-2"));
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/interviews/interview-1/turns/turn-1/practice-drills",
      { method: "POST" },
    );
  });

  it("try_again_failure_shows_fallback_and_stays", async () => {
    apiFetchMock.mockRejectedValueOnce(new Error("offline"));
    render(<PracticeDrillRoom initialDrill={evaluatedDrill()} />);

    fireEvent.click(screen.getByRole("button", { name: "Try again" }));

    expect((await screen.findByRole("alert")).textContent).toContain(
      "Couldn't start another practice drill. Try again.",
    );
    expect(replace).not.toHaveBeenCalled();
    expect((screen.getByRole("button", { name: "Try again" }) as HTMLButtonElement).disabled).toBe(
      false,
    );
  });

  it("action_404s_show_history_link", async () => {
    apiFetchMock.mockRejectedValueOnce(
      new ApiError(404, "Practice drill not found.", "PRACTICE_DRILL_NOT_FOUND"),
    );
    render(<PracticeDrillRoom initialDrill={answeredDrill()} />);
    fireEvent.click(screen.getByRole("button", { name: "Retry evaluation" }));
    expect((await screen.findByRole("alert")).textContent).toContain("Practice drill not found.");
    expect(screen.getByRole("link", { name: "Interview History" }).getAttribute("href")).toBe(
      "/interviews",
    );
    expect(screen.queryByRole("button", { name: "Retry evaluation" })).toBeNull();

    cleanup();
    apiFetchMock.mockRejectedValueOnce(
      new ApiError(404, "Practice drill not found.", "PRACTICE_DRILL_NOT_FOUND"),
    );
    render(<PracticeDrillRoom initialDrill={evaluatedDrill()} />);
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect((await screen.findByRole("alert")).textContent).toContain("Practice drill not found.");
    expect(screen.getByRole("link", { name: "Interview History" }).getAttribute("href")).toBe(
      "/interviews",
    );
    expect(screen.queryByRole("button", { name: "Try again" })).toBeNull();

    cleanup();
    apiFetchMock.mockRejectedValueOnce(
      new ApiError(404, "Practice drill not found.", "PRACTICE_DRILL_NOT_FOUND"),
    );
    render(<PracticeDrillRoom initialDrill={drill()} />);
    fireEvent.change(screen.getByLabelText("Your answer"), {
      target: { value: "Draft answer." },
    });
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));
    expect((await screen.findByRole("alert")).textContent).toContain("Practice drill not found.");
    expect(screen.getByRole("link", { name: "Interview History" }).getAttribute("href")).toBe(
      "/interviews",
    );
    expect(screen.queryByRole("button", { name: "Send answer" })).toBeNull();
    expect(screen.queryByLabelText("Your answer")).toBeNull();
  });

  it("prep_brief_drill_shows_brief_back_link_and_ready_context", () => {
    render(
      <PracticeDrillRoom
        initialDrill={drill({
          sourceKind: "prep_brief",
          sourceInterviewId: null,
          sourceTurnId: null,
          sourcePrepBriefId: "brief-1",
          sourceQuestionIndex: 1,
          sourceJobDescriptionId: "job-1",
          sourceInterviewTitle: "Backend Engineer",
          competencyDisplayName: "Prep brief question",
          targetLevel: "ai_assessed",
          judgedLevel: "mid",
          question: "Tell me about a conflict.",
        })}
      />,
    );

    expect(screen.getByRole("link", { name: "Back to prep brief" }).getAttribute("href")).toBe(
      "/job-descriptions/job-1#prep-brief",
    );
    expect(screen.queryByRole("link", { name: "Back to report" })).toBeNull();
    expect(screen.getByText("Target: AI-assessed")).toBeTruthy();
    expect(screen.getByText("Judged at: Mid-level")).toBeTruthy();
    expect(screen.getByText("Prep brief question")).toBeTruthy();
    expect(screen.getByText("Tell me about a conflict.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Send answer" })).toBeTruthy();
    expect(screen.queryByText("Old answer.")).toBeNull();
    expect(screen.queryByText("Old improved answer.")).toBeNull();
  });

  it("evaluated_drill_without_original_shows_single_answer_feedback_without_before_after", () => {
    render(
      <PracticeDrillRoom
        initialDrill={evaluatedDrill({
          original: null,
          evaluation: {
            ...evaluation(),
            dimensions: [
              ...evaluation().dimensions,
              {
                key: "leadership",
                displayName: "Leadership",
                score: null,
                assessed: false,
                evidence: "",
              },
            ],
          },
        })}
      />,
    );

    expect(screen.queryByText("Before and after")).toBeNull();
    expect(screen.getByRole("heading", { name: "Your answer" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Dimension scores" })).toBeTruthy();
    const scores = screen.getByRole("list", { name: "Dimension scores" });
    expect(within(scores).getByText("Technical Accuracy")).toBeTruthy();
    expect(within(scores).getByText("Score: 8.0")).toBeTruthy();
    expect(within(scores).getByText("Leadership")).toBeTruthy();
    expect(within(scores).getByText("Score: Not assessed")).toBeTruthy();
    expect(within(scores).getByText("New evidence.")).toBeTruthy();
    expect(screen.getByText("New answer.", { selector: "p" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "What worked" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "What to improve" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Stronger answer" })).toBeTruthy();
  });

  it("prep_brief_try_again_posts_brief_question_route", async () => {
    const briefDrill = evaluatedDrill({
      sourceKind: "prep_brief",
      sourceInterviewId: null,
      sourceTurnId: null,
      sourcePrepBriefId: "brief-1",
      sourceQuestionIndex: 1,
      sourceJobDescriptionId: "job-1",
      original: null,
    });
    apiFetchMock.mockResolvedValueOnce({ ...briefDrill, id: "drill-2" });
    render(<PracticeDrillRoom initialDrill={briefDrill} />);

    fireEvent.click(screen.getByRole("button", { name: "Try again" }));

    await waitFor(() => expect(replace).toHaveBeenCalledWith("/practice/drill-2"));
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/prep-briefs/brief-1/practice-drills", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ questionIndex: 1 }),
    });
  });
});

describe("PracticeDrillRoom real question drill", () => {
  const source = {
    sourceKind: "job_interview" as const,
    sourceInterviewId: null,
    sourceTurnId: null,
    sourceJobInterviewId: "row-1",
    sourceJobInterviewQuestionId: "q-1",
    sourceInterviewTitle: "Real interview question",
    original: null,
  };

  it("links_back_to_the_interview_record", () => {
    render(<PracticeDrillRoom initialDrill={drill(source)} />);

    expect(
      screen.getByRole("link", { name: "Back to interview record" }).getAttribute("href"),
    ).toBe("/job-interviews/row-1/record");
    expect(screen.queryByRole("link", { name: "Back to report" })).toBeNull();
  });

  it("tries_again_with_the_question_route", async () => {
    const done = evaluatedDrill(source);
    apiFetchMock.mockResolvedValueOnce({ ...done, id: "drill-2" });
    render(<PracticeDrillRoom initialDrill={done} />);

    fireEvent.click(screen.getByRole("button", { name: "Try again" }));

    await waitFor(() => expect(replace).toHaveBeenCalledWith("/practice/drill-2"));
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/job-interviews/row-1/questions/q-1/practice-drills",
      { method: "POST" },
    );
  });

  it("points_a_missing_drill_to_the_record", async () => {
    apiFetchMock.mockRejectedValueOnce(
      new ApiError(404, "Practice drill not found.", "PRACTICE_DRILL_NOT_FOUND"),
    );
    render(<PracticeDrillRoom initialDrill={evaluatedDrill(source)} />);

    fireEvent.click(screen.getByRole("button", { name: "Try again" }));

    expect((await screen.findByRole("link", { name: "Interview record" })).getAttribute("href")).toBe(
      "/job-interviews/row-1/record",
    );
    expect(screen.queryByRole("link", { name: "Interview History" })).toBeNull();
  });
});

describe("PracticeDrillRoom behavioral drill", () => {
  const star: Star = {
    situation: { rating: "clear", evidence: "Named the release week." },
    task: { rating: "clear", evidence: "Named the goal." },
    action: { rating: "weak", evidence: "Steps stayed general." },
    result: { rating: "missing", evidence: "No outcome." },
    ownership: "mixed",
    measurableResult: false,
    completeness: 2.5,
  };

  it("shows_a_star_row_under_the_new_and_the_original_evaluation", () => {
    render(
      <PracticeDrillRoom
        initialDrill={evaluatedDrill({
          evaluation: evaluation({ star }),
          original: {
            answer: "Old answer.",
            evaluation: { ...originalEvaluation(), star: { ...star, ownership: "own" } },
          },
        })}
      />,
    );

    expect(screen.getAllByRole("heading", { name: "STAR structure" })).toHaveLength(2);
    expect(screen.getByText("Your own actions: Clear")).toBeTruthy();
    expect(screen.getByText("Your own actions: Partly. Say what you did yourself.")).toBeTruthy();
  });

  it("shows_the_star_row_of_the_first_answer_before_the_new_one", () => {
    render(
      <PracticeDrillRoom
        initialDrill={drill({
          questionType: "behavioral",
          original: { answer: "Old answer.", evaluation: { ...originalEvaluation(), star } },
        })}
      />,
    );

    const review = screen.getByText("Your first answer and what to improve").closest("details")!;
    review.open = true;
    fireEvent(review, new Event("toggle"));

    expect(screen.getByRole("heading", { name: "STAR structure" })).toBeTruthy();
  });

  it("warns_against_real_names_on_a_behavioral_drill", () => {
    render(<PracticeDrillRoom initialDrill={drill({ questionType: "behavioral" })} />);

    expect(screen.getByText("Do not use names of real people or companies.")).toBeTruthy();
  });

  it("shows_the_board_of_the_original_answer_read_only", () => {
    render(
      <PracticeDrillRoom
        initialDrill={drill({
          design: { title: "Order service", goal: "Design an order service." },
          originalBoard: { version: 1, nodes: [{ id: "n1", label: "Order store", kind: "database" }], links: [] },
        })}
      />,
    );

    expect(screen.getByRole("list", { name: "Components" }).textContent).toBe("Order store (Database)");
  });

  it("shows_the_design_problem_above_the_question", () => {
    render(
      <PracticeDrillRoom initialDrill={drill({ design: { title: "Order service", goal: "Design an order service." } })} />,
    );

    const title = screen.getByText("Order service");
    const question = screen.getByText("How do you prevent deadlocks?");
    expect(screen.getByText("Design an order service.")).toBeTruthy();
    expect(title.compareDocumentPosition(question) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });
});

// The opening question of a design round is a title, goal and context on their own lines.
const runOn = "Order service\n\nDesign an order service.";

it("keeps_the_line_breaks_of_a_question", () => {
  render(<PracticeDrillRoom initialDrill={drill({ question: runOn })} />);

  const shown = screen.getByText((_, element) => element?.tagName === "P" && element.textContent === runOn);
  expect(shown.classList.contains("whitespace-pre-line")).toBe(true);
});
