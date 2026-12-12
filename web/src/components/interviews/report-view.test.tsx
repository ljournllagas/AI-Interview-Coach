// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import type {
  InterviewDetail,
  InterviewReportDocument,
  InterviewReportView,
  ReportDimension,
  ReportEvaluation,
} from "@/lib/interviews/types";

import { ReportView } from "./report-view";

vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  invalidateBootstrap: vi.fn(),
}));

const apiFetchMock = vi.mocked(apiFetch);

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
    weaknesses: ["No failure modes"],
    improvedAnswer: "Mention the read replica lag.",
    directive: { type: "none", competencyKey: null, note: null },
    ...overrides,
  };
}

function document(overrides: Partial<InterviewReportDocument> = {}): InterviewReportDocument {
  return {
    overall: 7.4,
    assessedLevel: "senior",
    dimensions: [dimension()],
    strengths: ["Explains trade-offs clearly"],
    weaknesses: ["Rarely mentions monitoring"],
    improvedAnswers: [{ turnId: "turn-1", example: "Mention the read replica lag." }],
    recommendedPractice: "Practice failure-mode walkthroughs.",
    coverage: { coveredCompetencies: ["system-design"], missedCompetencies: [] },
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
    createdAt: "2026-12-12T00:30:00Z",
    updatedAt: "2026-12-12T00:30:05Z",
    ...overrides,
  };
}

function renderReport(
  value: InterviewReportView | null | undefined,
  options: {
    interview?: Partial<InterviewDetail>;
    error?: string | null;
    loadFailed?: boolean;
    hasAnsweredTurn?: boolean;
    onRetry?: () => void;
    onReload?: () => void;
  } = {},
) {
  return render(
    <ReportView
      interview={detail(options.interview)}
      report={value}
      error={options.error ?? null}
      loadFailed={options.loadFailed ?? false}
      hasAnsweredTurn={options.hasAnsweredTurn ?? true}
      onRetry={options.onRetry ?? vi.fn()}
      onReload={options.onReload ?? vi.fn()}
      onUpdated={vi.fn()}
    />,
  );
}

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
});

describe("ReportView", () => {
  it("renders_the_full_report", () => {
    renderReport(report());

    expect(screen.getByText("Overall score: 7.4")).toBeTruthy();
    expect(screen.getByText("Assessed level: Senior")).toBeTruthy();
    expect(screen.getByText("System design")).toBeTruthy();
    expect(screen.getByText("8")).toBeTruthy();
    expect(screen.getByText("25%")).toBeTruthy();
    expect(screen.getByText("Explains trade-offs clearly")).toBeTruthy();
    expect(screen.getByText("Rarely mentions monitoring")).toBeTruthy();
    expect(screen.getByText("Mention the read replica lag.")).toBeTruthy();
    expect(screen.getByText("Practice failure-mode walkthroughs.")).toBeTruthy();
    expect(screen.getByText("Walk me through a recent design decision.")).toBeTruthy();
    expect(screen.getByText("system-design")).toBeTruthy();
  });

  it("an_unassessed_dimension_shows_not_assessed", () => {
    renderReport(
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

    const item = screen.getByText("How would you test it?").closest("li");
    expect(item).toBeTruthy();
    expect(item?.textContent).toContain("testing");
    expect(item?.textContent).toContain("Covered the happy path, not the failure cases.");
  });

  it("shows_an_error_from_a_failed_refresh", () => {
    renderReport(report({ status: "failed", report: null, evaluations: [] }), {
      error: "This report can't be retried yet.",
    });

    expect(screen.getByRole("alert").textContent).toBe("This report can't be retried yet.");
  });
});
