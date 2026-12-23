// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import {
  competencyHubHref,
  glossaryCompetencyHref,
  prepBankQuestionHref,
} from "@/lib/career-profiles/links";
import type { PrepBriefCodingRecommendation, PrepBriefView } from "@/lib/prep-briefs/types";
import type { LearningPlanView } from "@/lib/progress/types";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";

import { PrepBriefPanel } from "./prep-brief-panel";

const { pushMock } = vi.hoisted(() => ({ pushMock: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push: pushMock, replace: vi.fn(), refresh: vi.fn() }),
}));

vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  invalidateBootstrap: vi.fn(),
}));

const apiFetchMock = vi.mocked(apiFetch);

function brief(overrides: Partial<PrepBriefView> = {}): PrepBriefView {
  return {
    id: "brief-1",
    jobDescriptionId: "job-1",
    jobDescriptionVersionId: "version-1",
    jobDescriptionTitle: "Backend Engineer",
    jobDescriptionVersionNumber: 1,
    resumeId: "resume-1",
    resumeVersionId: "resume-version-1",
    resumeName: "Backend CV",
    resumeVersionNumber: 2,
    careerProfileKey: "dotnet-backend-engineer",
    careerProfileDisplayName: ".NET Backend Engineer",
    content: {
      summary: "Strong backend fit.",
      requirements: [
        {
          requirement: "C# and .NET",
          importance: "required",
          status: "strong",
          resumeEvidence: "Six years of C#.",
          interviewEvidence: "No interview evidence yet.",
          action: "Keep the C# example ready.",
        },
        {
          requirement: "Monitoring",
          importance: "nice_to_have",
          status: "partial",
          resumeEvidence: "No resume evidence.",
          interviewEvidence: "Mentioned in one report.",
          action: "Add a monitoring example.",
        },
      ],
      gaps: [
        {
          title: "Distributed systems",
          priority: "high",
          why: "No report evidence yet.",
          action: "Study queues.",
        },
      ],
      likelyQuestions: [
        {
          question: "How do you handle retries?",
          kind: "technical",
          focus: "Reliability",
        },
        {
          question: "Tell me about a conflict.",
          kind: "behavioral",
          focus: "Collaboration",
        },
      ],
      studyActions: ["Practise retry and idempotency.", "Prepare a monitoring story."],
    },
    createdAt: "2026-12-16T00:00:00Z",
    updatedAt: "2026-12-16T00:00:00Z",
    recommendedCodingChallengeKey: "chunk-by-size",
    recommendedCodingChallenges: [],
    ...overrides,
  };
}

function recommendation(
  overrides: Partial<PrepBriefCodingRecommendation> = {},
): PrepBriefCodingRecommendation {
  return {
    challengeKey: "retry-delays",
    challengeTitle: "Retry delay schedule",
    language: "csharp",
    difficulty: "medium",
    gapTitle: "Retry resilience",
    reason: "Practice retry and backoff schedules.",
    latestAttempt: null,
    ...overrides,
  };
}

function props(overrides: Partial<Parameters<typeof PrepBriefPanel>[0]> = {}) {
  return {
    jobDescriptionId: "job-1",
    jobVersionId: "version-1",
    jobAnalysisUpdatedAt: "2026-12-16T00:00:00Z",
    jobAnalysisStatus: "completed" as const,
    jobTitle: "Backend Engineer",
    jobCompany: "Acme",
    textDirty: false,
    aiConsentState: "current" as const,
    profiles: [
      { key: "dotnet-backend-engineer", displayName: ".NET Backend Engineer" },
      { key: "ai-engineer", displayName: "AI Engineer" },
    ],
    resumes: [
      {
        resumeId: "resume-1",
        displayName: "Backend CV",
        versionId: "resume-version-1",
        versionNumber: 2,
        analysisStatus: "completed" as const,
      },
      {
        resumeId: "resume-2",
        displayName: "Unanalysed CV",
        versionId: "resume-version-2",
        versionNumber: 1,
        analysisStatus: "pending" as const,
      },
    ],
    primaryCareerProfileKey: "dotnet-backend-engineer",
    ...overrides,
  };
}

function notFoundError(): ApiError {
  return new ApiError(404, "Prep brief not found.", "PREP_BRIEF_NOT_FOUND");
}

function studyLinkBrief(overrides: Partial<PrepBriefView> = {}): PrepBriefView {
  return brief({
    studyLinks: [
      {
        section: "gap",
        index: 0,
        competencyKey: "dotnet.efcore-data-access",
        competencyDisplayName: "EF Core data access",
      },
      {
        section: "study_action",
        index: 0,
        competencyKey: "dotnet.efcore-data-access",
        competencyDisplayName: "EF Core data access",
      },
    ],
    ...overrides,
  });
}

function withSummary(view: PrepBriefView, summary: string): PrepBriefView {
  return { ...view, content: { ...view.content, summary } };
}

