// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import { apiFetch } from "@/lib/api/client";
import type { LearningPlanItemView, LearningPlanView } from "@/lib/progress/types";

import { LearningPlanPanel } from "./learning-plan-panel";

const { refreshMock } = vi.hoisted(() => ({ refreshMock: vi.fn() }));

vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh: refreshMock }) }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

function item(overrides: Partial<LearningPlanItemView> = {}): LearningPlanItemView {
  return {
    id: "item-1",
    competencyKey: "dotnet.async-concurrency",
    competencyDisplayName: "Async and concurrency",
    category: "Concurrency",
    coverageWeight: 0.07,
    mastery: "proficient",
    masteryScore: 80,
    evidenceCount: 3,
    interviewEvidenceCount: 1,
    drillEvidenceCount: 1,
    codingEvidenceCount: 1,
    lastPracticedAt: "2026-12-12T00:30:00Z",
    nextReviewAt: "2026-12-19T00:30:00Z",
    reviewDue: true,
    createdAt: "2026-12-10T00:30:00Z",
    updatedAt: "2026-12-12T00:30:00Z",
    ...overrides,
  };
}

function plan(overrides: Partial<LearningPlanView> = {}): LearningPlanView {
  return {
    careerProfileKey: "dotnet-backend-engineer",
    displayName: ".NET Backend Engineer",
    profileVersionNumber: 3,
    completedCount: 0,
    items: [],
    suggested: [
      {
        competencyKey: "dotnet.async-concurrency",
        competencyDisplayName: "Async and concurrency",
        category: "Concurrency",
        coverageWeight: 0.07,
        priority: 0.07,
        assessedSkillCount: 1,
        skillCount: 2,
      },
    ],
    ...overrides,
  };
}

beforeEach(() => {
  apiFetchMock.mockReset();
  refreshMock.mockReset();
});

afterEach(cleanup);

