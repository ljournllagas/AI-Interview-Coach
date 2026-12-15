// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { InterviewHistoryItem, InterviewReportView } from "@/lib/interviews/types";

import ProgressPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/progress" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);

function interview(
  id: string,
  careerProfileKey: string,
  careerProfileDisplayName: string,
): InterviewHistoryItem {
  return {
    id,
    status: "ended",
    careerProfileKey,
    careerProfileDisplayName,
    targetLevel: "senior",
    mode: "interview",
    channel: "text",
    durationLimitMinutes: 45,
    activeSeconds: 1_800,
    closedAt: "2026-12-12T00:30:00Z",
    createdAt: "2026-12-12T00:00:00Z",
    updatedAt: "2026-12-12T00:30:00Z",
    reportStatus: "completed",
    jobDescriptionVersionId: null,
    jobDescriptionName: null,
    jobDescriptionVersionNumber: null,
    resumeVersionId: null,
    resumeName: null,
    resumeVersionNumber: null,
    resumeExpiresAt: null,
  };
}

function report(interviewId: string, overall: number): InterviewReportView {
  return {
    id: `report-${interviewId}`,
    interviewId,
    version: 1,
    status: "completed",
    assessedLevel: "senior",
    coveragePartial: false,
    report: {
      overall,
      assessedLevel: "senior",
      dimensions: [
        {
          key: "technical",
          displayName: "Technical depth",
          score: overall,
          assessed: true,
          weight: 1,
          evidence: "",
        },
      ],
      strengths: [],
      weaknesses: ["Rarely mentions monitoring"],
      improvedAnswers: [],
      recommendedPractice: "",
      coverage: { coveredCompetencies: [], missedCompetencies: [] },
    },
    evaluations: [],
    comparable: [],
    createdAt: "2026-12-12T00:30:00Z",
    updatedAt: "2026-12-12T00:30:00Z",
  };
}

function apiReturns(interviews: InterviewHistoryItem[], reports: Record<string, InterviewReportView>) {
  serverApiJsonMock.mockImplementation(async (path: string) => {
    if (path === "/api/v1/interviews") return interviews as never;
    const match = path.match(/^\/api\/v1\/interviews\/([^/]+)\/report$/);
    if (match && reports[match[1]]) return reports[match[1]] as never;
    throw new Error(`unexpected path: ${path}`);
  });
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
});

afterEach(cleanup);

