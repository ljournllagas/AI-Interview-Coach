// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import { apiFetch } from "@/lib/api/client";
import type { CareerProfileRubricStudy } from "@/lib/career-profiles/types";
import { requestReportItemExplainer } from "@/lib/explainer/client";
import type { StudyCompetencyGuidance } from "@/lib/interviews/study-prompt";
import type {
  ComparableInterview,
  InterviewDetail,
  InterviewReportDocument,
  InterviewReportView,
  ReportDimension,
  ReportEvaluation,
  Star,
  TurnHint,
  TurnView,
} from "@/lib/interviews/types";
import { sampleInterview, sampleReport, sampleTurns } from "@/lib/sample-report/sample";

import { ReportView, explainerItemLabel, readableCompetencyKey } from "./report-view";

const push = vi.fn();

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push }),
}));

vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  invalidateBootstrap: vi.fn(),
}));

vi.mock("@/lib/explainer/client", () => ({
  requestReportItemExplainer: vi.fn(),
}));

const apiFetchMock = vi.mocked(apiFetch);
const requestReportItemExplainerMock = vi.mocked(requestReportItemExplainer);

function detail(overrides: Partial<InterviewDetail> = {}): InterviewDetail {
  return {
    id: "interview-1",
    status: "ended",
    pausedReason: null,
    careerProfileKey: "dotnet-backend-engineer",
    profileVersionNumber: 1,
    rubricVersion: "r1",
    targetLevel: "ai_assessed",
    startingLevel: "senior",
    targetRoleTitle: "",
    mode: "interview",
    channel: "text",
    durationLimitMinutes: 30,
    activeSeconds: 60,
    coverage: [],
    reservationPhp: 12.5,
    createdAt: "2026-12-12T00:00:00Z",
    startedAt: "2026-12-12T00:01:00Z",
    endedAt: "2026-12-12T00:30:00Z",
    abandonedAt: null,
    expiredAt: null,
    lastSeenAt: "2026-12-12T00:30:00Z",
    jobDescriptionVersionId: null,
    jobDescriptionId: null,
    jobDescriptionName: null,
    jobDescriptionVersionNumber: null,
    resumeVersionId: null,
    resumeId: null,
    resumeName: null,
    resumeVersionNumber: null,
    resumeExpiresAt: null,
    ...overrides,
  };
}

function dimension(overrides: Partial<ReportDimension> = {}): ReportDimension {
  return {
    key: "system-design",
    displayName: "System design",
    score: 8,
    assessed: true,
    weight: 0.25,
    evidence: "Chose a shared database and justified the trade-off.",
    ...overrides,
  };
}

function evaluation(overrides: Partial<ReportEvaluation> = {}): ReportEvaluation {
  return {
    turnId: "turn-1",
    sequence: 1,
    question: "Walk me through a recent design decision.",
    judgedLevel: "senior",
    competencyKey: "system-design",
    dimensions: [
      dimension({
        key: "testing",
        displayName: "Testing",
        score: 6,
        evidence: "Covered the happy path, not the failure cases.",
      }),
    ],
    strengths: ["Clear trade-offs"],
    weaknesses: ["Name the trade-off.", " "],
    improvedAnswer: "Mention the read replica lag.",
    directive: { type: "none", competencyKey: null, note: null },
    isHinted: false,
    ...overrides,
  };
}

function turnHint(overrides: Partial<TurnHint> = {}): TurnHint {
  return {
    id: "hint-1",
    hintId: "request-1",
    level: 1,
    text: "Think about retry budgets.",
    createdAt: "2026-12-12T00:02:00Z",
    ...overrides,
  };
}

function turn(overrides: Partial<TurnView> = {}): TurnView {
  return {
    id: "turn-1",
    sequence: 1,
    question: "Walk me through a recent design decision.",
    answer: "I chose a read replica for reporting reads.",
    answerId: "answer-1",
    competencyKey: "system-design",
    isFollowUp: false,
    questionType: "primary",
    createdAt: "2026-12-12T00:02:00Z",
    answeredAt: "2026-12-12T00:03:00Z",
    hints: [],
    isHinted: false,
    ...overrides,
  };
}

function document(overrides: Partial<InterviewReportDocument> = {}): InterviewReportDocument {
  return {
    overall: 7.4,
    assessedLevel: "senior",
    dimensions: [
      dimension(),
      dimension({
        key: "communication_clarity",
        displayName: "Communication clarity",
        score: 7,
        weight: 0.25,
        evidence: "Clear delivery.",
      }),
    ],
    strengths: ["Explains trade-offs clearly"],
    weaknesses: ["Rarely mentions monitoring", "—"],
    improvedAnswers: [{ turnId: "turn-1", example: "Mention the read replica lag." }],
    recommendedPractice: "Practice failure-mode walkthroughs.",
    coverage: { coveredCompetencies: ["system-design"], missedCompetencies: [] },
    ...overrides,
  };
}

function comparable(overrides: Partial<ComparableInterview> = {}): ComparableInterview {
  return {
    interviewId: "interview-9",
    endedAt: "2026-12-10T16:30:00Z",
    overall: 6.8,
    ...overrides,
  };
}

function report(overrides: Partial<InterviewReportView> = {}): InterviewReportView {
  return {
    id: "report-1",
    interviewId: "interview-1",
    version: 1,
    status: "completed",
    assessedLevel: "senior",
    coveragePartial: false,
    report: document(),
    evaluations: [evaluation()],
    comparable: [],
    createdAt: "2026-12-12T00:30:00Z",
    updatedAt: "2026-12-12T00:30:05Z",
    ...overrides,
  };
}

function placementReport(): InterviewReportView {
  return report({
    evaluations: [
      evaluation(),
      evaluation({
        turnId: "turn-2",
        sequence: 2,
        question: "How do you cache?",
        weaknesses: [" "],
        improvedAnswer: "",
      }),
    ],
  });
}

function rubricFor(
  dimensions: Array<{ key: string; displayName: string }>,
): CareerProfileRubricStudy {
  return {
    key: "dotnet-backend-engineer",
    version: 1,
    rubricVersion: "r1",
    dimensions: dimensions.map(({ key, displayName }) => ({
      key,
      displayName,
      weight: 0.25,
      evidenceRequirement: "Show worked reasoning.",
      anchors: [
        { band: "1-2", description: "Early signals." },
        { band: "3-4", description: "Developing." },
        { band: "5-6", description: "Solid." },
        { band: "7-8", description: "Strong anchor." },
        { band: "9-10", description: "Exceptional anchor." },
      ],
    })),
  };
}

function renderReport(
  value: InterviewReportView | null | undefined,
  options: {
    interview?: Partial<InterviewDetail>;
    error?: string | null;
    loadFailed?: boolean;
    hasAnsweredTurn?: boolean;
    turns?: TurnView[];
    onRetry?: () => void;
    onReload?: () => void;
    profileName?: string;
    competencyGuidance?: StudyCompetencyGuidance[];
    studyHubCompetencyKeys?: readonly string[] | null;
    rubric?: CareerProfileRubricStudy | null;
  } = {},
) {
  return render(
    <ReportView
      interview={detail(options.interview)}
      turns={options.turns ?? []}
      report={value}
      error={options.error ?? null}
      loadFailed={options.loadFailed ?? false}
      hasAnsweredTurn={options.hasAnsweredTurn ?? true}
      onRetry={options.onRetry ?? vi.fn()}
      onReload={options.onReload ?? vi.fn()}
      onUpdated={vi.fn()}
      profileName={options.profileName}
      competencyGuidance={options.competencyGuidance}
      studyHubCompetencyKeys={options.studyHubCompetencyKeys}
      rubric={options.rubric}
    />,
  );
}

const originalClipboard = Object.getOwnPropertyDescriptor(globalThis.navigator, "clipboard");

beforeEach(() => {
  apiFetchMock.mockReset();
  requestReportItemExplainerMock.mockReset();
  requestReportItemExplainerMock.mockResolvedValue({
    mode: "simpler",
    explanation: "x",
    citations: [
      { kind: "report", sourceId: "report:priority:1", label: "Report: priority improvement 1" },
    ],
  });
  push.mockReset();
});

afterEach(() => {
  cleanup();
  window.history.replaceState(null, "", "/");
  vi.useRealTimers();
  if (originalClipboard) {
    Object.defineProperty(globalThis.navigator, "clipboard", originalClipboard);
  } else {
    Reflect.deleteProperty(globalThis.navigator, "clipboard");
  }
});

