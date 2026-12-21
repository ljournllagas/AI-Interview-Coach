// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { LearningRecommendationView } from "@/lib/progress/types";

import { LearningRecommendations } from "./learning-recommendations";

const { refreshMock } = vi.hoisted(() => ({ refreshMock: vi.fn() }));

vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh: refreshMock }) }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

function recommendation(
  overrides: Partial<LearningRecommendationView> = {},
): LearningRecommendationView {
  return {
    id: "rec-1",
    careerProfileKey: "dotnet-backend-engineer",
    competencyKey: "dotnet.async-concurrency",
    competencyDisplayName: "Async and concurrency",
    skillId: "skill-1",
    skillKey: "async-await",
    skillDisplayName: "Async/await",
    title: "Practice cancellation tokens",
    activity: "Refactor a slow endpoint to cancel work on disconnect.",
    rationale: "Cancellation was missing in two reports.",
    recurrenceCount: 2,
    status: "active",
    sourceInterviewId: "interview-1",
    createdAt: "2026-12-12T00:30:00Z",
    updatedAt: "2026-12-12T00:30:00Z",
    completedAt: null,
    ...overrides,
  };
}

beforeEach(() => {
  apiFetchMock.mockReset();
  refreshMock.mockReset();
});

afterEach(cleanup);

describe("LearningRecommendations", () => {
  it("renders_tags_activity_rationale_and_recurrence_count", () => {
    render(
      <LearningRecommendations
        careerProfileKey="dotnet-backend-engineer"
        recommendations={[recommendation()]}
      />,
    );

    expect(screen.getByText("Practice cancellation tokens")).toBeTruthy();
    expect(screen.getByText("Async and concurrency")).toBeTruthy();
    expect(screen.getByText("Async/await")).toBeTruthy();
    expect(screen.getByText("Refactor a slow endpoint to cancel work on disconnect.")).toBeTruthy();
    expect(screen.getByText("Cancellation was missing in two reports.")).toBeTruthy();
    expect(screen.getByText("Repeated 2 times")).toBeTruthy();
    expect(screen.getByText("What to do")).toBeTruthy();
    expect(screen.getByText("Why it helps")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Mark complete" })).toBeTruthy();
  });

  it("shows_an_empty_state_when_there_are_no_active_recommendations", () => {
    render(<LearningRecommendations careerProfileKey="dotnet-backend-engineer" recommendations={[]} />);

    expect(screen.getByText(/No active learning recommendations yet/)).toBeTruthy();
  });

  it("uses report-aware empty copy when completed reports exist", () => {
    render(
      <LearningRecommendations
        careerProfileKey="dotnet-backend-engineer"
        recommendations={[]}
        hasCompletedReports
      />,
    );

    expect(
      screen.getByText(/No activities generated from your reports yet/),
    ).toBeTruthy();
  });

  it("marks_a_recommendation_complete_with_the_profile_key_and_refreshes", async () => {
    apiFetchMock.mockResolvedValue(recommendation({ status: "completed" }));

    render(
      <LearningRecommendations
        careerProfileKey="dotnet-backend-engineer"
        recommendations={[recommendation()]}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Mark complete" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        "/api/v1/learning-recommendations/rec-1/complete?careerProfileKey=dotnet-backend-engineer",
        { method: "POST" },
      ),
    );
    expect(refreshMock).toHaveBeenCalledTimes(1);
    await waitFor(() =>
      expect(screen.queryByText("Practice cancellation tokens")).toBeNull(),
    );
  });

  it("shows_an_error_when_completing_fails", async () => {
    apiFetchMock.mockRejectedValue(
      new ApiError(404, "Learning recommendation not found.", "LEARNING_RECOMMENDATION_NOT_FOUND"),
    );

    render(
      <LearningRecommendations
        careerProfileKey="dotnet-backend-engineer"
        recommendations={[recommendation()]}
      />,
    );

    const item = screen.getByText("Practice cancellation tokens").closest("li")!;
    fireEvent.click(within(item).getByRole("button", { name: "Mark complete" }));

    expect(await screen.findByRole("alert")).toBeTruthy();
    expect(screen.getByText("Learning recommendation not found.")).toBeTruthy();
    expect(refreshMock).not.toHaveBeenCalled();
    expect(screen.getByText("Practice cancellation tokens")).toBeTruthy();
  });

  it("renders_study_this_gap_only_when_the_competency_is_currently_published", () => {
    const { unmount } = render(
      <LearningRecommendations
        careerProfileKey="dotnet-backend-engineer"
        recommendations={[recommendation()]}
        validCompetencyKeys={["dotnet.async-concurrency"]}
      />,
    );

    const link = screen.getByRole("link", { name: "Study this gap: Practice cancellation tokens" });
    expect(link.getAttribute("href")).toBe(
      "/career-profiles/dotnet-backend-engineer/competencies/dotnet.async-concurrency",
    );
    expect(screen.getByRole("button", { name: "Mark complete" })).toBeTruthy();
    unmount();

    const cases: (readonly string[] | null | undefined)[] = [["dotnet.other"], [], null, undefined];
    for (const validCompetencyKeys of cases) {
      cleanup();
      render(
        <LearningRecommendations
          careerProfileKey="dotnet-backend-engineer"
          recommendations={[recommendation()]}
          validCompetencyKeys={validCompetencyKeys}
        />,
      );
      expect(screen.queryByRole("link", { name: /Study this gap/ })).toBeNull();
      expect(screen.getByRole("button", { name: "Mark complete" })).toBeTruthy();
    }
  });
});