describe("LearningPlanPanel", () => {
  it("saves suggested priorities and refreshes", async () => {
    let resolveSave: (value: LearningPlanView) => void = () => undefined;
    const pending = new Promise<LearningPlanView>((resolve) => {
      resolveSave = resolve;
    });
    apiFetchMock.mockReturnValue(pending);

    render(
      <LearningPlanPanel
        careerProfileKey="dotnet-backend-engineer"
        level="mid"
        plan={plan()}
      />,
    );

    expect(
      screen.getByText("No saved plan items yet. Save the assessed priorities to build your plan."),
    ).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Assessed priorities" })).toBeTruthy();
    expect(
      screen.getByText("Based on assessed evidence and exam weight, not your self-ratings."),
    ).toBeTruthy();
    expect(screen.getByText("Async and concurrency")).toBeTruthy();
    expect(screen.getByText(/1 of 2 linked skills assessed/)).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Save suggested plan" }));

    expect(await screen.findByRole("button", { name: "Saving…" })).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/learning-plan/sync?careerProfileKey=dotnet-backend-engineer",
      { method: "POST" },
    );
    resolveSave(plan());
    await waitFor(() => expect(refreshMock).toHaveBeenCalled());
  });

  it("shows the save error alert", async () => {
    apiFetchMock.mockRejectedValue(new Error("offline"));
    render(
      <LearningPlanPanel
        careerProfileKey="dotnet-backend-engineer"
        level="mid"
        plan={plan()}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Save suggested plan" }));

    expect((await screen.findByRole("alert")).textContent).toContain(
      "Couldn't save the learning plan. Try again.",
    );
  });

  it("shows completed-only and empty-suggested states without a save button", () => {
    render(
      <LearningPlanPanel
        careerProfileKey="dotnet-backend-engineer"
        level="mid"
        plan={plan({ completedCount: 2, suggested: [] })}
      />,
    );

    expect(screen.getByText("No active plan items.")).toBeTruthy();
    expect(
      screen.getByText("No further learning priorities are suggested from the current skill profile."),
    ).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Save suggested plan" })).toBeNull();

    cleanup();
    render(
      <LearningPlanPanel
        careerProfileKey="dotnet-backend-engineer"
        level="mid"
        plan={plan({ completedCount: 0, suggested: [] })}
      />,
    );
    expect(
      screen.getByText("No saved plan items yet. Save the assessed priorities to build your plan."),
    ).toBeTruthy();
  });

  it("renders active items once with next-best-action, evidence, practice and complete", async () => {
    let resolveComplete: (value: LearningPlanView) => void = () => undefined;
    const pending = new Promise<LearningPlanView>((resolve) => {
      resolveComplete = resolve;
    });
    apiFetchMock.mockReturnValue(pending);
    const first = item();
    const second = item({
      id: "item-2",
      competencyKey: "dotnet.memory-gc",
      competencyDisplayName: "Memory and GC",
      mastery: "not_started",
      masteryScore: null,
      evidenceCount: 0,
      interviewEvidenceCount: 0,
      drillEvidenceCount: 0,
      codingEvidenceCount: 0,
      lastPracticedAt: null,
      nextReviewAt: null,
      reviewDue: false,
    });

    render(
      <LearningPlanPanel
        careerProfileKey="dotnet-backend-engineer"
        level="senior"
        plan={plan({ items: [first, second] })}
      />,
    );

    expect(screen.getAllByText("Next best action")).toHaveLength(1);
    expect(screen.getByText("Review due — practice this competency again.")).toBeTruthy();
    const mastery = screen.getByText("Mastery 80/100");
    const evidence = screen.getByText(
      "Evidence: 3 · 1 interview, 1 drill, 1 Coding Lab attempt",
    );
    const lastPracticed = screen.getByText(/Last practiced/);
    const reviewDue = screen.getByText("Review due");
    const metadataRow = mastery.parentElement as HTMLElement;
    expect(metadataRow.className).toContain("flex-wrap");
    expect(metadataRow.className).toContain("text-sm");
    expect(metadataRow.className).toContain("text-text-muted");
    expect(evidence.parentElement).toBe(metadataRow);
    expect(lastPracticed.parentElement?.parentElement).toBe(metadataRow);
    expect(reviewDue.parentElement).toBe(lastPracticed.parentElement);
    for (const fact of [mastery, evidence, lastPracticed, reviewDue]) {
      expect(fact.className).not.toContain("text-xs");
      expect(fact.className).not.toContain("text-text-secondary");
      expect(fact.className).not.toContain("text-sm");
      expect(fact.className).not.toContain("text-text-muted");
    }
    expect(lastPracticed.parentElement?.className).not.toContain("text-xs");
    expect(lastPracticed.parentElement?.className).not.toContain("text-text-muted");
    expect(lastPracticed.parentElement?.className).not.toContain("text-sm");
    expect(
      screen.getByText("No evidence yet — practice or study this topic to start."),
    ).toBeTruthy();
    expect(screen.getByText("Not started")).toBeTruthy();
    expect(screen.getAllByText("Proficient")).toHaveLength(1);
    const practices = screen.getAllByRole("link", { name: /with a learning interview/ });
    expect(practices).toHaveLength(2);
    expect(practices[0].getAttribute("href")).toBe(
      "/interviews/new?profile=dotnet-backend-engineer&level=senior&mode=learning&competency=dotnet.async-concurrency",
    );
    expect(practices[1].getAttribute("aria-label")).toBe(
      "Practice Memory and GC with a learning interview",
    );
    expect(screen.queryByRole("link", { name: "Study" })).toBeNull();
    expect(screen.queryByRole("link", { name: /Study this gap/ })).toBeNull();
    const hubLinks = screen.getAllByRole("link", { name: /^Open competency hub for / });
    expect(hubLinks).toHaveLength(2);
    expect(
      screen.getByRole("link", { name: "Open competency hub for Async and concurrency" }).getAttribute("href"),
    ).toBe(
      "/career-profiles/dotnet-backend-engineer/competencies/dotnet.async-concurrency",
    );
    expect(
      screen.getByRole("link", { name: "Open competency hub for Memory and GC" }).getAttribute("href"),
    ).toBe("/career-profiles/dotnet-backend-engineer/competencies/dotnet.memory-gc");

    fireEvent.click(
      screen.getByRole("button", { name: "Mark complete for Async and concurrency" }),
    );
    expect(
      await screen.findByRole("button", {
        name: "Completing… for Async and concurrency",
      }),
    ).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/learning-plan/items/item-1/complete?careerProfileKey=dotnet-backend-engineer",
      { method: "POST" },
    );
    resolveComplete(plan());
    await waitFor(() => expect(refreshMock).toHaveBeenCalled());
  });

  it("shows start and maintain next-action copies", () => {
    const start = item({
      mastery: "not_started",
      masteryScore: null,
      reviewDue: false,
      nextReviewAt: null,
      lastPracticedAt: null,
    });
    render(
      <LearningPlanPanel
        careerProfileKey="dotnet-backend-engineer"
        level="mid"
        plan={plan({ items: [start] })}
      />,
    );
    expect(screen.getByText("Start with a targeted learning interview.")).toBeTruthy();

    cleanup();
    render(
      <LearningPlanPanel
        careerProfileKey="dotnet-backend-engineer"
        level="mid"
        plan={plan({ items: [item({ reviewDue: false })] })}
      />,
    );
    expect(screen.getByText("Maintain mastery with a spaced review.")).toBeTruthy();
    expect(screen.getByText(/Next review/)).toBeTruthy();
  });

  it("switches blocked plan items to key-free practice questions", () => {
    const weak = item({
      id: "item-2",
      competencyKey: "dotnet.memory-gc",
      competencyDisplayName: "Memory and GC",
      mastery: "not_started",
      masteryScore: null,
      evidenceCount: 0,
      interviewEvidenceCount: 0,
      drillEvidenceCount: 0,
      codingEvidenceCount: 0,
      lastPracticedAt: null,
      nextReviewAt: null,
      reviewDue: false,
    });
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
      >
        <LearningPlanPanel
          careerProfileKey="dotnet-backend-engineer"
          level="mid"
          plan={plan({ items: [weak, item()] })}
        />
      </AiAccessProvider>,
    );

    expect(screen.queryByText(/AI practice is off in limited mode/)).toBeNull();
    expect(
      screen.queryByText(/Interview Drills and Study stay available/),
    ).toBeNull();
    expect(screen.getByText("Start with Prep Bank practice questions.")).toBeTruthy();
    expect(screen.queryByText(/Start with a targeted learning interview/)).toBeNull();
    expect(screen.queryByRole("link", { name: /with a learning interview/ })).toBeNull();
    expect(screen.queryByRole("link", { name: /Add Gemini API key/ })).toBeNull();
    expect(screen.queryByRole("link", { name: /Review AI consent/ })).toBeNull();
    expect(screen.queryByRole("link", { name: /Study this gap/ })).toBeNull();
    expect(screen.queryByRole("link", { name: "Study" })).toBeNull();

    const practiceQuestions = screen.getAllByRole("link", { name: /^Practice questions for / });
    expect(practiceQuestions).toHaveLength(2);
    expect(
      screen.getByRole("link", { name: "Practice questions for Memory and GC" }).getAttribute("href"),
    ).toBe(
      "/drills?view=prep-bank&profile=dotnet-backend-engineer&competency=dotnet.memory-gc",
    );
    expect(
      screen
        .getByRole("link", { name: "Practice questions for Async and concurrency" })
        .getAttribute("href"),
    ).toBe(
      "/drills?view=prep-bank&profile=dotnet-backend-engineer&competency=dotnet.async-concurrency",
    );
    expect(practiceQuestions[0].classList.contains("bg-primary")).toBe(true);
    expect(practiceQuestions[1].classList.contains("bg-primary")).toBe(false);
    expect(practiceQuestions[1].classList.contains("border-border-control")).toBe(true);

    expect(screen.getAllByRole("link", { name: /^Open competency hub for / })).toHaveLength(2);
    expect(
      screen.getByRole("link", { name: "Open Interview Drills" }).getAttribute("href"),
    ).toBe("/drills?profile=dotnet-backend-engineer");
    expect(screen.getAllByRole("button", { name: /^Mark complete for / })).toHaveLength(2);
  });

  it("shows the complete error alert", async () => {
    apiFetchMock.mockRejectedValue(new Error("offline"));
    render(
      <LearningPlanPanel
        careerProfileKey="dotnet-backend-engineer"
        level="mid"
        plan={plan({ items: [item()] })}
      />,
    );

    fireEvent.click(
      screen.getByRole("button", { name: "Mark complete for Async and concurrency" }),
    );

    expect((await screen.findByRole("alert")).textContent).toContain(
      "Couldn't complete the plan item. Try again.",
    );
  });
});