describe("ReportView", () => {
  it("labels_scores_as_practice_evidence_with_a_small_sample_caveat", () => {
    renderReport(report());

    expect(
      screen.getByText(
        "Scores are practice evidence, not a hiring prediction. Small comparable samples are directional only.",
      ),
    ).toBeTruthy();
  });

  it("links_the_headline_score_to_its_evidence_only_when_there_is_no_weakest_answer_action", () => {
    renderReport(
      report({
        evaluations: [
          evaluation({
            dimensions: [
              dimension({
                key: "testing",
                displayName: "Testing",
                assessed: false,
                score: null,
              }),
            ],
          }),
        ],
      }),
    );

    expect(screen.queryByRole("button", { name: "Work on your weakest answer" })).toBeNull();
    expect(screen.getByRole("link", { name: "See evidence" }).getAttribute("href")).toBe(
      "#report-questions",
    );
  });

  it("omits_see_evidence_when_the_weakest_answer_action_is_shown", () => {
    renderReport(report());

    expect(screen.getByRole("button", { name: "Work on your weakest answer" })).toBeTruthy();
    expect(screen.queryByRole("link", { name: "See evidence" })).toBeNull();
  });

  it("opens_only_the_first_answer_and_lets_the_reader_jump_between_them", () => {
    const { container } = renderReport(
      report({ evaluations: [evaluation(), evaluation({ turnId: "turn-2", sequence: 2 })] }),
    );
    const answers = [...container.querySelectorAll("details")].filter(
      (node) => node.closest("#report-questions") !== null,
    );

    expect(answers).toHaveLength(2);
    expect(answers[0].open).toBe(true);
    expect(answers[1].open).toBe(false);
    const question2 = screen.getByRole("link", { name: "Question 2" });
    expect(question2.getAttribute("href")).toBe("#review-turn-2");
    fireEvent.click(question2);
    expect(answers[1].open).toBe(true);
  });

  it("orders_the_report_sections_and_keeps_each_section_in_print_output", () => {
    renderReport(report());

    const orderedIds = [
      "report-score",
      "report-plan",
      "report-questions",
      "report-dimensions",
      "report-language",
      "report-study",
    ];
    for (let index = 1; index < orderedIds.length; index += 1) {
      const previous = globalThis.document.getElementById(orderedIds[index - 1]) as HTMLElement;
      const current = globalThis.document.getElementById(orderedIds[index]) as HTMLElement;
      expect(previous).toBeTruthy();
      expect(current).toBeTruthy();
      expect(
        previous.compareDocumentPosition(current) & Node.DOCUMENT_POSITION_FOLLOWING,
      ).toBeTruthy();
    }
    const language = globalThis.document.getElementById("report-language") as HTMLElement;
    const practice = screen.getByRole("heading", { name: "Recommended practice" });
    const study = globalThis.document.getElementById("report-study") as HTMLElement;
    expect(
      language.compareDocumentPosition(practice) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      practice.compareDocumentPosition(study) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    for (const id of orderedIds.slice(0, 5)) {
      expect(globalThis.document.getElementById(id)?.className).not.toContain("print:hidden");
    }
  });

  it("opens_the_weakest_question_initially_and_falls_back_to_the_first_question", () => {
    const { container } = renderReport(
      report({
        evaluations: [
          evaluation({
            turnId: "turn-1",
            sequence: 1,
            dimensions: [dimension({ key: "a", displayName: "A", score: 7 })],
          }),
          evaluation({
            turnId: "turn-2",
            sequence: 2,
            dimensions: [dimension({ key: "a", displayName: "A", score: 4 })],
          }),
        ],
      }),
    );
    const details = [...container.querySelectorAll<HTMLDetailsElement>("#report-questions details")];
    expect(details[0].open).toBe(false);
    expect(details[1].open).toBe(true);

    cleanup();
    const fallback = renderReport(
      report({
        evaluations: [
          evaluation({
            turnId: "turn-1",
            dimensions: [dimension({ key: "a", displayName: "A", assessed: false, score: null })],
          }),
          evaluation({
            turnId: "turn-2",
            sequence: 2,
            dimensions: [dimension({ key: "a", displayName: "A", assessed: false, score: null })],
          }),
        ],
      }),
    );
    const fallbackDetails = [
      ...fallback.container.querySelectorAll<HTMLDetailsElement>("#report-questions details"),
    ];
    expect(fallbackDetails[0].open).toBe(true);
    expect(fallbackDetails[1].open).toBe(false);
  });

  it("opens_the_question_targeted_by_a_review_hash_link", () => {
    window.history.replaceState(null, "", "/interviews/interview-1#review-turn-1");
    const { container } = renderReport(
      report({
        evaluations: [
          evaluation({
            turnId: "turn-1",
            sequence: 1,
            dimensions: [dimension({ key: "a", displayName: "A", score: 8 })],
          }),
          evaluation({
            turnId: "turn-2",
            sequence: 2,
            dimensions: [dimension({ key: "a", displayName: "A", score: 4 })],
          }),
        ],
      }),
    );
    const details = [...container.querySelectorAll<HTMLDetailsElement>("#report-questions details")];
    expect(details[0].open).toBe(true);
    expect(details[1].open).toBe(true);
  });

  it("shows_question_dimension_scores_full_width_below_both_columns_in_two_columns_from_lg", () => {
    const { container } = renderReport(report());

    const list = screen.getByRole("list", { name: "Dimension scores" });
    expect(list.className).toContain("lg:grid-cols-2");
    const grid = list.previousElementSibling as HTMLElement;
    expect(grid.className).toContain("lg:grid-cols-[minmax(0,1.1fr)_minmax(0,1fr)]");
    expect(grid.contains(list)).toBe(false);
    const worked = within(container.querySelector("#report-questions") as HTMLElement).getByRole(
      "heading",
      { name: "What worked" },
    );
    expect(
      worked.compareDocumentPosition(list) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
  });

  it("renders_backticks_in_report_questions_as_inline_code", () => {
    const { container } = renderReport(
      report({
        evaluations: [
          evaluation({ question: "How does `List<T>` compare with `IEnumerable`?" }),
        ],
      }),
    );

    const questions = container.querySelector("#report-questions") as HTMLElement;
    expect(questions.textContent).toContain("How does List<T> compare with IEnumerable?");
    expect(questions.textContent).not.toContain("`");
    expect(within(questions).getByText("List<T>").tagName).toBe("CODE");
    expect(within(questions).getByText("IEnumerable").tagName).toBe("CODE");
  });

  it("makes_the_score_section_programmatically_focusable_with_a_visible_focus_style", () => {
    renderReport(report());

    const score = globalThis.document.getElementById("report-score");

    expect(score).toBeTruthy();
    expect(score?.getAttribute("tabindex")).toBe("-1");
    expect(score?.className).toContain(
      "grid scroll-mt-12 gap-4 lg:grid-cols-[1.15fr_1fr] xl:scroll-mt-4",
    );
    expect(score?.className).toContain("focus-visible:ring-2");
    expect(score?.className).toContain("focus-visible:ring-[var(--color-focus-ring)]");
  });

  it("gives_the_reader_a_way_back_from_the_bottom_of_a_long_report", () => {
    renderReport(report());

    expect(screen.getByRole("link", { name: "All interviews" }).getAttribute("href")).toBe(
      "/interviews",
    );
    expect(
      screen.getByRole("link", { name: "Back to the top of the report" }).getAttribute("href"),
    ).toBe("#report-score");
  });

  it("renders_the_full_report", () => {
    renderReport(report());

    expect(screen.getByText("Overall score: 7.4")).toBeTruthy();
    expect(screen.getByText("Assessed level: Senior")).toBeTruthy();
    // The dimension and the covered skill (named from its key when the plan lacks it).
    expect(screen.getAllByText("System design").length).toBeGreaterThan(0);
    expect(screen.getByText("8.0")).toBeTruthy();
    // System design and, in the merged Language & delivery part, Communication clarity.
    expect(screen.getAllByText("Weight 25%")).toHaveLength(2);
    expect(screen.getByText("Explains trade-offs clearly")).toBeTruthy();
    expect(screen.getByText("Rarely mentions monitoring")).toBeTruthy();
    expect(screen.getByText("Mention the read replica lag.")).toBeTruthy();
    expect(screen.getByText("Practice failure-mode walkthroughs.")).toBeTruthy();
    expect(screen.getAllByText("Walk me through a recent design decision.").length).toBeGreaterThan(0);
    // A covered skill outside the plan never shows its raw key.
    expect(screen.queryByText("system-design")).toBeNull();
  });

  it("names_skills_outside_the_plan_with_a_readable_label", () => {
    expect(readableCompetencyKey("dotnet.secure-coding")).toBe("Secure coding");
    expect(readableCompetencyKey("system_design")).toBe("System design");
    expect(readableCompetencyKey("caching")).toBe("Caching");
    expect(readableCompetencyKey("")).toBe("");

    renderReport(
      report({
        report: document({
          coverage: { coveredCompetencies: [], missedCompetencies: ["dotnet.secure-coding"] },
        }),
      }),
    );
    expect(screen.getByText("Secure coding")).toBeTruthy();
    expect(screen.queryByText("dotnet.secure-coding")).toBeNull();
  });

  it("printing_the_report_switches_to_the_light_theme_and_restores_it", () => {
    const print = vi.fn();
    const original = window.print;
    window.print = print;
    print.mockClear();
    globalThis.document.documentElement.dataset.theme = "dark";

    renderReport(report());

    fireEvent.click(screen.getByRole("button", { name: "Print report" }));

    expect(print).toHaveBeenCalledTimes(1);
    expect(globalThis.document.documentElement.dataset.theme).toBe("light");

    window.dispatchEvent(new Event("afterprint"));
    expect(globalThis.document.documentElement.dataset.theme).toBe("dark");

    window.print = original;
    delete globalThis.document.documentElement.dataset.theme;
  });

  it("printing_expands_collapsed_questions_and_restores_them", () => {
    const print = vi.fn();
    const original = window.print;
    window.print = print;
    const { container } = renderReport(
      report({ evaluations: [evaluation(), evaluation({ turnId: "turn-2", sequence: 2 })] }),
    );
    const collapsed = container.querySelectorAll<HTMLDetailsElement>(
      "#report-questions details",
    )[1];
    expect(collapsed.open).toBe(false);

    fireEvent.click(screen.getByRole("button", { name: "Print report" }));

    expect(print).toHaveBeenCalledTimes(1);
    expect(collapsed.open).toBe(true);

    window.dispatchEvent(new Event("afterprint"));
    expect(collapsed.open).toBe(false);

    window.print = original;
  });

  it("hides_a_punctuation_only_improved_answer", () => {
    renderReport(report({ evaluations: [evaluation({ improvedAnswer: "…" })] }));

    expect(screen.queryByRole("heading", { name: "Stronger answer" })).toBeNull();
  });

  it("renders_stronger_answer_diff_when_original_answer_differs", () => {
    renderReport(
      report({
        evaluations: [evaluation({ improvedAnswer: "Mention the read replica lag. Keep this." })],
      }),
      {
        turns: [turn({ answer: "I chose a read replica for reporting reads. Keep this." })],
      },
    );

    expect(
      screen.getByRole("region", { name: "What the stronger answer adds" }),
    ).toBeTruthy();
    expect(screen.getByRole("list", { name: "Added points" })).toBeTruthy();
    const changes = screen.getByRole("list", { name: "Answer changes" });
    expect(within(changes).getByText("Changed")).toBeTruthy();
    expect(within(changes).getByText("Your answer:")).toBeTruthy();
    expect(within(changes).getByText("Stronger answer:")).toBeTruthy();
    expect(within(changes).getByText("I chose a read replica for reporting reads.")).toBeTruthy();
    expect(within(changes).getByText("Mention the read replica lag.")).toBeTruthy();
    expect(within(changes).getByText("I chose a read replica for reporting reads.").tagName).toBe(
      "SPAN",
    );
    expect(within(changes).getByText("Mention the read replica lag.").tagName).toBe("SPAN");
    expect(changes.querySelector("del, ins")).toBeNull();
    expect(screen.queryByText("Removed")).toBeNull();
    expect(
      (screen.getByText("Full comparison").closest("details") as HTMLDetailsElement).open,
    ).toBe(false);
    expect(within(screen.getByRole("list", { name: "Added points" })).getByText("Mention the read replica lag.")).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Stronger answer" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "What worked" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "What to improve" })).toBeTruthy();
  });

  it("omits_answer_diff_when_added_points_are_the_whole_stronger_answer", () => {
    renderReport(report(), {
      turns: [turn({ answer: "I chose a read replica for reporting reads." })],
    });

    expect(
      screen.queryByRole("region", { name: "What the stronger answer adds" }),
    ).toBeNull();
    expect(screen.queryByRole("heading", { name: "What the stronger answer adds" })).toBeNull();
    expect(screen.queryByRole("list", { name: "Added points" })).toBeNull();
    expect(screen.getByRole("heading", { name: "Stronger answer" })).toBeTruthy();
  });

  it("omits_answer_diff_for_punctuation_only_missing_or_identical_improved_answers", () => {
    const punctuation = renderReport(
      report({ evaluations: [evaluation({ improvedAnswer: "…" })] }),
      { turns: [turn({ answer: "I chose a read replica for reporting reads." })] },
    );
    expect(
      screen.queryByRole("region", { name: "What the stronger answer adds" }),
    ).toBeNull();
    expect(screen.queryByRole("heading", { name: "What the stronger answer adds" })).toBeNull();
    expect(screen.queryByRole("list", { name: "Added points" })).toBeNull();
    punctuation.unmount();

    const identical = renderReport(report(), {
      turns: [turn({ answer: "Mention the read replica lag." })],
    });
    expect(
      screen.queryByRole("region", { name: "What the stronger answer adds" }),
    ).toBeNull();
    expect(screen.queryByRole("heading", { name: "What the stronger answer adds" })).toBeNull();
    identical.unmount();

    renderReport(report({ evaluations: [evaluation({ improvedAnswer: "" })] }), {
      turns: [turn()],
    });
    expect(
      screen.queryByRole("region", { name: "What the stronger answer adds" }),
    ).toBeNull();
    expect(screen.queryByRole("heading", { name: "What the stronger answer adds" })).toBeNull();
  });

  it("formats_the_judged_level_and_dimension_scores_in_the_question_header", () => {
    renderReport(report({ evaluations: [evaluation({ judgedLevel: "mid" })] }));

    const item = screen.getByText("Walk me through a recent design decision.").closest("li");
    expect(item?.textContent).toContain("Judged at Mid-level");
    expect(item?.textContent).toContain("Testing 6.0");
  });

  it("structures_the_expanded_answer_with_score_rows_and_feedback_sections", () => {
    renderReport(report());

    expect(screen.getByRole("list", { name: "Dimension scores" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "What worked" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "What to improve" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Stronger answer" })).toBeTruthy();
  });

  it("keeps_an_unassessed_question_dimension_text_only", () => {
    renderReport(
      report({
        evaluations: [
          evaluation({
            dimensions: [
              dimension({
                key: "leadership",
                displayName: "Leadership",
                score: null,
                assessed: false,
                evidence: "",
              }),
            ],
          }),
        ],
      }),
    );

    const scores = screen.getByRole("list", { name: "Dimension scores" });
    expect(scores.textContent).toContain("Leadership");
    expect(scores.textContent).toContain("Not assessed");
    expect(scores.querySelector("[aria-hidden]")).toBeNull();
  });

  it("shows_the_user_answer_as_its_own_block", () => {
    renderReport(report(), {
      turns: [
        {
          id: "turn-1",
          sequence: 1,
          question: "Walk me through a recent design decision.",
          answer: "I chose a read replica for reporting reads.",
          answerId: "answer-1",
          competencyKey: "system-design",
          isFollowUp: false,
          questionType: "primary",
          createdAt: "2026-12-12T00:02:00Z",
          answeredAt: "2026-12-12T00:03:00Z",
          hints: [],
          isHinted: false,
        },
      ],
    });

    const quote = screen
      .getByText("I chose a read replica for reporting reads.", { selector: "p" })
      .closest("blockquote");
    expect(quote).toBeTruthy();
    expect(quote?.textContent).toContain("Your answer");
  });

  it("shows_hinted_marker_count_and_stored_hint_exchange_for_a_hinted_answer", () => {
    renderReport(
      report({
        evaluations: [evaluation({ isHinted: true })],
      }),
      {
        turns: [
          turn({
            isHinted: true,
            hints: [
              turnHint({ id: "hint-1", level: 1, text: "Think about retry budgets." }),
              turnHint({ id: "hint-2", level: 2, text: "A retry should be safe to repeat." }),
              turnHint({ id: "hint-3", level: 3, text: "Outline backoff and a dead-letter path." }),
            ],
          }),
        ],
      },
    );

    expect(screen.getByText("Hinted answers: 1")).toBeTruthy();
    const item = screen.getByText("Walk me through a recent design decision.").closest("li");
    expect(item?.textContent).toContain("Judged at Senior");
    expect(item?.textContent).toContain("Hinted");
    expect(screen.getByRole("heading", { name: "Hints used" })).toBeTruthy();
    expect(screen.getByText("Nudge")).toBeTruthy();
    expect(screen.getByText("Concept reminder")).toBeTruthy();
    expect(screen.getByText("Worked example")).toBeTruthy();
    expect(screen.getByText("Think about retry budgets.")).toBeTruthy();
    expect(screen.getByText("A retry should be safe to repeat.")).toBeTruthy();
    expect(screen.getByText("Outline backoff and a dead-letter path.")).toBeTruthy();
    expect(screen.getByText("Overall score: 7.4")).toBeTruthy();
  });

  it("counts_each_hinted_evaluation_and_hides_the_count_when_none_are_hinted", () => {
    renderReport(
      report({
        evaluations: [
          evaluation({ isHinted: true }),
          evaluation({ turnId: "turn-2", sequence: 2, isHinted: true }),
        ],
      }),
    );
    expect(screen.getByText("Hinted answers: 2")).toBeTruthy();

    cleanup();
    renderReport(report());
    expect(screen.queryByText(/Hinted answers/)).toBeNull();
    expect(screen.queryByText("Hinted")).toBeNull();
    expect(screen.queryByRole("heading", { name: "Hints used" })).toBeNull();
  });

  it("does_not_render_hints_for_an_unhinted_evaluation", () => {
    renderReport(report({ evaluations: [evaluation({ isHinted: false })] }), {
      turns: [turn({ hints: [turnHint()] })],
    });

    expect(screen.queryByRole("heading", { name: "Hints used" })).toBeNull();
    expect(screen.queryByText("Think about retry budgets.")).toBeNull();
  });

  it("an_unassessed_dimension_shows_not_assessed", () => {    renderReport(
      report({
        coveragePartial: true,
        report: document({
          dimensions: [
            dimension({ key: "leadership", displayName: "Leadership", score: null, assessed: false, evidence: "" }),
          ],
        }),
      }),
    );

    expect(screen.getByText("Not assessed")).toBeTruthy();
    expect(screen.queryByText("0")).toBeNull();
  });

  it("a_partial_report_notes_partial_coverage", () => {
    renderReport(report({ coveragePartial: true }));

    expect(screen.getByText(/Coverage was partial/)).toBeTruthy();
  });

  it("a_failed_report_offers_retry_and_posts_it", () => {
    const onRetry = vi.fn();
    renderReport(report({ status: "failed", report: null, evaluations: [] }), { onRetry });

    expect(screen.getByText("The report couldn't be generated.")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Retry" }));

    expect(onRetry).toHaveBeenCalledTimes(1);
  });

  it("a_failed_report_without_an_answered_turn_has_no_retry", () => {
    renderReport(report({ status: "failed", report: null, evaluations: [] }), {
      hasAnsweredTurn: false,
    });

    expect(screen.getByText("The report couldn't be generated.")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Retry" })).toBeNull();
    expect(
      screen.getByText(
        "This session ended before any answers were saved, so there is no report to rebuild.",
      ),
    ).toBeTruthy();
    expect(screen.queryByText(/Retrying only rebuilds/)).toBeNull();
  });

  it("a_pending_report_polls_then_renders_the_completed_report", async () => {
    vi.useFakeTimers();
    apiFetchMock.mockResolvedValue(report());

    renderReport(report({ status: "pending", report: null, evaluations: [] }));

    expect(screen.getByText("Generating the report.")).toBeTruthy();
    expect(apiFetchMock).not.toHaveBeenCalled();

    await act(async () => {
      await vi.advanceTimersByTimeAsync(5_000);
    });

    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/interviews/interview-1/report");
    expect(screen.getByText("Overall score: 7.4")).toBeTruthy();
    expect(screen.queryByText("Generating the report.")).toBeNull();
  });

  it("a_pending_report_older_than_two_minutes_offers_retry", async () => {
    const onRetry = vi.fn();
    renderReport(
      report({
        status: "pending",
        report: null,
        evaluations: [],
        createdAt: new Date(Date.now() - 3 * 60_000).toISOString(),
      }),
      { onRetry },
    );

    expect(screen.getByText("Generating the report.")).toBeTruthy();

    fireEvent.click(await screen.findByRole("button", { name: "Retry" }));

    expect(onRetry).toHaveBeenCalledTimes(1);
  });

  it("a_fresh_pending_report_has_no_retry", () => {
    renderReport(
      report({
        status: "pending",
        report: null,
        evaluations: [],
        createdAt: new Date().toISOString(),
      }),
    );

    expect(screen.queryByRole("button", { name: "Retry" })).toBeNull();
  });

  it("no_report_row_shows_no_report_available", () => {
    renderReport(null);

    expect(screen.getByText("No report is available.")).toBeTruthy();
  });

  it("a_load_failure_shows_the_error_and_try_again_without_the_no_report_copy", () => {
    const onReload = vi.fn();
    renderReport(undefined, {
      error: "Couldn't load the report. Try again.",
      loadFailed: true,
      onReload,
    });

    expect(screen.getByText("Couldn't load the report. Try again.")).toBeTruthy();
    expect(screen.queryByText("No report is available.")).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(onReload).toHaveBeenCalled();
  });

  it("is_hidden_while_the_interview_is_active", () => {
    renderReport(report(), { interview: { status: "active", endedAt: null } });

    expect(screen.queryByText("Overall score: 7.4")).toBeNull();
    expect(screen.queryByText("No report is available.")).toBeNull();
  });

  it("shows_the_assessed_level_only_for_an_ai_assessed_target", () => {
    cleanup();
    renderReport(report(), { interview: { targetLevel: "senior" } });
    expect(screen.queryByText("Assessed level: Senior")).toBeNull();

    cleanup();
    renderReport(report(), { interview: { targetLevel: "ai_assessed" } });
    expect(screen.getByText("Assessed level: Senior")).toBeTruthy();
  });

  it("renders_per_question_evaluations_with_competency_and_evidence", () => {
    renderReport(
      report({
        evaluations: [
          evaluation({ turnId: "turn-2", sequence: 2, question: "How would you test it?", competencyKey: "testing" }),
        ],
      }),
    );

    const item = screen.getAllByText("How would you test it?")[0].closest("li");
    expect(item).toBeTruthy();
    expect(item?.textContent).toContain("Covered the happy path, not the failure cases.");
  });

  it("explains_the_band_and_next_band_for_report_and_question_dimensions", () => {
    const { container } = renderReport(
      report({
        report: document({
          dimensions: [
            dimension({
              key: "technical_accuracy",
              displayName: "Technical accuracy",
              score: 7,
            }),
          ],
        }),
        evaluations: [
          evaluation({
            dimensions: [
              dimension({
                key: "technical_accuracy",
                displayName: "Technical accuracy",
                score: 7,
                evidence: "Explained the trade-off.",
              }),
            ],
          }),
        ],
      }),
      {
        rubric: rubricFor([
          { key: "technical_accuracy", displayName: "Technical accuracy" },
        ]),
      },
    );

    const dimensions = container.querySelector("#report-dimensions");
    expect(dimensions).toBeTruthy();
    const explainerSection = dimensions?.querySelector(
      'section[aria-label="Rubric guidance for Technical accuracy"]',
    );
    expect(explainerSection?.textContent).toContain("Band 7-8: Strong anchor.");
    expect(explainerSection?.textContent).toContain("To reach band 9-10: Exceptional anchor.");
    // The weakest dimension shows its guidance open, with no disclosure to press.
    expect(explainerSection?.closest("details")).toBeNull();
    expect(within(explainerSection as HTMLElement).getByText("Rubric band guidance")).toBeTruthy();

    const scores = screen.getByRole("list", { name: "Dimension scores" });
    expect(within(scores).getByText("Band 7-8: Strong anchor.")).toBeTruthy();
    expect(within(scores).getByText("To reach band 9-10: Exceptional anchor.")).toBeTruthy();
    expect(
      (
        within(scores)
          .getByText(/Rubric band guidance/)
          .closest("details") as HTMLDetailsElement
      ).open,
    ).toBe(false);
  });

  it("opens_rubric_guidance_only_for_the_weakest_dimension_and_the_rest_behind_one_control", () => {
    const { container } = renderReport(
      report({
        report: document({
          dimensions: [
            dimension({ key: "a", displayName: "Alpha", score: 9 }),
            dimension({ key: "b", displayName: "Bravo", score: 5 }),
            dimension({ key: "c", displayName: "Charlie", score: 7 }),
            dimension({ key: "d", displayName: "Delta", score: 5 }),
            dimension({ key: "x", displayName: "No rubric", score: 2 }),
            dimension({
              key: "communication_clarity",
              displayName: "Communication clarity",
              score: 4,
              weight: 0.2,
            }),
          ],
        }),
        evaluations: [],
      }),
      {
        rubric: rubricFor([
          { key: "a", displayName: "Alpha" },
          { key: "b", displayName: "Bravo" },
          { key: "c", displayName: "Charlie" },
          { key: "d", displayName: "Delta" },
          { key: "communication_clarity", displayName: "Communication clarity" },
        ]),
      },
    );

    const dimensions = container.querySelector("#report-dimensions") as HTMLElement;
    const guided = () =>
      [...dimensions.querySelectorAll("section[aria-label^='Rubric guidance for']")].map(
        (section) => section.getAttribute("aria-label"),
      );
    // Only the weakest technical dimension with guidance (the first of a tie) is open; a
    // dimension without a rubric never counts, and language is never the weakest technical one.
    expect(guided()).toEqual(["Rubric guidance for Bravo"]);
    expect(dimensions.querySelectorAll("[data-rubric-open]")).toHaveLength(1);
    // No per-dimension disclosures: the rest wait behind one control.
    expect(dimensions.querySelector("details")).toBeNull();
    expect(within(dimensions).getAllByText("Rubric band guidance")).toHaveLength(1);

    const toggle = within(dimensions).getByRole("button", {
      name: "Show guidance for all dimensions",
    });
    expect(toggle.getAttribute("aria-expanded")).toBe("false");
    expect(toggle.getAttribute("aria-controls")).toBe(
      "report-technical-dimensions report-language-dimensions",
    );
    expect(container.querySelector("#report-technical-dimensions")).not.toBeNull();
    expect(container.querySelector("#report-language-dimensions")).not.toBeNull();
    toggle.focus();
    fireEvent.click(toggle);
    expect(guided()).toEqual([
      "Rubric guidance for Alpha",
      "Rubric guidance for Bravo",
      "Rubric guidance for Charlie",
      "Rubric guidance for Delta",
      "Rubric guidance for Communication clarity",
    ]);
    expect(toggle.getAttribute("aria-expanded")).toBe("true");
    expect(toggle.textContent).toBe("Hide guidance for other dimensions");
    expect(globalThis.document.activeElement).toBe(toggle);
    fireEvent.click(toggle);
    expect(guided()).toEqual(["Rubric guidance for Bravo"]);
  });

  it("shows_no_dimension_guidance_control_when_only_the_weakest_has_guidance", () => {
    const { container } = renderReport(
      report({
        report: document({
          dimensions: [
            dimension({ key: "a", displayName: "Alpha", score: 6 }),
            dimension({ key: "x", displayName: "No rubric", score: 8 }),
          ],
        }),
        evaluations: [],
      }),
      { rubric: rubricFor([{ key: "a", displayName: "Alpha" }]) },
    );

    const dimensions = container.querySelector("#report-dimensions") as HTMLElement;
    expect(dimensions.querySelectorAll("[data-rubric-open]")).toHaveLength(1);
    expect(within(dimensions).queryByRole("button", { name: /guidance/ })).toBeNull();
  });

  it("states_the_dimension_weights_as_shares_of_the_overall_weight", () => {
    const { container } = renderReport(
      report({
        report: document({
          dimensions: [
            dimension({ key: "a", displayName: "Alpha", weight: 0.5 }),
            dimension({ key: "b", displayName: "Bravo", weight: 0.3 }),
            dimension({
              key: "communication_clarity",
              displayName: "Communication clarity",
              weight: 0.2,
            }),
          ],
        }),
      }),
    );

    const dimensions = container.querySelector("#report-dimensions") as HTMLElement;
    expect(within(dimensions).getByText(/^Technical dimensions:/).textContent).toBe(
      "Technical dimensions: 80% of the overall weight",
    );
    expect(within(dimensions).getByText(/^Language dimensions:/).textContent).toBe(
      "Language dimensions: 20% of the overall weight",
    );
    expect(within(dimensions).queryByText(/subtotal/i)).toBeNull();
  });

  it("shows_per_question_guidance_for_the_weakest_dimension_and_the_rest_on_request", () => {
    const { container } = renderReport(
      report({
        report: document({ dimensions: [dimension({ key: "a", displayName: "Alpha", score: 9 })] }),
        evaluations: [
          evaluation({
            dimensions: [
              dimension({ key: "a", displayName: "Alpha", score: 7 }),
              dimension({ key: "b", displayName: "Bravo", score: 4 }),
              dimension({ key: "c", displayName: "Charlie", score: 4 }),
              dimension({ key: "x", displayName: "No rubric", score: 2 }),
            ],
          }),
          evaluation({
            turnId: "turn-2",
            sequence: 2,
            dimensions: [dimension({ key: "a", displayName: "Alpha", score: 5 })],
          }),
        ],
      }),
      {
        rubric: rubricFor([
          { key: "a", displayName: "Alpha" },
          { key: "b", displayName: "Bravo" },
          { key: "c", displayName: "Charlie" },
        ]),
      },
    );

    const scores = container.querySelector("#dimension-scores-turn-1") as HTMLElement;
    const guided = () =>
      [...scores.querySelectorAll("section[aria-label^='Rubric guidance for']")].map((section) =>
        section.getAttribute("aria-label"),
      );
    // The weakest dimension with guidance (the first of a tie); a dimension without a rubric
    // never counts, however low its score.
    expect(guided()).toEqual(["Rubric guidance for Bravo"]);

    const toggle = screen.getByRole("button", { name: "Show guidance for all dimensions" });
    expect(toggle.getAttribute("aria-expanded")).toBe("false");
    expect(toggle.getAttribute("aria-controls")).toBe("dimension-scores-turn-1");
    toggle.focus();
    fireEvent.click(toggle);
    expect(guided()).toEqual([
      "Rubric guidance for Alpha",
      "Rubric guidance for Bravo",
      "Rubric guidance for Charlie",
    ]);
    expect(toggle.getAttribute("aria-expanded")).toBe("true");
    expect(toggle.textContent).toBe("Hide guidance for other dimensions");
    expect(globalThis.document.activeElement).toBe(toggle);
    fireEvent.click(toggle);
    expect(guided()).toEqual(["Rubric guidance for Bravo"]);

    // A question with one dimension shows its guidance and no extra control.
    const second = container.querySelector("#review-turn-2") as HTMLElement;
    expect(within(second).getByText("Rubric band guidance")).toBeTruthy();
    expect(within(second).queryByRole("button", { name: /guidance for/ })).toBeNull();
    expect(screen.getAllByRole("button", { name: /guidance for all dimensions/ })).toHaveLength(1);
  });

  it("names_explainer_choices_by_their_first_words", () => {
    expect(explainerItemLabel("Name the trade-off.")).toBe("Name the trade-off.");
    expect(explainerItemLabel("  Use   `IAsyncEnumerable`\n for streaming  ")).toBe(
      "Use IAsyncEnumerable for streaming",
    );
    const long =
      "Did not discuss how to verify the fix in production or the trade-offs of the alternatives.";
    const label = explainerItemLabel(long);
    expect(label).toBe("Did not discuss how to verify the fix in production or the…");
    expect(label.length).toBeLessThanOrEqual(60);
    expect(explainerItemLabel("x".repeat(80))).toBe(`${"x".repeat(59)}…`);

    renderReport(
      report({
        report: document({
          weaknesses: [long, "Rarely mentions monitoring"],
        }),
        evaluations: [],
      }),
    );
    fireEvent.click(screen.getByRole("button", { name: "Explain this (priority improvements)" }));
    const select = screen.getByLabelText("What to explain") as HTMLSelectElement;
    expect([...select.options].map((option) => option.textContent)).toEqual([
      "Did not discuss how to verify the fix in production or the…",
      "Rarely mentions monitoring",
    ]);
  });

  it("merges_language_and_delivery_into_the_dimensions_card_with_one_explainer", () => {
    const { container } = renderReport(report());

    const dimensions = container.querySelector("#report-dimensions") as HTMLElement;
    const language = within(dimensions).getByRole("region", { name: "Language & delivery" });
    expect(language.id).toBe("report-language");
    expect(within(language).getByRole("heading", { level: 3 }).textContent).toBe(
      "Language & delivery",
    );
    expect(within(language).getByText(/Scored separately from technical depth/)).toBeTruthy();
    expect(within(language).getByText("Communication clarity")).toBeTruthy();
    expect(within(language).getByText("7.0")).toBeTruthy();
    expect(within(language).getByText(/Language dimensions:/).textContent).toContain(
      "25% of the overall weight",
    );
    // Language is never compared with the engineering target.
    expect(within(language).queryByText(/target/)).toBeNull();
    expect(container.querySelectorAll("h2").length).toBeGreaterThan(0);
    expect(
      [...container.querySelectorAll("h2")].some((heading) =>
        heading.textContent?.includes("Language"),
      ),
    ).toBe(false);

    fireEvent.click(within(dimensions).getByRole("button", { name: "Explain this (dimensions)" }));
    const select = within(dimensions).getByLabelText("What to explain") as HTMLSelectElement;
    expect([...select.options].map((option) => option.textContent)).toEqual([
      "System design",
      "Communication clarity",
    ]);
  });

  it("explains_language_dimensions_inside_the_dimensions_card", () => {
    const { container } = renderReport(
      report({
        report: document({
          dimensions: [
            dimension({
              key: "communication_clarity",
              displayName: "Communication clarity",
              score: 7,
            }),
          ],
        }),
        evaluations: [],
      }),
      {
        rubric: rubricFor([
          { key: "communication_clarity", displayName: "Communication clarity" },
        ]),
      },
    );

    const sections = container.querySelectorAll(
      'section[aria-label="Rubric guidance for Communication clarity"]',
    );
    // Language guidance waits behind the one control, inside the Dimensions card.
    expect(sections).toHaveLength(0);
    fireEvent.click(screen.getByRole("button", { name: "Show rubric guidance" }));
    const shown = container.querySelectorAll(
      'section[aria-label="Rubric guidance for Communication clarity"]',
    );
    // One row per language dimension at every width.
    expect(shown).toHaveLength(1);
    expect(shown[0].closest("#report-language")).not.toBeNull();
    expect(shown[0].closest("#report-dimensions")).not.toBeNull();
    expect(screen.getAllByText("Band 7-8: Strong anchor.")).toHaveLength(1);
    expect(screen.getByRole("button", { name: "Hide rubric guidance" })).toBeTruthy();
  });

  it("shows_no_explainer_for_an_unassessed_dimension_or_missing_rubric", () => {
    const unassessed = renderReport(
      report({
        report: document({
          dimensions: [
            dimension({
              key: "technical_accuracy",
              displayName: "Technical accuracy",
              assessed: false,
              score: null,
            }),
          ],
        }),
        evaluations: [],
      }),
      {
        rubric: rubricFor([
          { key: "technical_accuracy", displayName: "Technical accuracy" },
        ]),
      },
    );

    expect(
      unassessed.container.querySelector('section[aria-label^="Rubric guidance for"]'),
    ).toBeNull();
    unassessed.unmount();

    for (const rubric of [undefined, null]) {
      const rendered = renderReport(report(), { rubric });
      expect(rendered.container.querySelector('section[aria-label^="Rubric guidance for"]')).toBeNull();
      expect(screen.getByText("Overall score: 7.4")).toBeTruthy();
      rendered.unmount();
    }
  });

  it("shows_an_error_from_a_failed_refresh", () => {
    renderReport(report({ status: "failed", report: null, evaluations: [] }), {
      error: "This report can't be retried yet.",
    });

    expect(screen.getByRole("alert").textContent).toBe("This report can't be retried yet.");
  });

  it("shows_the_change_from_the_scores_the_ring_prints", () => {
    renderReport(
      report({
        report: document({ overall: 7.55 }),
        comparable: [comparable({ overall: 6.1 })],
      }),
    );

    expect(screen.getByText("+1.4 vs previous 6.1")).toBeTruthy();
  });

  it("makes_the_weakest_assessed_question_the_primary_action_and_focuses_it", () => {
    const { container } = renderReport(
      report({
        evaluations: [
          evaluation({
            turnId: "turn-1",
            sequence: 1,
            dimensions: [dimension({ key: "a", displayName: "A", score: 7 })],
          }),
          evaluation({
            turnId: "turn-2",
            sequence: 2,
            dimensions: [
              dimension({ key: "a", displayName: "A", score: 6 }),
              dimension({ key: "b", displayName: "B", score: 5 }),
            ],
          }),
          evaluation({
            turnId: "turn-3",
            sequence: 3,
            dimensions: [dimension({ key: "a", displayName: "A", assessed: false, score: null })],
          }),
        ],
      }),
    );

    const weakest = screen.getByRole("button", { name: "Work on your weakest answer" });
    expect(weakest.className.split(/\s+/)).toContain("bg-primary");
    const another = screen.getByRole("link", { name: "Start another interview" });
    expect(another.className.split(/\s+/)).not.toContain("bg-primary");
    expect(another.className).toContain("border-border-control");

    const target = container.querySelector("#review-turn-2") as HTMLElement;
    const details = target.querySelector("details") as HTMLDetailsElement;
    expect(details.open).toBe(true);

    fireEvent.click(target.querySelector("summary") as HTMLElement);
    expect(details.open).toBe(false);

    fireEvent.click(weakest);

    expect(details.open).toBe(true);
    expect(globalThis.document.activeElement).toBe(target);

    fireEvent.click(target.querySelector("summary") as HTMLElement);
    expect(details.open).toBe(false);

    fireEvent.click(weakest);

    expect(details.open).toBe(true);
    expect(globalThis.document.activeElement).toBe(target);
  });

  it("shows_the_compact_ai_notice_on_a_failed_report_that_can_retry", () => {
    const blocked = {
      keyState: "missing",
      keySource: "none",
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    } as const;
    const { container } = render(
      <AiAccessProvider initialAiAccess={{ ...blocked }} initialAiConsentState="current">
        <ReportView
          interview={detail()}
          turns={[]}
          report={report({ status: "failed", report: null, evaluations: [] })}
          error={null}
          loadFailed={false}
          hasAnsweredTurn
          onRetry={vi.fn()}
          onReload={vi.fn()}
          onUpdated={vi.fn()}
        />
      </AiAccessProvider>,
    );

    const notice = container.querySelector('[data-feature="report"]') as HTMLElement;
    expect(notice).toBeTruthy();
    expect(notice.textContent).toContain("AI features need your own Gemini API key.");
    expect(notice.textContent).not.toContain("You're in limited mode");
    expect(
      within(notice).getByRole("link", { name: "Add Gemini API key" }).getAttribute("href"),
    ).toBe("/settings#gemini-key");
    expect(within(notice).queryByRole("link", { name: "Get a Gemini API key" })).toBeNull();
  });

  it("reopens_the_first_question_when_it_is_the_weakest_and_was_collapsed_by_hand", () => {
    const { container } = renderReport(
      report({
        evaluations: [
          evaluation({
            turnId: "turn-1",
            sequence: 1,
            dimensions: [dimension({ key: "a", displayName: "A", score: 4 })],
          }),
        ],
      }),
    );

    const target = container.querySelector("#review-turn-1") as HTMLElement;
    const details = target.querySelector("details") as HTMLDetailsElement;
    expect(details.open).toBe(true);
    fireEvent.click(target.querySelector("summary") as HTMLElement);
    expect(details.open).toBe(false);

    fireEvent.click(screen.getByRole("button", { name: "Work on your weakest answer" }));

    expect(details.open).toBe(true);
    expect(globalThis.document.activeElement).toBe(target);
  });

  it("breaks_a_mean_score_tie_in_favour_of_the_earlier_question", () => {
    renderReport(
      report({
        evaluations: [
          evaluation({
            turnId: "turn-1",
            sequence: 1,
            dimensions: [dimension({ key: "a", displayName: "A", score: 7 })],
          }),
          evaluation({
            turnId: "turn-2",
            sequence: 2,
            dimensions: [dimension({ key: "a", displayName: "A", score: 5 })],
          }),
          evaluation({
            turnId: "turn-3",
            sequence: 3,
            dimensions: [dimension({ key: "a", displayName: "A", score: 5 })],
          }),
        ],
      }),
    );

    fireEvent.click(screen.getByRole("button", { name: "Work on your weakest answer" }));

    expect(globalThis.document.activeElement?.id).toBe("review-turn-2");
  });

  it("keeps_start_another_interview_primary_when_no_question_has_an_assessed_score", () => {
    renderReport(
      report({
        evaluations: [
          evaluation({
            turnId: "turn-1",
            dimensions: [dimension({ key: "a", displayName: "A", assessed: false, score: null })],
          }),
        ],
      }),
    );

    expect(screen.queryByRole("button", { name: "Work on your weakest answer" })).toBeNull();
    expect(screen.getByRole("link", { name: "See evidence" }).getAttribute("href")).toBe(
      "#report-questions",
    );
    const another = screen.getByRole("link", { name: "Start another interview" });
    expect(another.className.split(/\s+/)).toContain("bg-primary");
  });

  it("keeps_sentence_evidence_links_inline_with_extended_targets_clear_of_guidance", () => {
    const { container } = renderReport(
      report({
        report: document({
          dimensions: [
            dimension({
              key: "technical_accuracy",
              displayName: "Technical accuracy",
              score: 7,
              evidence: "Explained the trade-off.",
            }),
            dimension({
              key: "communication_clarity",
              displayName: "Communication clarity",
              score: 7,
              evidence: "Clear delivery.",
            }),
          ],
        }),
        evaluations: [
          evaluation({
            dimensions: [
              dimension({
                key: "technical_accuracy",
                displayName: "Technical accuracy",
                score: 7,
                evidence: "Explained the trade-off.",
              }),
            ],
          }),
        ],
      }),
      {
        rubric: rubricFor([
          { key: "technical_accuracy", displayName: "Technical accuracy" },
          { key: "communication_clarity", displayName: "Communication clarity" },
        ]),
      },
    );

    const viewEvidence = screen.getByRole("link", { name: "View evidence" });
    expect(viewEvidence.closest("p")?.textContent).toContain("Explained the trade-off.");
    for (const link of [
      viewEvidence,
      ...screen.getAllByRole("link", { name: "View questions" }),
    ]) {
      expect(link.className).toContain("tap-link");
      expect(link.className).not.toContain("inline-flex");
      expect(link.className).not.toContain("min-h-11");
      expect(link.className).not.toContain("items-center");
    }
    const dimensionGuard = viewEvidence.closest("p")?.nextElementSibling as HTMLElement;
    expect(dimensionGuard.className).toContain("empty:hidden");
    expect(dimensionGuard.className).toContain("pt-2.5");
    // The only assessed dimension is the weakest, so its guidance is shown open.
    expect(dimensionGuard.querySelector("[data-rubric-open]")).not.toBeNull();

    const language = container.querySelector("#report-language") as HTMLElement;
    const languageLinks = within(language).getAllByRole("link", { name: "View questions" });
    expect(languageLinks).toHaveLength(1);
    expect(languageLinks[0].closest("p")?.textContent).toContain("Clear delivery.");
    // Language guidance is hidden until the one control shows it, in the same guarded row.
    expect(languageLinks[0].closest("p")?.nextElementSibling).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Show guidance for all dimensions" }));
    const languageGuard = languageLinks[0].closest("p")?.nextElementSibling as HTMLElement;
    expect(languageGuard.className).toContain("empty:hidden");
    expect(languageGuard.className).toContain("pt-2.5");
    expect(languageGuard.querySelector("[data-rubric-open]")).not.toBeNull();
  });

  it("weakest_answer_action_still_works_when_ai_is_blocked", () => {
    const blocked = {
      keyState: "missing",
      keySource: "none",
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    } as const;
    const { container } = render(
      <AiAccessProvider initialAiAccess={{ ...blocked }} initialAiConsentState="current">
        <ReportView
          interview={detail()}
          turns={[]}
          report={report({
            evaluations: [
              evaluation({
                turnId: "turn-1",
                sequence: 1,
                dimensions: [dimension({ key: "a", displayName: "A", score: 6 })],
              }),
              evaluation({
                turnId: "turn-2",
                sequence: 2,
                dimensions: [dimension({ key: "a", displayName: "A", score: 4 })],
              }),
            ],
          })}
          error={null}
          loadFailed={false}
          hasAnsweredTurn
          onRetry={vi.fn()}
          onReload={vi.fn()}
          onUpdated={vi.fn()}
        />
      </AiAccessProvider>,
    );

    fireEvent.click(screen.getByRole("button", { name: "Work on your weakest answer" }));

    const target = container.querySelector("#review-turn-2") as HTMLElement;
    expect((target.querySelector("details") as HTMLDetailsElement).open).toBe(true);
    expect(globalThis.document.activeElement).toBe(target);
  });

  it("does_not_compare_an_earlier_report_against_a_later_comparable_as_previous", () => {
    renderReport(
      report({
        comparable: [comparable({ endedAt: "2026-12-13T00:00:00Z", overall: 7.5 })],
      }),
      { interview: { endedAt: "2026-12-05T00:00:00Z", targetLevel: "senior" } },
    );

    expect(screen.queryByText(/vs previous/)).toBeNull();
    expect(screen.getByRole("heading", { name: "Comparable interviews" })).toBeTruthy();
  });

  it("renders_comparable_interviews_with_the_sample_size_caveat", () => {
    renderReport(
      report({
        comparable: [
          comparable(),
          comparable({ interviewId: "interview-10", endedAt: "2026-12-08T02:00:00Z", overall: 7.25 }),
        ],
      }),
      { interview: { targetLevel: "senior" } },
    );

    expect(screen.getByRole("heading", { name: "Comparable interviews" })).toBeTruthy();
    expect(
      screen.getByText(
        "Compared with 2 interviews using the same Career Profile, Target Level and rubric version.",
      ),
    ).toBeTruthy();
    expect(screen.getByText(/Dec 11, 2026/).closest("li")?.textContent).toContain("6.8");
    expect(screen.getByText(/Dec 8, 2026/).closest("li")?.textContent).toContain("7.3");
    expect(screen.getByText("Small comparable samples are directional only.")).toBeTruthy();
  });

  it("uses_the_singular_caveat_for_one_comparable", () => {
    renderReport(report({ comparable: [comparable()] }), { interview: { targetLevel: "senior" } });

    expect(
      screen.getByText(
        "Compared with 1 interview using the same Career Profile, Target Level and rubric version.",
      ),
    ).toBeTruthy();
  });

  it("hides_comparables_for_learning_mode_or_an_ai_assessed_target", () => {
    renderReport(report({ comparable: [comparable()] }), {
      interview: { mode: "learning", targetLevel: "senior" },
    });
    expect(screen.queryByRole("heading", { name: "Comparable interviews" })).toBeNull();

    cleanup();
    renderReport(report({ comparable: [comparable()] }), {
      interview: { targetLevel: "ai_assessed" },
    });
    expect(screen.queryByRole("heading", { name: "Comparable interviews" })).toBeNull();
  });

  it("hides_comparables_unless_the_current_report_is_completed", () => {
    renderReport(report({ status: "failed", report: null, evaluations: [], comparable: [comparable()] }), {
      interview: { targetLevel: "senior" },
    });

    expect(screen.queryByRole("heading", { name: "Comparable interviews" })).toBeNull();
  });

  it("renders_nothing_for_an_empty_comparable_list", () => {
    renderReport(report(), { interview: { targetLevel: "senior" } });

    expect(screen.queryByRole("heading", { name: "Comparable interviews" })).toBeNull();
  });

  it("shows_the_study_prompt_with_preview_actions_notice_and_print_hiding", () => {
    const { container } = renderReport(report());

    const section = container.querySelector<HTMLElement>("#report-study");
    expect(section).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Study prompt" })).toBeTruthy();
    expect(section?.classList.contains("print:hidden")).toBe(true);
    expect(section?.textContent).toContain(
      "Copying this prompt shares the included interview topics and report evidence with another AI.",
    );
    const details = section?.querySelector("details") as HTMLDetailsElement;
    expect(details).toBeTruthy();
    expect(details.open).toBe(false);
    expect(within(details).getByText("Show study prompt")).toBeTruthy();
    expect(details.querySelector(".lucide-chevron-right")).toBeTruthy();
    const preview = details.querySelector<HTMLPreElement>("pre");
    expect(preview?.getAttribute("aria-label")).toBe("Study prompt preview");
    expect(preview?.textContent).toContain("# Interview study prompt");
    expect(preview?.textContent).toContain("ASD-STE100 Simplified Technical English");
    const copy = screen.getByRole("button", { name: "Copy prompt" });
    expect(copy.className.split(/\s+/)).toContain("border-border-control");
    expect(copy.className.split(/\s+/)).not.toContain("bg-primary");
    expect(screen.getByRole("button", { name: "Download .md" })).toBeTruthy();
  });

  it("includes_profile_expectations_and_rubric_in_the_study_prompt_preview", () => {
    const { container } = renderReport(
      report({
        report: document({
          dimensions: [dimension({ displayName: "System design", weight: 0.25 })],
        }),
      }),
      {
        interview: {
          coverage: [
            {
              competencyKey: "system-design",
              displayName: "System design",
              weight: 0.25,
              minutes: 10,
            },
          ],
        },
        profileName: "AI Engineer",
        competencyGuidance: [
          {
            competencyKey: "system-design",
            description: "System design description.",
            levelExpectations: { senior: "Senior design expectation." },
          },
        ],
      },
    );

    const preview = container.querySelector<HTMLPreElement>("#report-study pre");
    expect(preview?.textContent).toContain("- Career Profile: AI Engineer");
    expect(preview?.textContent).toContain("## Target-level expectations");
    expect(preview?.textContent).toContain("Senior design expectation.");
    expect(preview?.textContent).toContain("## Rubric weights");
    expect(preview?.textContent).toContain("- System design: 25%");
  });

  it("copies_the_study_prompt_and_announces_success", async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(globalThis.navigator, "clipboard", {
      configurable: true,
      value: { writeText },
    });
    const { container } = renderReport(report());
    const preview = container.querySelector<HTMLPreElement>("#report-study pre")!;

    fireEvent.click(screen.getByRole("button", { name: "Copy prompt" }));

    expect(writeText).toHaveBeenCalledWith(preview.textContent);
    expect(await screen.findByText("Copied to clipboard.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Copied" })).toBeTruthy();
  });

  it("shows_a_manual_copy_hint_when_the_clipboard_is_unavailable", async () => {
    Object.defineProperty(globalThis.navigator, "clipboard", {
      configurable: true,
      value: undefined,
    });
    const { container } = renderReport(report());
    const details = container.querySelector("#report-study details") as HTMLDetailsElement;
    expect(details.open).toBe(false);

    fireEvent.click(screen.getByRole("button", { name: "Copy prompt" }));

    expect(
      await screen.findByText("Could not copy. Select the prompt below and copy it manually."),
    ).toBeTruthy();
    expect(details.open).toBe(true);
  });

  it("downloads_the_study_prompt_as_markdown", async () => {
    const originalCreate = Object.getOwnPropertyDescriptor(URL, "createObjectURL");
    const originalRevoke = Object.getOwnPropertyDescriptor(URL, "revokeObjectURL");
    const originalCreateElement = globalThis.document.createElement.bind(globalThis.document);
    const anchors: HTMLAnchorElement[] = [];
    const createObjectURL = vi.fn((blob: Blob) => {
      expect(blob).toBeInstanceOf(Blob);
      return "blob:study-prompt";
    });
    const revokeObjectURL = vi.fn();
    Object.defineProperty(URL, "createObjectURL", { configurable: true, value: createObjectURL });
    Object.defineProperty(URL, "revokeObjectURL", { configurable: true, value: revokeObjectURL });
    const createElement = vi
      .spyOn(globalThis.document, "createElement")
      .mockImplementation(((tagName: string, options?: ElementCreationOptions) => {
        const element = originalCreateElement(tagName, options);
        if (tagName.toLowerCase() === "a") anchors.push(element as HTMLAnchorElement);
        return element;
      }) as typeof globalThis.document.createElement);
    const click = vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(() => undefined);

    try {
      const { container } = renderReport(report());
      const previewText = container.querySelector<HTMLPreElement>("#report-study pre")!.textContent;

      fireEvent.click(screen.getByRole("button", { name: "Download .md" }));

      expect(createObjectURL).toHaveBeenCalledTimes(1);
      const blob = createObjectURL.mock.calls[0][0];
      expect(blob.type).toBe("text/markdown;charset=utf-8");
      expect(await blob.text()).toBe(previewText);
      expect(click).toHaveBeenCalledTimes(1);
      const download = anchors.find(
        (anchor) => anchor.getAttribute("download") === "interview-study-prompt.md",
      );
      expect(download).toBeTruthy();
      expect(download?.getAttribute("href")).toBe("blob:study-prompt");
      expect(revokeObjectURL).toHaveBeenCalledWith("blob:study-prompt");
    } finally {
      createElement.mockRestore();
      click.mockRestore();
      if (originalCreate) {
        Object.defineProperty(URL, "createObjectURL", originalCreate);
      } else {
        Reflect.deleteProperty(URL, "createObjectURL");
      }
      if (originalRevoke) {
        Object.defineProperty(URL, "revokeObjectURL", originalRevoke);
      } else {
        Reflect.deleteProperty(URL, "revokeObjectURL");
      }
    }
  });

  it("shows_no_study_prompt_until_the_report_is_completed", () => {
    const failed = renderReport(report({ status: "failed", report: null, evaluations: [] }));
    expect(failed.container.querySelector("#report-study")).toBeNull();
    expect(screen.queryByRole("heading", { name: "Study prompt" })).toBeNull();

    cleanup();
    const pending = renderReport(report({ status: "pending", report: null, evaluations: [] }));
    expect(pending.container.querySelector("#report-study")).toBeNull();
  });

  it("re_answer_button_creates_a_drill_and_navigates", async () => {
    apiFetchMock.mockResolvedValueOnce({ id: "drill-1" });
    renderReport(report());

    fireEvent.click(screen.getByRole("button", { name: "Re-answer this question" }));

    await waitFor(() => expect(push).toHaveBeenCalledWith("/practice/drill-1"));
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/interviews/interview-1/turns/turn-1/practice-drills",
      { method: "POST" },
    );
  });

  it("re_answer_button_shows_error_when_create_fails", async () => {
    apiFetchMock.mockRejectedValueOnce(new Error("offline"));
    renderReport(report());

    fireEvent.click(screen.getByRole("button", { name: "Re-answer this question" }));

    expect(await screen.findByRole("alert")).toBeTruthy();
    expect(screen.getByRole("alert").textContent).toContain(
      "Couldn't start a practice drill. Try again.",
    );
    expect(push).not.toHaveBeenCalled();
    expect(
      (screen.getByRole("button", { name: "Re-answer this question" }) as HTMLButtonElement).disabled,
    ).toBe(false);
  });

  it("re_answer_button_is_print_hidden_and_only_completed_reports_show_it", () => {
    renderReport(report());
    expect(screen.getByRole("button", { name: "Re-answer this question" }).className).toContain(
      "print:hidden",
    );

    cleanup();
    renderReport(report({ status: "failed", evaluations: [evaluation()] }));
    expect(screen.queryByRole("button", { name: "Re-answer this question" })).toBeNull();
  });

  it("re_answer_button_disables_while_creating", async () => {
    apiFetchMock.mockImplementationOnce(() => new Promise(() => undefined));
    renderReport(report());
    const button = screen.getByRole("button", {
      name: "Re-answer this question",
    }) as HTMLButtonElement;

    fireEvent.click(button);

    await waitFor(() => expect(button.disabled).toBe(true));
    expect(button.getAttribute("aria-busy")).toBe("true");
    expect(button.textContent).toContain("Starting…");
    fireEvent.click(button);
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
  });

  it("renders_study_this_gap_in_the_completed_answer_row_only_for_current_competencies", () => {
    const interview = {
      coverage: [
        { competencyKey: "system-design", displayName: "System design", weight: 0.25, minutes: 10 },
      ],
    };

    const { unmount } = renderReport(report(), {
      interview,
      studyHubCompetencyKeys: ["system-design"],
    });
    const link = screen.getByRole("link", { name: "Study this gap: System design" });
    expect(link.getAttribute("href")).toBe(
      "/career-profiles/dotnet-backend-engineer/competencies/system-design",
    );
    const button = screen.getByRole("button", { name: "Re-answer this question" });
    expect(link.parentElement).toBe(button.parentElement);
    unmount();

    for (const keys of [["dotnet.other"], null, undefined] as const) {
      cleanup();
      renderReport(report(), { interview, studyHubCompetencyKeys: keys });
      expect(screen.getByRole("button", { name: "Re-answer this question" })).toBeTruthy();
      expect(screen.queryByRole("link", { name: /Study this gap/ })).toBeNull();
    }

    cleanup();
    renderReport(report({ status: "failed", report: null, evaluations: [evaluation()] }), {
      interview,
      studyHubCompetencyKeys: ["system-design"],
    });
    expect(screen.queryByRole("link", { name: /Study this gap/ })).toBeNull();
  });

  it("links_missed_coverage_chips_to_the_hub_only_when_current_and_leaves_covered_chips", () => {
    const missedReport = report({
      report: document({
        coverage: { coveredCompetencies: ["system-design"], missedCompetencies: ["testing"] },
      }),
    });
    const interview = {
      coverage: [
        { competencyKey: "system-design", displayName: "System design", weight: 0.25, minutes: 10 },
        { competencyKey: "testing", displayName: "Testing", weight: 0.2, minutes: 8 },
      ],
    };

    const { unmount } = renderReport(missedReport, {
      interview,
      studyHubCompetencyKeys: ["testing"],
    });
    const missed = screen.getByRole("link", { name: "Study this gap: Testing" });
    expect(missed.getAttribute("href")).toBe(
      "/career-profiles/dotnet-backend-engineer/competencies/testing",
    );
    expect(screen.queryByRole("link", { name: "Study this gap: System design" })).toBeNull();
    expect(screen.getAllByText("System design").length).toBeGreaterThan(0);
    expect(screen.queryByRole("link", { name: "Study this gap: system-design" })).toBeNull();
    unmount();

    cleanup();
    renderReport(missedReport, { interview, studyHubCompetencyKeys: ["dotnet.other"] });
    expect(screen.queryByRole("link", { name: /Study this gap/ })).toBeNull();
    expect(screen.getAllByText("Testing").length).toBeGreaterThan(0);
  });

  it("renders_report_item_explainer_toggles_for_the_completed_report_items", () => {
    renderReport(placementReport());

    // One toggle per section; a section with one item keeps that item's name. Technical and
    // language dimensions share the Dimensions card, so they share one toggle.
    expect(screen.getAllByRole("button", { name: "Explain this (dimensions)" })).toHaveLength(1);
    expect(
      screen.queryByRole("button", { name: "Explain this (System design evidence)" }),
    ).toBeNull();
    expect(
      screen.getAllByRole("button", { name: "Explain this (priority improvement 1)" }),
    ).toHaveLength(1);
    expect(
      screen.queryByRole("button", { name: "Explain this (priority improvement 2)" }),
    ).toBeNull();
    // Question 1 has an improvement and a stronger answer, so it shows one section toggle.
    expect(screen.getAllByRole("button", { name: "Explain this (question 1)" })).toHaveLength(1);
    expect(
      screen.queryByRole("button", { name: "Explain this (question 1, improvement 1)" }),
    ).toBeNull();
    expect(
      screen.queryByRole("button", { name: "Explain this (question 1, stronger answer)" }),
    ).toBeNull();
    // Question 2 has nothing to explain.
    expect(screen.queryByRole("button", { name: /^Explain this \(question 2/ })).toBeNull();
    expect(requestReportItemExplainerMock).not.toHaveBeenCalled();
  });

  it("section_explainer_asks_what_to_explain_and_sends_the_chosen_item", async () => {
    renderReport(placementReport());

    fireEvent.click(screen.getByRole("button", { name: "Explain this (question 1)" }));
    const select = screen.getByLabelText("What to explain") as HTMLSelectElement;
    expect([...select.options].map((option) => option.textContent)).toEqual([
      "Name the trade-off.",
      "Stronger answer",
    ]);
    fireEvent.change(select, { target: { value: "stronger-answer" } });
    fireEvent.click(
      screen.getByRole("button", {
        name: "Explain this simply for question 1, stronger answer",
      }),
    );

    await waitFor(() => expect(requestReportItemExplainerMock).toHaveBeenCalledTimes(1));
    expect(requestReportItemExplainerMock).toHaveBeenCalledWith("interview-1", "simpler", {
      itemKind: "stronger_answer",
      turnId: "turn-1",
    });
  });

  it("omits_report_item_toggles_for_unassessed_or_blank_dimensions", () => {
    renderReport(
      report({
        report: document({
          dimensions: [
            dimension({
              key: "unassessed",
              displayName: "Unassessed",
              assessed: false,
              score: null,
              evidence: "Text.",
            }),
            dimension({ key: "blank", displayName: "Blank", evidence: "  " }),
          ],
          weaknesses: [],
        }),
        evaluations: [],
      }),
    );

    expect(screen.queryByRole("button", { name: /^Explain this \(/ })).toBeNull();
  });

  it("omits_report_item_toggles_for_pending_and_failed_reports", () => {
    for (const status of ["pending", "failed"] as const) {
      cleanup();
      const view = renderReport(report({ status, report: null, evaluations: [] }));
      expect(view.queryAllByRole("button", { name: /^Explain this \(/ })).toHaveLength(0);
    }
  });

  it("requests_a_report_item_explainer_only_on_a_mode_click", async () => {
    renderReport(placementReport());

    expect(requestReportItemExplainerMock).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole("button", { name: "Explain this (priority improvement 1)" }));
    expect(requestReportItemExplainerMock).not.toHaveBeenCalled();
    fireEvent.click(
      screen.getByRole("button", { name: "Explain this simply for priority improvement 1" }),
    );

    await waitFor(() => expect(requestReportItemExplainerMock).toHaveBeenCalledTimes(1));
    expect(requestReportItemExplainerMock).toHaveBeenCalledWith("interview-1", "simpler", {
      itemKind: "priority_improvement",
      itemIndex: 0,
    });
  });

  it("resets_report_item_toggles_collapsed_for_a_newer_report_attempt", () => {
    const first = placementReport();
    const view = renderReport(first);
    fireEvent.click(screen.getByRole("button", { name: "Explain this (priority improvement 1)" }));
    expect(
      screen.getByRole("button", { name: "Explain this simply for priority improvement 1" }),
    ).toBeTruthy();

    view.rerender(
      <ReportView
        interview={detail()}
        turns={[]}
        report={{ ...first, id: "report-2" }}
        error={null}
        loadFailed={false}
        hasAnsweredTurn
        onRetry={vi.fn()}
        onReload={vi.fn()}
        onUpdated={vi.fn()}
      />,
    );

    expect(
      screen.queryByRole("button", { name: "Explain this simply for priority improvement 1" }),
    ).toBeNull();
    expect(
      screen
        .getByRole("button", { name: "Explain this (priority improvement 1)" })
        .getAttribute("aria-expanded"),
    ).toBe("false");
  });
});

describe("ReportView Signal Points", () => {
  it("says how many points the Interview counts for, and the new tier", () => {
    renderReport(report({ signalPoints: { earned: 74, counted: true, newTier: "Silver" } }), {
      profileName: ".NET Backend Engineer",
    });

    expect(screen.getByText("This Interview counts for 74 Signal Points.")).toBeTruthy();
    expect(screen.getByText("You reached Silver on .NET Backend Engineer.")).toBeTruthy();
  });

  it("says when three higher Interviews already count", () => {
    renderReport(report({ signalPoints: { earned: 74, counted: false } }));

    expect(
      screen.getByText(
        "This Interview did not add to your weekly points because three higher Interviews already count this week.",
      ),
    ).toBeTruthy();
    expect(screen.queryByText(/counts for/)).toBeNull();
  });

  it("shows no note without signalPoints", () => {
    renderReport(report({ signalPoints: null }));

    expect(screen.queryByText(/Signal Points|weekly points|You reached/)).toBeNull();
  });
});

describe("ReportView sample mode", () => {
  const studyHubKeys = sampleInterview.coverage.map((item) => item.competencyKey);

  function renderSample(sample: boolean, value: InterviewReportView = sampleReport) {
    return render(
      <ReportView
        sample={sample}
        interview={sampleInterview}
        turns={sampleTurns}
        report={value}
        error={null}
        loadFailed={false}
        hasAnsweredTurn
        onRetry={vi.fn()}
        onReload={vi.fn()}
        onUpdated={vi.fn()}
        studyHubCompetencyKeys={studyHubKeys}
      />,
    );
  }

  const learnerActions = () => [
    ...screen.queryAllByRole("button", { name: /^Retry$|Re-answer this question|Explain this/ }),
    ...screen.queryAllByRole("link", { name: /Start another interview|Study this gap|All interviews/ }),
    ...screen.queryAllByText(/Explain this|Study this gap|Re-answer this question/),
  ];

  it("R17 R18 R22 keeps the learner actions out of the DOM in sample mode only", () => {
    renderSample(false);
    expect(screen.getByRole("link", { name: "Start another interview" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "All interviews" })).toBeTruthy();
    expect(screen.getAllByRole("link", { name: /Study this gap/ }).length).toBeGreaterThan(0);
    expect(
      screen.getAllByRole("button", { name: "Re-answer this question", hidden: true }).length,
    ).toBeGreaterThan(0);
    expect(screen.getAllByText(/Explain this/).length).toBeGreaterThan(0);
    cleanup();

    renderSample(true);
    expect(learnerActions()).toEqual([]);
    expect(screen.getByRole("region", { name: "Interview report" }).textContent).not.toMatch(
      /Explain this|Study this gap|Re-answer this question|Start another interview|All interviews/,
    );
  });

  it("R19 does not list Transcript in sample mode", () => {
    renderSample(false);
    expect(screen.getByRole("option", { name: "Transcript" })).toBeTruthy();
    cleanup();

    renderSample(true);
    expect(screen.queryByRole("option", { name: "Transcript" })).toBeNull();
    expect(screen.queryByRole("link", { name: "Transcript" })).toBeNull();
  });

  it("R20 keeps the jump links, the weakest answer action, print and the study prompt", () => {
    renderSample(true);

    const nav = screen.getByRole("navigation", { name: "Report sections" });
    expect(within(nav).getAllByRole("link")).toHaveLength(5);
    expect(screen.getByRole("button", { name: "Work on your weakest answer" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Print report" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Copy prompt" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Back to the top of the report" })).toBeTruthy();
  });

  it("R18 R21 does not poll or retry a pending report in sample mode", async () => {
    vi.useFakeTimers();
    renderSample(true, { ...sampleReport, status: "pending", report: null, evaluations: [] });

    await act(async () => {
      await vi.advanceTimersByTimeAsync(5 * 60_000);
    });

    expect(apiFetchMock).not.toHaveBeenCalled();
    expect(screen.queryByRole("button", { name: "Retry" })).toBeNull();
  });
});

describe("ReportView behavioral round", () => {
  const star: Star = {
    situation: { rating: "clear", evidence: "Named the release week." },
    task: { rating: "clear", evidence: "Named the goal." },
    action: { rating: "weak", evidence: "Steps stayed general." },
    result: { rating: "missing", evidence: "No outcome." },
    ownership: "mixed",
    measurableResult: false,
    completeness: 2.5,
  };

  const scored = (turnId: string, sequence: number, competencyKey: string, score: number) =>
    evaluation({
      turnId,
      sequence,
      competencyKey,
      dimensions: [dimension({ key: "a", displayName: "A", score })],
    });

  it("shows_the_star_row_only_for_an_evaluation_with_star", () => {
    const { container } = renderReport(
      report({
        evaluations: [
          evaluation(),
          evaluation({
            turnId: "turn-2",
            sequence: 2,
            competencyKey: "behavioral.conflict",
            star,
          }),
        ],
      }),
    );

    expect(screen.getAllByRole("heading", { name: "STAR structure" })).toHaveLength(1);
    expect(container.querySelector("#review-turn-2")?.textContent).toContain("STAR structure");
  });

  it("names_a_behavioral_key_by_its_display_name", () => {
    const { container } = renderReport(
      report({
        report: document({
          coverage: { coveredCompetencies: [], missedCompetencies: ["behavioral.conflict"] },
        }),
      }),
    );

    expect(screen.getByText("Behavioral: conflict")).toBeTruthy();
    expect(container.textContent).not.toContain("behavioral.");
  });

  it("never_picks_the_opening_or_closing_answer_as_the_weakest", () => {
    const { container } = renderReport(
      report({
        evaluations: [
          scored("turn-1", 1, "behavioral.introduction", 1),
          scored("turn-2", 2, "behavioral.conflict", 5),
          scored("turn-3", 3, "system-design", 8),
          scored("turn-4", 4, "behavioral.your-questions", 1),
        ],
      }),
    );

    const details = [...container.querySelectorAll<HTMLDetailsElement>("#report-questions details")];
    expect(details.map((item) => item.open)).toEqual([false, true, false, false]);
  });
});

describe("score check in the report", () => {
  const action = { name: "Check this score again" };

  it("R12 R16 offers a second check and says an AI gives the scores", () => {
    renderReport(report());

    expect(screen.getByRole("button", action)).toBeTruthy();
    expect(screen.getAllByText("An AI gives these scores. It can be wrong.")).toHaveLength(1);
  });

  it("R12 offers none for a question without scores", () => {
    renderReport(report({ evaluations: [evaluation({ dimensions: [] })] }));

    expect(screen.queryByRole("button", action)).toBeNull();
    expect(screen.queryByText("An AI gives these scores. It can be wrong.")).toBeNull();
  });

  it("R14 R15 shows the stored check of a question, marked when the first one is old", () => {
    const side = { dimensions: [dimension()], strengths: [], weaknesses: [], overall: 6 };
    renderReport(
      report({
        evaluations: [
          evaluation({
            scoreCheck: {
              turnId: "turn-1",
              reason: "too_low",
              first: side,
              second: side,
              agreement: "agree",
              createdAt: "2026-12-26T00:00:00Z",
              firstCheckOutdated: true,
            },
            firstCheckOutdated: true,
          }),
        ],
      }),
    );

    expect(screen.getByText("Both checks agree.")).toBeTruthy();
    expect(screen.getByText("The first check used an older version.")).toBeTruthy();
    expect(screen.queryByRole("button", action)).toBeNull();
  });
});

it("says_design_round_in_the_report_header_of_one", () => {
  renderReport(placementReport(), { interview: { format: "design_round" }, profileName: ".NET Backend Engineer" });

  expect(screen.getByText(".NET Backend Engineer · Design round")).toBeTruthy();
});

describe("ReportView design round", () => {
  const items = [
    { id: "a", text: "Names the order states.", status: "met", evidence: "You listed four states." },
    { id: "b", text: "Plans for a failed payment.", status: "partial", evidence: "You named a retry." },
    { id: "c", text: "Says how to find a lost order.", status: "missing", evidence: "You ended before this stage." },
  ].map((item) => ({
    ...item,
    status: item.status as "met" | "partial" | "missing",
    stage: "requirements",
    competencyKey: "dotnet.async-concurrency",
  }));

  function renderRound(designCheck?: InterviewReportDocument["designCheck"]) {
    return renderReport(
      report({
        format: "design_round",
        report: document({ designCheck }),
        evaluations: [
          evaluation({ stage: "requirements" }),
          evaluation({ turnId: "turn-2", sequence: 2, question: "What are the main parts?", stage: "high_level" }),
          evaluation({ turnId: "turn-3", sequence: 3, question: "Which store holds the orders?", stage: "high_level" }),
        ],
      }),
      { interview: { format: "design_round" }, studyHubCompetencyKeys: ["dotnet.async-concurrency"] },
    );
  }

  it("groups_the_questions_under_stage_headings", () => {
    const { container } = renderRound({ ran: true, items });

    const questions = within(container.querySelector("#report-questions") as HTMLElement);
    const headings = questions.getAllByRole("heading", { name: /^(Requirements|High-level design)$/ });
    expect(headings.map((heading) => heading.textContent)).toEqual(["Requirements", "High-level design"]);
    const [first, second] = [...container.querySelectorAll("#report-questions li[id^='review-']")];
    expect(first.contains(headings[0])).toBe(true);
    expect(second.contains(headings[1])).toBe(true);
  });

  it("shows_the_board_of_a_question_read_only_with_its_list", () => {
    const { container } = renderReport(
      report({
        format: "design_round",
        evaluations: [
          evaluation({
            stage: "high_level",
            board: { version: 1, nodes: [{ id: "n1", label: "Order store", kind: "database" }], links: [] },
          }),
        ],
      }),
      { interview: { format: "design_round" } },
    );

    const questions = within(container.querySelector("#report-questions") as HTMLElement);
    expect(questions.getByRole("list", { name: "Components", hidden: true }).textContent).toBe("Order store (Database)");
  });

  it("lists_each_checklist_item_with_its_status_word_and_evidence", () => {
    const { container } = renderRound({ ran: true, items });

    const checklist = within(container.querySelector("#report-design-checklist") as HTMLElement);
    expect(checklist.getByText("Design checklist")).toBeTruthy();
    const rows = checklist.getAllByRole("listitem").map((row) => row.textContent);
    expect(rows[0]).toContain("Met");
    expect(rows[0]).toContain("Names the order states.");
    expect(rows[0]).toContain("You listed four states.");
    expect(rows[1]).toContain("Partly met");
    expect(rows[2]).toContain("Missing");
    expect(rows[2]).toContain("You ended before this stage.");

    const links = checklist.getAllByRole("link", { name: /Study this gap/ });
    expect(links).toHaveLength(1);
    expect(links[0].getAttribute("href")).toBe(
      "/career-profiles/dotnet-backend-engineer/competencies/dotnet.async-concurrency",
    );
  });

  it("says_that_the_design_check_did_not_run", () => {
    renderRound({ ran: false, items: [] });

    expect(screen.getByText("The design check did not run.")).toBeTruthy();
  });

  it("shows_no_checklist_or_stage_heading_for_a_report_without_them", () => {
    renderReport(report());

    expect(screen.queryByText("Design checklist")).toBeNull();
    expect(screen.queryByRole("heading", { name: "Requirements" })).toBeNull();
  });
});

// The opening question of a design round is a title, goal and context on their own lines.
const runOn = "Order service\n\nDesign an order service.";

it("keeps_the_line_breaks_of_a_question", () => {
  renderReport(report({ evaluations: [evaluation({ question: runOn })] }));

  const shown = screen.getByText((_, element) => element?.tagName === "SPAN" && element.textContent === runOn);
  expect(shown.classList.contains("whitespace-pre-line")).toBe(true);
});

it.each([
  [7.4, "Needs work: Beta 7.4"],
  [7.5, "Lowest: Beta 7.5"],
])("names a lowest score of %s as %s (R47)", (score, sentence) => {
  renderReport(
    report({
      report: document({
        dimensions: [
          dimension({ key: "a", displayName: "Alpha", score: 9 }),
          dimension({ key: "b", displayName: "Beta", score }),
        ],
      }),
    }),
  );

  expect(
    screen.getByText((_, element) => element?.tagName === "P" && element.textContent === sentence),
  ).toBeTruthy();
});