describe("ProgressPage", () => {
  it("shows_averages_per_career_profile_without_mixing_them", async () => {
    apiReturns(
      [
        interview("a1", "dotnet-backend", ".NET Backend Engineer"),
        interview("a2", "dotnet-backend", ".NET Backend Engineer"),
        interview("b1", "ai-engineer", "AI Engineer"),
      ],
      {
        a1: report("a1", 8),
        a2: report("a2", 6),
        b1: report("b1", 5),
      },
    );

    render(await ProgressPage());

    expect(screen.getByRole("heading", { name: ".NET Backend Engineer" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "AI Engineer" })).toBeTruthy();
    expect(screen.getAllByText("7.0").length).toBeGreaterThan(0);
    expect(screen.getByText("Solid, with room to grow")).toBeTruthy();
    expect(screen.getByRole("link", { name: "View latest report" }).getAttribute("href")).toBe(
      "/interviews/a2",
    );
    expect(screen.queryByText("5.0")).toBeNull();
    expect(screen.getByText("Rarely mentions monitoring")).toBeTruthy();
  });

  it("reports_the_delta_from_the_scores_it_prints", async () => {
    apiReturns(
      [
        interview("a1", "dotnet-backend", ".NET Backend Engineer"),
        interview("a2", "dotnet-backend", ".NET Backend Engineer"),
      ],
      { a1: report("a1", 6.1), a2: report("a2", 7.55) },
    );

    render(await ProgressPage());

    expect(screen.getByText("+1.4 from the previous report (6.1 → 7.5)")).toBeTruthy();
  });

  it("puts_practice_actions_before_the_collapsed_catalogue", async () => {
    apiReturns(
      [interview("a1", "dotnet-backend", ".NET Backend Engineer")],
      { a1: report("a1", 8) },
    );

    render(await ProgressPage());

    const gaps = screen.getByRole("heading", { name: /Recurring gaps to practice/ });
    const catalogue = screen.getByText("Skill catalogue");

    expect(gaps.compareDocumentPosition(catalogue) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(catalogue.closest("details")?.hasAttribute("open")).toBe(false);
  });

  it("labels_recent_reports_with_the_target_level_not_the_assessed_level", async () => {
    const target = interview("a1", "dotnet-backend", ".NET Backend Engineer");
    const assessedMid = report("a1", 7.5);
    assessedMid.assessedLevel = "mid";
    assessedMid.report!.assessedLevel = "mid";
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/interviews") return [target] as never;
      if (path === "/api/v1/interviews/a1/report") return assessedMid as never;
      if (path === "/api/v1/interviews/a1") {
        return {
          id: "a1",
          status: "ended",
          careerProfileKey: "dotnet-backend",
          rubricVersion: "1",
          targetLevel: "senior",
          targetRoleTitle: "Staff Engineer",
          coverage: [],
          createdAt: "2026-12-12T00:00:00Z",
          endedAt: "2026-12-12T00:30:00Z",
        } as never;
      }
      throw new Error(`unexpected path: ${path}`);
    });

    render(await ProgressPage());

    const recent = screen.getByRole("link", { name: /View report/ });
    expect(recent.textContent).toContain("Senior");
    expect(recent.textContent).toContain("rubric 1");
    expect(recent.textContent).not.toContain("mid");
  });

  it("switches_profile_from_the_query_string", async () => {
    apiReturns(
      [
        interview("a1", "dotnet-backend", ".NET Backend Engineer"),
        interview("b1", "ai-engineer", "AI Engineer"),
      ],
      { a1: report("a1", 8), b1: report("b1", 5) },
    );

    render(await ProgressPage({ searchParams: Promise.resolve({ profile: "ai-engineer" }) }));

    expect(screen.getByRole("heading", { name: "AI Engineer" })).toBeTruthy();
    expect(screen.getAllByText("5.0").length).toBeGreaterThan(0);
  });

  it("prefills_the_new_interview_link_from_the_latest_session", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/interviews") {
        return [interview("a1", "dotnet-backend", ".NET Backend Engineer")] as never;
      }
      if (path === "/api/v1/interviews/a1/report") return report("a1", 7) as never;
      if (path === "/api/v1/interviews/a1") {
        return {
          id: "a1",
          status: "ended",
          careerProfileKey: "dotnet-backend",
          targetLevel: "senior",
          targetRoleTitle: "Staff Engineer",
          coverage: [],
          createdAt: "2026-12-12T00:00:00Z",
          endedAt: "2026-12-12T00:30:00Z",
        } as never;
      }
      throw new Error(`unexpected path: ${path}`);
    });

    render(await ProgressPage());

    expect(screen.getByRole("link", { name: /New interview/ }).getAttribute("href")).toBe(
      "/interviews/new?profile=dotnet-backend&level=senior",
    );
  });

  it("leads_with_the_recommendation_and_offers_its_evidence", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/interviews") {
        return [interview("a1", "dotnet-backend", ".NET Backend Engineer")] as never;
      }
      if (path === "/api/v1/interviews/a1/report") return report("a1", 7) as never;
      if (path === "/api/v1/interviews/a1") {
        return {
          id: "a1",
          status: "ended",
          careerProfileKey: "dotnet-backend",
          targetLevel: "senior",
          targetRoleTitle: "Staff Engineer",
          coverage: [],
          createdAt: "2026-12-12T00:00:00Z",
          endedAt: "2026-12-12T00:30:00Z",
        } as never;
      }
      throw new Error(`unexpected path: ${path}`);
    });

    render(await ProgressPage());

    expect(screen.getByText("Last score 7.0 out of 10")).toBeTruthy();
    expect(screen.getAllByText("Technical depth").length).toBeGreaterThan(0);
    expect(screen.getByRole("link", { name: "See evidence" }).getAttribute("href")).toBe(
      "/interviews/a1#report-dimensions",
    );
    for (const name of ["See evidence", "New interview"]) {
      expect(screen.getByRole("link", { name }).className).toContain("tap-link");
    }
  });

  it("shows_the_profile_skill_catalogue_and_marks_evidenced_skills", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/interviews") {
        return [interview("a1", "dotnet-backend", ".NET Backend Engineer")] as never;
      }
      if (path === "/api/v1/interviews/a1/report") {
        return {
          ...report("a1", 7),
          evaluations: [
            {
              turnId: "turn-1",
              sequence: 1,
              question: "Explain async.",
              judgedLevel: "senior",
              competencyKey: "dotnet.async-concurrency",
              dimensions: [
                {
                  key: "technical",
                  displayName: "Technical depth",
                  score: 8,
                  assessed: true,
                  evidence: "",
                },
              ],
              strengths: [],
              weaknesses: [],
              improvedAnswer: "",
              directive: { type: "probe", competencyKey: null, note: null },
            },
          ],
        } as never;
      }
      if (path === "/api/v1/interviews/a1") {
        return {
          id: "a1",
          status: "ended",
          careerProfileKey: "dotnet-backend",
          targetLevel: "senior",
          targetRoleTitle: "Staff Engineer",
          coverage: [
            {
              competencyKey: "dotnet.async-concurrency",
              displayName: "Async and concurrency",
              weight: 1,
              minutes: 9,
            },
          ],
          createdAt: "2026-12-12T00:00:00Z",
          endedAt: "2026-12-12T00:30:00Z",
        } as never;
      }
      if (path === "/api/v1/career-profiles") {
        return [
          { key: "dotnet-backend", displayName: ".NET Backend Engineer" },
          { key: "ai-engineer", displayName: "AI Engineer" },
        ] as never;
      }
      if (path === "/api/v1/career-profiles/dotnet-backend/competencies") {
        return {
          competencies: [
            {
              key: "dotnet.async-concurrency",
              displayName: "Async and concurrency",
              skills: [
                { key: "async", displayName: "Async and concurrency", category: "Platform" },
                { key: "linq", displayName: "LINQ", category: "Languages and runtime" },
              ],
            },
            {
              key: "dotnet.memory-gc",
              displayName: "Memory management",
              skills: [{ key: "gc", displayName: "Garbage collection", category: "Platform" }],
            },
          ],
        } as never;
      }
      if (path === "/api/v1/career-profiles/ai-engineer/competencies") {
        return { competencies: [] } as never;
      }
      throw new Error(`unexpected path: ${path}`);
    });

    render(await ProgressPage());

    expect(screen.getByRole("link", { name: "AI Engineer" })).toBeTruthy();
    expect(screen.getAllByText("Evidenced in sessions")).toHaveLength(2);
    expect(screen.getAllByText("8.0 · Advanced")).toHaveLength(2);
    expect(screen.getByText("Not yet covered")).toBeTruthy();
  });

  it("explains_the_empty_state_before_the_first_report", async () => {
    apiReturns([], {});

    render(await ProgressPage());

    expect(
      screen.getByText("Insights unlock after your first completed interview"),
    ).toBeTruthy();
  });

  it("offers_a_start_action_for_an_empty_profile_and_keeps_its_catalogue", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/interviews") {
        return [interview("a1", "dotnet-backend", ".NET Backend Engineer")] as never;
      }
      if (path === "/api/v1/interviews/a1/report") return report("a1", 8) as never;
      if (path === "/api/v1/career-profiles") {
        return [
          { key: "dotnet-backend", displayName: ".NET Backend Engineer" },
          { key: "ai-engineer", displayName: "AI Engineer" },
        ] as never;
      }
      if (path === "/api/v1/career-profiles/ai-engineer/competencies") {
        return {
          competencies: [
            {
              key: "ai.rag",
              displayName: "RAG",
              skills: [{ key: "rag", displayName: "Retrieval", category: "AI systems" }],
            },
          ],
        } as never;
      }
      if (path === "/api/v1/interviews/a1") {
        return {
          id: "a1",
          status: "ended",
          careerProfileKey: "dotnet-backend",
          targetLevel: "senior",
          targetRoleTitle: "Staff Engineer",
          coverage: [],
          createdAt: "2026-12-12T00:00:00Z",
          endedAt: "2026-12-12T00:30:00Z",
        } as never;
      }
      if (path === "/api/v1/career-profiles/dotnet-backend/competencies") {
        return { competencies: [] } as never;
      }
      if (path === "/api/v1/interviews/a1") {
        return { id: "a1" } as never;
      }
      throw new Error(`unexpected path: ${path}`);
    });

    render(await ProgressPage({ searchParams: Promise.resolve({ profile: "ai-engineer" }) }));

    const start = screen.getByRole("link", { name: "Start an AI Engineer interview" });
    expect(start.getAttribute("href")).toBe("/interviews/new?profile=ai-engineer");
    expect(screen.queryByText("Average score")).toBeNull();
    expect(screen.queryByRole("link", { name: "View sessions" })).toBeNull();
    expect(screen.getByText("Skill catalogue")).toBeTruthy();
    expect(screen.getByText("Retrieval")).toBeTruthy();
  });

  it("signed_out_redirects_to_signin", async () => {
    serverApiJsonMock.mockRejectedValue(new UnauthorizedError());

    await expect(ProgressPage()).rejects.toThrow(
      "redirect:/signin?returnUrl=%2Fprogress",
    );
  });

  it("not_ready_renders_the_connecting_shell", async () => {
    serverApiJsonMock.mockRejectedValue(new NotReadyError());

    render(await ProgressPage());

    expect(screen.getByText("Connecting")).toBeTruthy();
  });
});