function planWith(competencyKeys: string[]): LearningPlanView {
  return {
    careerProfileKey: "dotnet-backend-engineer",
    displayName: ".NET Backend Engineer",
    profileVersionNumber: 1,
    completedCount: 0,
    items: competencyKeys.map((competencyKey) => ({
      id: `item-${competencyKey}`,
      competencyKey,
      competencyDisplayName: "EF Core data access",
      category: "Data",
      coverageWeight: 0.1,
      mastery: "not_started",
      masteryScore: null,
      evidenceCount: 0,
      interviewEvidenceCount: 0,
      drillEvidenceCount: 0,
      codingEvidenceCount: 0,
      lastPracticedAt: null,
      nextReviewAt: null,
      reviewDue: false,
      createdAt: "2026-12-16T00:00:00Z",
      updatedAt: "2026-12-16T00:00:00Z",
    })),
    suggested: [],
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

beforeEach(() => {
  apiFetchMock.mockReset();
  pushMock.mockReset();
});

afterEach(cleanup);

describe("PrepBriefPanel", () => {
  it("loads_existing_brief_and_renders_all_sections", async () => {
    apiFetchMock.mockResolvedValueOnce(brief());
    render(<PrepBriefPanel {...props()} />);

    expect(await screen.findByRole("heading", { name: "Requirement match" })).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/job-descriptions/job-1/prep-brief?careerProfileKey=dotnet-backend-engineer&resumeVersionId=resume-version-1&optional=true",
    );
    expect(screen.getByText("Strong backend fit.")).toBeTruthy();
    expect(screen.getByText("C# and .NET")).toBeTruthy();
    expect(screen.getByText("Required")).toBeTruthy();
    expect(screen.getByText("Strong")).toBeTruthy();
    expect(screen.getByText("Nice-to-have")).toBeTruthy();
    expect(screen.getByText("Partial")).toBeTruthy();
    expect(screen.getAllByText("Resume evidence:")).toHaveLength(2);
    expect(screen.getAllByText("Interview evidence:")).toHaveLength(2);
    expect(screen.getAllByText("Action:").length).toBeGreaterThanOrEqual(3);
    expect(screen.getByText("Six years of C#.")).toBeTruthy();
    expect(screen.getByText("Mentioned in one report.")).toBeTruthy();
    expect(screen.getByText("Keep the C# example ready.")).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Priority gaps" })).toBeTruthy();
    expect(screen.getByText("Priority: High")).toBeTruthy();
    expect(screen.getByText("Distributed systems")).toBeTruthy();
    expect(screen.getByText("Study queues.")).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Likely interview questions" })).toBeTruthy();
    expect(screen.getByText("How do you handle retries?")).toBeTruthy();
    expect(screen.getByText("Kind: Technical")).toBeTruthy();
    expect(screen.getByText("Focus: Reliability")).toBeTruthy();
    expect(screen.getByText("Kind: Behavioral")).toBeTruthy();
    expect(screen.getByText("Focus: Collaboration")).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Study actions" })).toBeTruthy();
    expect(screen.getByText("Practise retry and idempotency.")).toBeTruthy();
    expect(screen.queryByText("nice_to_have")).toBeNull();
    expect(screen.queryByText("technical")).toBeNull();
    expect(screen.queryByText("behavioral")).toBeNull();
    expect(screen.getByRole("button", { name: "Regenerate prep brief" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Start an interview for this role" }).getAttribute("href")).toBe(
      "/interviews/new?profile=dotnet-backend-engineer&jd=job-1&resume=resume-1",
    );
    expect(screen.getByRole("link", { name: "Practice coding for this role" }).getAttribute("href")).toBe(
      "/coding?challenge=chunk-by-size&prepBriefId=brief-1#challenge-chunk-by-size",
    );
    expect(screen.queryByRole("heading", { name: "Targeted coding practice" })).toBeNull();
  });

  it("renders likely interview question inline code and strips backticks in its action label", async () => {
    apiFetchMock.mockResolvedValueOnce(
      brief({
        content: {
          ...brief().content,
          likelyQuestions: [
            { question: "How does `List<T>` work?", kind: "technical", focus: "Types" },
          ],
        },
      }),
    );
    render(<PrepBriefPanel {...props()} />);

    expect(await screen.findByRole("heading", { name: "Likely interview questions" })).toBeTruthy();
    const code = screen.getByText("List<T>", { selector: "code" });
    expect(code.closest("p")?.textContent).toBe("How does List<T> work?");
    const practice = screen.getByRole("button", {
      name: "Practice this: How does List<T> work?",
    });
    expect(practice.getAttribute("aria-label")).toBe("Practice this: How does List<T> work?");
  });

  it("renders_targeted_coding_practice_with_latest_status_and_single_next_action", async () => {
    const recommendations = [
      recommendation({
        latestAttempt: {
          id: "attempt-1",
          status: "passed",
          passedTests: 4,
          totalTests: 4,
          createdAt: "2026-12-17T00:00:00Z",
        },
      }),
      recommendation({
        challengeKey: "paginate-window",
        challengeTitle: "Paginate a result window",
        gapTitle: "Pagination windows",
        reason: "Practice pagination windows and boundary handling.",
        latestAttempt: {
          id: "attempt-2",
          status: "failed",
          passedTests: 2,
          totalTests: 4,
          createdAt: "2026-12-17T00:00:00Z",
        },
      }),
      recommendation({
        challengeKey: "distinct-in-order",
        challengeTitle: "Distinct values in order",
        difficulty: "easy",
        gapTitle: null,
        reason: "Practice deduplication and ordering.",
        latestAttempt: null,
      }),
    ];
    apiFetchMock.mockResolvedValueOnce(
      brief({
        recommendedCodingChallengeKey: "retry-delays",
        recommendedCodingChallenges: recommendations,
      }),
    );
    render(<PrepBriefPanel {...props()} />);

    expect(await screen.findByRole("heading", { name: "Targeted coding practice" })).toBeTruthy();
    const list = screen.getByRole("list", { name: "Targeted coding practice" });
    const items = within(list).getAllByRole("listitem");
    expect(items).toHaveLength(3);

    expect(within(items[0]).getByText("Retry delay schedule")).toBeTruthy();
    expect(within(items[0]).getByText("C#")).toBeTruthy();
    expect(within(items[0]).getByText("Medium")).toBeTruthy();
    expect(within(items[0]).getByText("For gap: Retry resilience")).toBeTruthy();
    expect(within(items[0]).getByText("Practice retry and backoff schedules.")).toBeTruthy();
    expect(within(items[0]).getByText("Latest attempt: All tests passed.")).toBeTruthy();
    expect(within(items[0]).queryByText("Next action")).toBeNull();

    expect(within(items[1]).getByText("Paginate a result window")).toBeTruthy();
    expect(within(items[1]).getByText("For gap: Pagination windows")).toBeTruthy();
    expect(within(items[1]).getByText("Latest attempt: 2 of 4 tests passed.")).toBeTruthy();
    expect(within(items[1]).getByText("Next action")).toBeTruthy();

    expect(within(items[2]).getByText("Distinct values in order")).toBeTruthy();
    expect(within(items[2]).getByText("Easy")).toBeTruthy();
    expect(within(items[2]).queryByText(/For gap:/)).toBeNull();
    expect(within(items[2]).getByText("Not attempted yet")).toBeTruthy();
    expect(within(items[2]).queryByText("Next action")).toBeNull();
    expect(screen.getAllByText("Next action")).toHaveLength(1);

    expect(
      within(items[0])
        .getByRole("link", { name: "Practice this challenge: Retry delay schedule" })
        .getAttribute("href"),
    ).toBe("/coding?challenge=retry-delays&prepBriefId=brief-1#challenge-retry-delays");
    expect(
      within(items[1])
        .getByRole("link", { name: "Practice this challenge: Paginate a result window" })
        .getAttribute("href"),
    ).toBe("/coding?challenge=paginate-window&prepBriefId=brief-1#challenge-paginate-window");
    expect(
      within(items[2])
        .getByRole("link", { name: "Practice this challenge: Distinct values in order" })
        .getAttribute("href"),
    ).toBe("/coding?challenge=distinct-in-order&prepBriefId=brief-1#challenge-distinct-in-order");
    expect(screen.getByRole("link", { name: "Practice coding for this role" }).getAttribute("href")).toBe(
      "/coding?challenge=retry-delays&prepBriefId=brief-1#challenge-retry-delays",
    );

    const section = list.closest("section");
    expect(section?.className).toContain("min-w-0");
    expect(section?.className).toContain("flex-wrap");
    expect(list.className).toContain("min-w-0");
    expect(list.className).toContain("flex-wrap");
    for (const item of items) {
      expect(item.className).toContain("min-w-0");
      expect(item.className).toContain("flex-wrap");
    }
    expect(within(items[0]).getByText("Retry delay schedule").parentElement?.className).toContain("min-w-0");
    expect(within(items[0]).getByText("Retry delay schedule").parentElement?.className).toContain("flex-wrap");
    expect(within(items[0]).getByText(/Latest attempt:/).parentElement?.className).toContain("min-w-0");
    expect(within(items[0]).getByText(/Latest attempt:/).parentElement?.className).toContain("flex-wrap");
    expect(
      within(items[0]).getByRole("link", { name: "Practice this challenge: Retry delay schedule" })
        .parentElement?.className,
    ).toContain("min-w-0");
    expect(
      within(items[0]).getByRole("link", { name: "Practice this challenge: Retry delay schedule" })
        .parentElement?.className,
    ).toContain("flex-wrap");
    expect(
      screen.getByRole("link", { name: "Practice coding for this role" }).parentElement?.className,
    ).toContain("min-w-0");
    expect(
      screen.getByRole("link", { name: "Practice coding for this role" }).parentElement?.className,
    ).toContain("flex-wrap");
  });

  it("omits_next_action_when_all_recommendations_have_a_passed_attempt", async () => {
    const passed = {
      id: "attempt-1",
      status: "passed",
      passedTests: 4,
      totalTests: 4,
      createdAt: "2026-12-17T00:00:00Z",
    };
    apiFetchMock.mockResolvedValueOnce(
      brief({
        recommendedCodingChallenges: [
          recommendation({ latestAttempt: passed }),
          recommendation({
            challengeKey: "paginate-window",
            challengeTitle: "Paginate a result window",
            latestAttempt: { ...passed, id: "attempt-2" },
          }),
        ],
      }),
    );
    render(<PrepBriefPanel {...props()} />);

    expect(await screen.findByRole("heading", { name: "Targeted coding practice" })).toBeTruthy();
    expect(screen.queryByText("Next action")).toBeNull();
    expect(screen.getAllByText("Latest attempt: All tests passed.")).toHaveLength(2);
  });

  it("renders_unknown_recommendation_labels_neutrally", async () => {
    apiFetchMock.mockResolvedValueOnce(
      brief({
        recommendedCodingChallenges: [
          recommendation({ language: "ruby", difficulty: "expert" }),
        ],
      }),
    );
    render(<PrepBriefPanel {...props()} />);

    const heading = await screen.findByRole("heading", { name: "Targeted coding practice" });
    const item = within(heading.closest("section")!).getByRole("listitem");
    expect(within(item).getAllByText("Unknown")).toHaveLength(2);
    expect(screen.getByText("Not attempted yet")).toBeTruthy();
    expect(screen.getByText("Next action")).toBeTruthy();
  });

  it("renders_study_this_gap_links_for_linked_items", async () => {
    apiFetchMock.mockResolvedValueOnce(
      brief({
        studyLinks: [
          {
            section: "gap",
            index: 0,
            competencyKey: "dotnet.efcore-data-access",
            competencyDisplayName: "EF Core data access",
          },
        ],
      }),
    );
    render(<PrepBriefPanel {...props()} />);

    expect(await screen.findByRole("heading", { name: "Requirement match" })).toBeTruthy();
    const gapItem = screen.getByText("Distributed systems").closest("li")!;
    const group = within(gapItem).getByRole("group", { name: "Study this gap" });
    expect(within(group).getByText("Study this gap")).toBeTruthy();
    expect(within(group).getByText("Linked competency: EF Core data access")).toBeTruthy();
    const links = [
      {
        name: "Open competency hub for EF Core data access",
        href: competencyHubHref("dotnet-backend-engineer", "dotnet.efcore-data-access"),
      },
      {
        name: "Practice Prep Bank questions for EF Core data access",
        href: prepBankQuestionHref("dotnet-backend-engineer", "dotnet.efcore-data-access"),
      },
      {
        name: "Browse glossary terms for EF Core data access",
        href: glossaryCompetencyHref("dotnet-backend-engineer", "dotnet.efcore-data-access"),
      },
    ];
    for (const { name, href } of links) {
      const link = within(group).getByRole("link", { name });
      expect(link.getAttribute("href")).toBe(href);
      expect(link.classList.contains("min-h-11")).toBe(true);
    }
  });

  it("items_without_links_render_unchanged", async () => {
    apiFetchMock.mockResolvedValueOnce(brief({ studyLinks: [] }));
    render(<PrepBriefPanel {...props()} />);

    expect(await screen.findByRole("heading", { name: "Requirement match" })).toBeTruthy();
    expect(screen.queryByText("Study this gap")).toBeNull();
  });

  it("malformed_study_links_are_ignored", async () => {
    apiFetchMock.mockResolvedValueOnce(
      brief({
        studyLinks: [
          {
            section: "gap",
            index: 9,
            competencyKey: "x",
            competencyDisplayName: "X",
          },
        ],
      }),
    );
    render(<PrepBriefPanel {...props()} />);

    expect(await screen.findByRole("heading", { name: "Requirement match" })).toBeTruthy();
    expect(screen.queryByText("Study this gap")).toBeNull();
  });

  it("renders_hard_recommendation_difficulty", async () => {
    apiFetchMock.mockResolvedValueOnce(
      brief({
        recommendedCodingChallenges: [
          recommendation({ language: "python", difficulty: "hard" }),
        ],
      }),
    );
    render(<PrepBriefPanel {...props()} />);

    const heading = await screen.findByRole("heading", { name: "Targeted coding practice" });
    const item = within(heading.closest("section")!).getByRole("listitem");
    expect(within(item).getByText("Python")).toBeTruthy();
    expect(within(item).getByText("Hard")).toBeTruthy();
    expect(within(item).queryByText("Unknown")).toBeNull();
  });

  it("omits_coding_practice_link_when_no_challenge_is_recommended", async () => {
    apiFetchMock.mockResolvedValueOnce(brief({ recommendedCodingChallengeKey: null }));
    render(<PrepBriefPanel {...props()} />);

    await screen.findByRole("heading", { name: "Requirement match" });
    expect(screen.queryByRole("link", { name: "Practice coding for this role" })).toBeNull();
    expect(screen.getByRole("link", { name: "Start an interview for this role" })).toBeTruthy();
  });

  it("empty_state_and_generate_posts_and_renders_result", async () => {
    apiFetchMock
      .mockResolvedValueOnce(null)
      .mockResolvedValueOnce(
        brief({
          resumeId: null,
          resumeVersionId: null,
          resumeName: null,
          resumeVersionNumber: null,
        }),
      );
    render(<PrepBriefPanel {...props({ resumes: [] })} />);

    expect(
      await screen.findByText("No prep brief yet. Generate one for this job description."),
    ).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Generate prep brief" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenNthCalledWith(2, "/api/v1/job-descriptions/job-1/prep-briefs", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          careerProfileKey: "dotnet-backend-engineer",
          resumeVersionId: null,
        }),
      }),
    );
    expect(await screen.findByRole("heading", { name: "Requirement match" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Regenerate prep brief" })).toBeTruthy();
    expect(screen.getByText(".NET Backend Engineer · No resume selected")).toBeTruthy();
    expect(screen.getByRole("link", { name: "Start an interview for this role" }).getAttribute("href")).toBe(
      "/interviews/new?profile=dotnet-backend-engineer&jd=job-1",
    );
  });

  it("unknown_contract_values_render_neutral_unknown_label", async () => {
    const unusual = brief({
      content: {
        ...brief().content,
        requirements: [
          {
            ...brief().content.requirements[0],
            importance: "mystery_importance" as never,
            status: "mystery_status" as never,
          },
        ],
        gaps: [
          {
            ...brief().content.gaps[0],
            priority: "mystery_priority" as never,
          },
        ],
        likelyQuestions: [
          {
            ...brief().content.likelyQuestions[0],
            kind: "mystery_kind" as never,
          },
        ],
      },
    });
    apiFetchMock.mockResolvedValueOnce(unusual);
    render(<PrepBriefPanel {...props()} />);

    expect(await screen.findByRole("heading", { name: "Requirement match" })).toBeTruthy();
    expect(screen.getAllByText("Unknown")).toHaveLength(2);
    expect(screen.getByText("Priority: Unknown")).toBeTruthy();
    expect(screen.getByText("Kind: Unknown")).toBeTruthy();
    expect(screen.queryByText(/mystery_/)).toBeNull();
  });

  it("load_failure_shows_alert_without_empty_state_and_clears_on_selection_change", async () => {
    apiFetchMock.mockRejectedValueOnce(new Error("offline")).mockResolvedValueOnce(brief());
    render(<PrepBriefPanel {...props()} />);

    expect((await screen.findByRole("alert")).textContent).toContain(
      "Couldn't load the prep brief. Try again.",
    );
    expect(screen.queryByText("No prep brief yet. Generate one for this job description.")).toBeNull();

    fireEvent.change(screen.getByLabelText("Career Profile"), {
      target: { value: "ai-engineer" },
    });
    expect(await screen.findByText("Strong backend fit.")).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("non_prep_brief_404_shows_alert_instead_of_empty_state", async () => {
    apiFetchMock.mockRejectedValueOnce(
      new ApiError(404, "Career Profile not found.", "CAREER_PROFILE_NOT_FOUND"),
    );
    render(<PrepBriefPanel {...props()} />);

    expect((await screen.findByRole("alert")).textContent).toContain("Career Profile not found.");
    expect(screen.queryByText("No prep brief yet. Generate one for this job description.")).toBeNull();
  });

  it("generate_failure_shows_alert_and_re_enables", async () => {
    apiFetchMock.mockRejectedValueOnce(notFoundError()).mockRejectedValueOnce(new Error("offline"));
    render(<PrepBriefPanel {...props({ resumes: [] })} />);
    await screen.findByText("No prep brief yet. Generate one for this job description.");

    fireEvent.click(screen.getByRole("button", { name: "Generate prep brief" }));

    expect((await screen.findByRole("alert")).textContent).toContain(
      "Couldn't generate the prep brief. Try again.",
    );
    expect((screen.getByRole("button", { name: "Generate prep brief" }) as HTMLButtonElement).disabled).toBe(
      false,
    );
  });

  it("disabled_precedence_and_messages", async () => {
    apiFetchMock.mockRejectedValueOnce(notFoundError());
    render(<PrepBriefPanel {...props({ aiConsentState: "outdated" })} />);
    expect(
      (screen.getByRole("button", { name: "Generate prep brief" }) as HTMLButtonElement).disabled,
    ).toBe(true);
    expect(screen.getByText(/AI consent is not current/)).toBeTruthy();
    expect(screen.getByRole("link", { name: "Open Privacy settings" }).getAttribute("href")).toBe(
      "/settings#privacy",
    );
    await waitFor(() => expect(apiFetchMock).toHaveBeenCalledTimes(1));

    cleanup();
    apiFetchMock.mockReset();
    render(<PrepBriefPanel {...props({ jobAnalysisStatus: "pending", textDirty: true })} />);
    expect(screen.getByText("Analyse the job description first.")).toBeTruthy();
    expect(apiFetchMock).not.toHaveBeenCalled();
    expect((screen.getByRole("button", { name: "Generate prep brief" }) as HTMLButtonElement).disabled).toBe(
      true,
    );

    cleanup();
    apiFetchMock.mockReset().mockRejectedValueOnce(notFoundError());
    render(<PrepBriefPanel {...props({ textDirty: true })} />);
    expect(
      screen.getByText("Save or discard the job description text before generating a prep brief."),
    ).toBeTruthy();

    cleanup();
    apiFetchMock.mockReset().mockResolvedValueOnce(brief());
    render(
      <PrepBriefPanel
        {...props({
          resumes: [
            {
              resumeId: "resume-1",
              displayName: "Backend CV",
              versionId: "resume-version-1",
              versionNumber: 2,
              analysisStatus: "completed",
            },
            {
              resumeId: "resume-2",
              displayName: "Unanalysed CV",
              versionId: "resume-version-2",
              versionNumber: 1,
              analysisStatus: "pending",
            },
          ],
          primaryCareerProfileKey: "dotnet-backend-engineer",
        })}
      />,
    );
    await screen.findByText("Strong backend fit.");
    fireEvent.change(screen.getByLabelText("Resume"), {
      target: { value: "resume-version-2" },
    });

    expect(screen.getByText("Analyse the selected resume first.")).toBeTruthy();
    expect(screen.queryByText("Strong backend fit.")).toBeNull();
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    expect((screen.getByRole("button", { name: "Generate prep brief" }) as HTMLButtonElement).disabled).toBe(
      true,
    );

    cleanup();
    apiFetchMock.mockReset();
    render(<PrepBriefPanel {...props({ profiles: [] })} />);
    expect(screen.getByText("No active Career Profile is available to generate a prep brief.")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Generate prep brief" })).toBeNull();
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("generate_busy_blocks_duplicate_clicks_and_disables_selects", async () => {
    apiFetchMock
      .mockRejectedValueOnce(notFoundError())
      .mockImplementationOnce(() => new Promise(() => undefined));
    render(<PrepBriefPanel {...props()} />);
    await screen.findByText("No prep brief yet. Generate one for this job description.");
    fireEvent.click(screen.getByRole("button", { name: "Generate prep brief" }));

    await waitFor(() => expect(screen.getByRole("button", { name: "Generating…" })).toBeTruthy());
    const pending = screen.getByRole("button", { name: "Generating…" }) as HTMLButtonElement;
    expect(pending.disabled).toBe(true);
    expect(pending.getAttribute("aria-busy")).toBe("true");
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).disabled).toBe(true);
    expect((screen.getByLabelText("Resume") as HTMLSelectElement).disabled).toBe(true);
    fireEvent.click(pending);
    expect(apiFetchMock).toHaveBeenCalledTimes(2);
  });

  it("selection_change_clears_old_brief_and_ignores_stale_response", async () => {
    const stale = brief({ id: "brief-1", content: { ...brief().content, summary: "From dotnet." } });
    apiFetchMock.mockResolvedValueOnce(stale);
    render(<PrepBriefPanel {...props()} />);
    await screen.findByText("From dotnet.");

    const stalePromise = new Promise<PrepBriefView>(() => undefined);
    apiFetchMock.mockReturnValueOnce(stalePromise);
    fireEvent.change(screen.getByLabelText("Career Profile"), {
      target: { value: "ai-engineer" },
    });
    expect(screen.getByRole("status").textContent).toContain("Loading prep brief…");
    expect(screen.queryByText("From dotnet.")).toBeNull();
    expect(apiFetchMock).toHaveBeenLastCalledWith(
      "/api/v1/job-descriptions/job-1/prep-brief?careerProfileKey=ai-engineer&resumeVersionId=resume-version-1&optional=true",
    );
  });

  it("selection_change_ignores_stale_load_response", async () => {
    let resolveDotnet: (value: PrepBriefView) => void = () => undefined;
    const dotnetPromise = new Promise<PrepBriefView>((resolve) => {
      resolveDotnet = resolve;
    });
    const aiBrief = brief({
      id: "brief-2",
      careerProfileKey: "ai-engineer",
      careerProfileDisplayName: "AI Engineer",
      content: { ...brief().content, summary: "From AI profile." },
    });
    apiFetchMock.mockReturnValueOnce(dotnetPromise).mockResolvedValueOnce(aiBrief);
    render(<PrepBriefPanel {...props()} />);
    expect(screen.getByRole("status").textContent).toContain("Loading prep brief…");

    fireEvent.change(screen.getByLabelText("Career Profile"), {
      target: { value: "ai-engineer" },
    });
    await screen.findByText("From AI profile.");
    resolveDotnet(brief({ content: { ...brief().content, summary: "Stale dotnet response." } }));

    await waitFor(() => expect(screen.getByText("From AI profile.")).toBeTruthy());
    expect(screen.queryByText("Stale dotnet response.")).toBeNull();
  });

  it("job_input_changes_clear_and_refetch_or_skip", async () => {
    apiFetchMock.mockRejectedValueOnce(notFoundError());
    const { rerender } = render(<PrepBriefPanel {...props()} />);
    await screen.findByText("No prep brief yet. Generate one for this job description.");
    expect(apiFetchMock).toHaveBeenCalledTimes(1);

    const newBrief = brief({
      jobDescriptionTitle: "Staff Engineer",
      content: { ...brief().content, summary: "After title change." },
    });
    apiFetchMock.mockResolvedValueOnce(newBrief);
    rerender(<PrepBriefPanel {...props({ jobTitle: "Staff Engineer" })} />);
    expect(await screen.findByText("After title change.")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledTimes(2);

    rerender(<PrepBriefPanel {...props({ jobTitle: "Staff Engineer", jobAnalysisStatus: "pending" })} />);
    expect(screen.queryByText("After title change.")).toBeNull();
    expect(screen.getByText("Analyse the job description first.")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledTimes(2);
  });

  it("generate_discards_response_when_inputs_change_and_re_enables", async () => {
    let resolvePost: (value: PrepBriefView) => void = () => undefined;
    const pendingPost = new Promise<PrepBriefView>((resolve) => {
      resolvePost = resolve;
    });
    apiFetchMock
      .mockRejectedValueOnce(notFoundError())
      .mockReturnValueOnce(pendingPost)
      .mockRejectedValueOnce(notFoundError());
    const { rerender } = render(<PrepBriefPanel {...props({ resumes: [] })} />);
    await screen.findByText("No prep brief yet. Generate one for this job description.");
    fireEvent.click(screen.getByRole("button", { name: "Generate prep brief" }));
    await waitFor(() => expect(screen.getByRole("button", { name: "Generating…" })).toBeTruthy());

    rerender(<PrepBriefPanel {...props({ resumes: [], jobTitle: "Changed Job" })} />);
    resolvePost(
      brief({
        resumeId: null,
        resumeVersionId: null,
        resumeName: null,
        resumeVersionNumber: null,
        content: { ...brief().content, summary: "Stale generated brief." },
      }),
    );

    await waitFor(() => {
      const button = screen.getByRole("button", { name: "Generate prep brief" }) as HTMLButtonElement;
      expect(button.disabled).toBe(false);
    });
    expect(screen.queryByText("Stale generated brief.")).toBeNull();
  });

  it("renders_practice_action_per_question_and_starts_selected_question", async () => {
    apiFetchMock
      .mockResolvedValueOnce(brief())
      .mockResolvedValueOnce({ id: "drill-1" });
    render(<PrepBriefPanel {...props()} />);
    await screen.findByRole("heading", { name: "Likely interview questions" });

    const root = document.getElementById("prep-brief");
    expect(root).toBeTruthy();
    expect(root?.className).toContain("scroll-mt-32");
    expect(root?.className).toContain("xl:scroll-mt-24");
    expect(
      screen.getByRole("button", { name: "Practice this: How do you handle retries?" }),
    ).toBeTruthy();
    fireEvent.click(
      screen.getByRole("button", { name: "Practice this: Tell me about a conflict." }),
    );

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        "/api/v1/prep-briefs/brief-1/practice-drills",
        {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ questionIndex: 1 }),
        },
      ),
    );
    await waitFor(() => expect(pushMock).toHaveBeenCalledWith("/practice/drill-1"));
  });

  it("practice_action_disables_all_buttons_and_shows_starting", async () => {
    let resolveDrill: (value: { id: string }) => void = () => undefined;
    const pending = new Promise<{ id: string }>((resolve) => {
      resolveDrill = resolve;
    });
    apiFetchMock.mockResolvedValueOnce(brief()).mockReturnValueOnce(pending);
    render(<PrepBriefPanel {...props()} />);
    await screen.findByRole("heading", { name: "Likely interview questions" });

    const first = screen.getByRole("button", {
      name: "Practice this: How do you handle retries?",
    }) as HTMLButtonElement;
    const second = screen.getByRole("button", {
      name: "Practice this: Tell me about a conflict.",
    }) as HTMLButtonElement;
    fireEvent.click(first);

    expect(first.disabled).toBe(true);
    expect(second.disabled).toBe(true);
    expect(first.getAttribute("aria-busy")).toBe("true");
    expect(first.textContent).toContain("Starting.");
    fireEvent.click(second);
    expect(apiFetchMock).toHaveBeenCalledTimes(2);
    resolveDrill({ id: "drill-9" });
    await waitFor(() => expect(pushMock).toHaveBeenCalledWith("/practice/drill-9"));
  });

  it("makes_no_add_request_on_render", async () => {
    apiFetchMock.mockImplementation(async () => studyLinkBrief());
    render(<PrepBriefPanel {...props()} />);
    await screen.findAllByText("Study this gap");

    expect(
      apiFetchMock.mock.calls.some(([path]) => String(path).includes("/api/v1/learning-plan/items")),
    ).toBe(false);
  });

  it("adds_on_click_with_busy_state_and_added_message", async () => {
    const pending = deferred<LearningPlanView>();
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path.includes("/api/v1/learning-plan/items")) return pending.promise;
      return studyLinkBrief();
    });
    render(<PrepBriefPanel {...props()} />);
    await screen.findAllByText("Study this gap");

    const buttons = screen.getAllByRole("button", {
      name: "Add to learning plan (EF Core data access)",
    });
    expect(buttons).toHaveLength(2);
    fireEvent.click(buttons[0]);

    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/learning-plan/items?careerProfileKey=dotnet-backend-engineer&competencyKey=dotnet.efcore-data-access",
      { method: "POST" },
    );
    const busy = screen.getAllByRole("button", { name: "Adding… (EF Core data access)" });
    expect(busy).toHaveLength(2);
    for (const button of busy) {
      expect((button as HTMLButtonElement).disabled).toBe(true);
    }

    pending.resolve(planWith(["dotnet.efcore-data-access"]));
    await waitFor(() => {
      const statuses = screen.getAllByRole("status");
      expect(statuses).toHaveLength(2);
      for (const status of statuses) {
        expect(status.textContent).toContain("Added to your learning plan.");
      }
    });
    const links = screen.getAllByRole("link", { name: "Open learning plan" });
    expect(links[0].getAttribute("href")).toBe("/progress?profile=dotnet-backend-engineer");
  });

  it("shows_completed_message_when_plan_has_no_item", async () => {
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path.includes("/api/v1/learning-plan/items")) return planWith([]);
      return studyLinkBrief();
    });
    render(<PrepBriefPanel {...props()} />);
    await screen.findAllByText("Study this gap");
    fireEvent.click(
      screen.getAllByRole("button", { name: "Add to learning plan (EF Core data access)" })[0],
    );

    await waitFor(() => {
      const statuses = screen.getAllByRole("status");
      expect(statuses).toHaveLength(2);
      for (const status of statuses) {
        expect(status.textContent).toContain(
          "This competency is already completed in your learning plan.",
        );
      }
    });
    expect(screen.getAllByRole("link", { name: "Open learning plan" })[0].getAttribute("href")).toBe(
      "/progress?profile=dotnet-backend-engineer",
    );
  });

  it("shows_error_and_re_enables", async () => {
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path.includes("/api/v1/learning-plan/items")) {
        throw new ApiError(400, "Choose a competency from this career profile.", "VALIDATION_ERROR");
      }
      return studyLinkBrief();
    });
    render(<PrepBriefPanel {...props()} />);
    await screen.findAllByText("Study this gap");
    fireEvent.click(
      screen.getAllByRole("button", { name: "Add to learning plan (EF Core data access)" })[0],
    );

    await waitFor(() => {
      const alerts = screen.getAllByRole("alert");
      expect(alerts).toHaveLength(2);
      for (const alert of alerts) {
        expect(alert.textContent).toContain("Choose a competency from this career profile.");
      }
    });
    const enabled = screen.getAllByRole("button", {
      name: "Add to learning plan (EF Core data access)",
    });
    expect(enabled).toHaveLength(2);
    for (const button of enabled) {
      expect((button as HTMLButtonElement).disabled).toBe(false);
    }

    cleanup();
    apiFetchMock.mockReset();
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path.includes("/api/v1/learning-plan/items")) throw new Error("x");
      return studyLinkBrief();
    });
    render(<PrepBriefPanel {...props()} />);
    await screen.findAllByText("Study this gap");
    fireEvent.click(
      screen.getAllByRole("button", { name: "Add to learning plan (EF Core data access)" })[0],
    );

    await waitFor(() => {
      const alerts = screen.getAllByRole("alert");
      expect(alerts).toHaveLength(2);
      for (const alert of alerts) {
        expect(alert.textContent).toContain("Couldn't add to the learning plan. Try again.");
      }
    });
    expect(
      (
        screen.getAllByRole("button", {
          name: "Add to learning plan (EF Core data access)",
        })[0] as HTMLButtonElement
      ).disabled,
    ).toBe(false);
  });

  it("resets_add_state_for_new_brief", async () => {
    let loads = 0;
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path.includes("/api/v1/learning-plan/items")) {
        return planWith(["dotnet.efcore-data-access"]);
      }
      loads += 1;
      return loads === 1
        ? studyLinkBrief({ id: "brief-1" })
        : withSummary(
            studyLinkBrief({ id: "brief-2", careerProfileKey: "ai-engineer" }),
            "Second brief.",
          );
    });
    render(<PrepBriefPanel {...props()} />);
    await screen.findAllByText("Study this gap");
    fireEvent.click(
      screen.getAllByRole("button", { name: "Add to learning plan (EF Core data access)" })[0],
    );
    await waitFor(() =>
      expect(screen.getAllByText("Added to your learning plan.")).toHaveLength(2),
    );

    fireEvent.change(screen.getByLabelText("Career Profile"), {
      target: { value: "ai-engineer" },
    });
    await screen.findByText("Second brief.");
    expect(screen.queryByText("Added to your learning plan.")).toBeNull();
    const buttons = screen.getAllByRole("button", {
      name: "Add to learning plan (EF Core data access)",
    });
    expect(buttons).toHaveLength(2);
    for (const button of buttons) {
      expect((button as HTMLButtonElement).disabled).toBe(false);
    }
  });

  it("resets_add_state_after_regenerate", async () => {
    apiFetchMock.mockImplementation(async (path: string, init?: RequestInit) => {
      if (path.includes("/api/v1/learning-plan/items")) {
        return planWith(["dotnet.efcore-data-access"]);
      }
      if (path === "/api/v1/job-descriptions/job-1/prep-briefs" && init?.method === "POST") {
        return withSummary(studyLinkBrief({ id: "brief-2" }), "Regenerated brief.");
      }
      return studyLinkBrief({ id: "brief-1" });
    });
    render(<PrepBriefPanel {...props()} />);
    await screen.findAllByText("Study this gap");
    fireEvent.click(
      screen.getAllByRole("button", { name: "Add to learning plan (EF Core data access)" })[0],
    );
    await waitFor(() =>
      expect(screen.getAllByText("Added to your learning plan.")).toHaveLength(2),
    );

    fireEvent.click(screen.getByRole("button", { name: "Regenerate prep brief" }));
    await screen.findByText("Regenerated brief.");
    expect(screen.queryByText("Added to your learning plan.")).toBeNull();
    const enabled = screen.getAllByRole("button", {
      name: "Add to learning plan (EF Core data access)",
    });
    expect(enabled).toHaveLength(2);
    for (const button of enabled) {
      expect((button as HTMLButtonElement).disabled).toBe(false);
    }

    cleanup();
    apiFetchMock.mockReset();
    const pendingAdd = deferred<LearningPlanView>();
    apiFetchMock.mockImplementation(async (path: string, init?: RequestInit) => {
      if (path.includes("/api/v1/learning-plan/items")) return pendingAdd.promise;
      if (path === "/api/v1/job-descriptions/job-1/prep-briefs" && init?.method === "POST") {
        return withSummary(studyLinkBrief({ id: "brief-2" }), "Regenerated brief.");
      }
      return studyLinkBrief({ id: "brief-1" });
    });
    render(<PrepBriefPanel {...props()} />);
    await screen.findAllByText("Study this gap");
    fireEvent.click(
      screen.getAllByRole("button", { name: "Add to learning plan (EF Core data access)" })[0],
    );
    expect(screen.getAllByRole("button", { name: "Adding… (EF Core data access)" })).toHaveLength(2);

    fireEvent.click(screen.getByRole("button", { name: "Regenerate prep brief" }));
    await screen.findByText("Regenerated brief.");
    expect(screen.queryByText("Added to your learning plan.")).toBeNull();
    const refreshed = screen.getAllByRole("button", {
      name: "Add to learning plan (EF Core data access)",
    });
    expect(refreshed).toHaveLength(2);
    for (const button of refreshed) {
      expect((button as HTMLButtonElement).disabled).toBe(false);
    }

    await act(async () => {
      pendingAdd.resolve(planWith(["dotnet.efcore-data-access"]));
      await new Promise((resolve) => setTimeout(resolve, 0));
    });
    expect(screen.queryByText("Added to your learning plan.")).toBeNull();
    expect(
      screen.getAllByRole("button", { name: "Add to learning plan (EF Core data access)" }),
    ).toHaveLength(2);
  });

  it("late_response_for_old_brief_is_ignored", async () => {
    let loads = 0;
    let adds = 0;
    const pendingA = deferred<LearningPlanView>();
    const pendingB = deferred<LearningPlanView>();
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path.includes("/api/v1/learning-plan/items")) {
        adds += 1;
        return adds === 1 ? pendingA.promise : pendingB.promise;
      }
      loads += 1;
      return loads === 1
        ? withSummary(studyLinkBrief({ id: "brief-a" }), "Brief A.")
        : withSummary(
            studyLinkBrief({ id: "brief-b", careerProfileKey: "ai-engineer" }),
            "Brief B.",
          );
    });
    render(<PrepBriefPanel {...props()} />);
    await screen.findByText("Brief A.");
    fireEvent.click(
      screen.getAllByRole("button", { name: "Add to learning plan (EF Core data access)" })[0],
    );
    expect(screen.getAllByRole("button", { name: "Adding… (EF Core data access)" })).toHaveLength(2);

    fireEvent.change(screen.getByLabelText("Career Profile"), {
      target: { value: "ai-engineer" },
    });
    await screen.findByText("Brief B.");
    fireEvent.click(
      screen.getAllByRole("button", { name: "Add to learning plan (EF Core data access)" })[0],
    );
    const busy = screen.getAllByRole("button", { name: "Adding… (EF Core data access)" });
    expect(busy).toHaveLength(2);
    for (const button of busy) {
      expect((button as HTMLButtonElement).disabled).toBe(true);
    }

    await act(async () => {
      pendingA.resolve(planWith(["dotnet.efcore-data-access"]));
      await new Promise((resolve) => setTimeout(resolve, 0));
    });

    const stillBusy = screen.getAllByRole("button", { name: "Adding… (EF Core data access)" });
    expect(stillBusy).toHaveLength(2);
    for (const button of stillBusy) {
      expect((button as HTMLButtonElement).disabled).toBe(true);
    }
    expect(screen.queryByText("Added to your learning plan.")).toBeNull();

    await act(async () => {
      pendingB.resolve(planWith(["dotnet.efcore-data-access"]));
      await new Promise((resolve) => setTimeout(resolve, 0));
    });
    expect(screen.getAllByText("Added to your learning plan.")).toHaveLength(2);
  });

  it("resets_add_state_when_the_same_brief_reloads", async () => {
    let loads = 0;
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path.includes("/api/v1/learning-plan/items")) {
        return planWith(["dotnet.efcore-data-access"]);
      }
      loads += 1;
      if (loads === 2) {
        return withSummary(
          studyLinkBrief({ id: "brief-b", careerProfileKey: "ai-engineer" }),
          "Brief B.",
        );
      }
      return studyLinkBrief({ id: "brief-1" });
    });
    render(<PrepBriefPanel {...props()} />);
    await screen.findAllByText("Study this gap");
    fireEvent.click(
      screen.getAllByRole("button", { name: "Add to learning plan (EF Core data access)" })[0],
    );
    await waitFor(() =>
      expect(screen.getAllByText("Added to your learning plan.")).toHaveLength(2),
    );

    fireEvent.change(screen.getByLabelText("Career Profile"), {
      target: { value: "ai-engineer" },
    });
    await screen.findByText("Brief B.");
    fireEvent.change(screen.getByLabelText("Career Profile"), {
      target: { value: "dotnet-backend-engineer" },
    });
    await screen.findAllByText("Study this gap");
    expect(screen.queryByText("Added to your learning plan.")).toBeNull();
    const buttons = screen.getAllByRole("button", {
      name: "Add to learning plan (EF Core data access)",
    });
    expect(buttons).toHaveLength(2);
    for (const button of buttons) {
      expect((button as HTMLButtonElement).disabled).toBe(false);
    }
  });

  it("uses the compact limited-mode notice", async () => {
    const missingKey = {
      keyState: "missing" as const,
      keySource: "none" as const,
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    };
    apiFetchMock.mockResolvedValueOnce(null);
    render(
      <AiAccessProvider initialAiAccess={missingKey} initialAiConsentState="current">
        <PrepBriefPanel {...props()} />
      </AiAccessProvider>,
    );

    const notice = await waitFor(() => {
      const found = document.querySelector('[data-feature="prep-brief"]') as HTMLElement | null;
      expect(found).toBeTruthy();
      return found as HTMLElement;
    });
    expect(notice.className).toContain("items-start");
    expect(notice.className).not.toContain("flex-col");
    expect(notice.querySelectorAll("p")).toHaveLength(1);
    expect(notice.textContent).toContain("AI features need your own Gemini API key.");
    expect(within(notice).getAllByRole("link")).toHaveLength(1);
    expect(
      within(notice).getByRole("link", { name: "Add Gemini API key" }).getAttribute("href"),
    ).toBe("/settings#gemini-key");
  });

  it("practice_failure_shows_alert_and_re_enables", async () => {
    apiFetchMock.mockResolvedValueOnce(brief()).mockRejectedValueOnce(new Error("offline"));
    render(<PrepBriefPanel {...props()} />);
    await screen.findByRole("heading", { name: "Likely interview questions" });

    fireEvent.click(
      screen.getByRole("button", { name: "Practice this: How do you handle retries?" }),
    );

    expect((await screen.findByRole("alert")).textContent).toContain(
      "Couldn't start a practice drill. Try again.",
    );
    expect(
      (screen.getByRole("button", { name: "Practice this: How do you handle retries?" }) as HTMLButtonElement)
        .disabled,
    ).toBe(false);
    expect(
      (screen.getByRole("button", { name: "Practice this: Tell me about a conflict." }) as HTMLButtonElement)
        .disabled,
    ).toBe(false);
    expect(pushMock).not.toHaveBeenCalled();
  });
});
