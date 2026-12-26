// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { CareerProfileRubricStudy } from "@/lib/career-profiles/types";
import type { PracticeDrillView } from "@/lib/practice/types";

import PracticeDrillPage from "./[id]/page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/practice/drill-1" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  notFound: () => {
    throw new Error("notFound");
  },
  useRouter: () => ({ replace: vi.fn(), push: vi.fn(), refresh: vi.fn() }),
}));

vi.mock("@/lib/api/server-fetch", () => ({
  serverApiJson: vi.fn(),
}));

vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  invalidateBootstrap: vi.fn(),
}));

const serverApiJsonMock = vi.mocked(serverApiJson);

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

const rubricFixture: CareerProfileRubricStudy = {
  key: "dotnet-backend-engineer",
  version: 3,
  rubricVersion: "2",
  dimensions: [
    {
      key: "technical_accuracy",
      displayName: "Technical Accuracy",
      weight: 0.35,
      evidenceRequirement: "",
      anchors: [
        { band: "7-8", description: "Strong." },
        { band: "9-10", description: "Exceptional." },
      ],
    },
  ],
};

function evaluatedDrill(overrides: Partial<PracticeDrillView> = {}): PracticeDrillView {
  return drill({
    status: "evaluated",
    answer: "New answer.",
    evaluation: {
      dimensions: [
        {
          key: "technical_accuracy",
          displayName: "Technical Accuracy",
          score: 8,
          assessed: true,
          evidence: "New evidence.",
        },
      ],
      strengths: [],
      weaknesses: [],
      improvedAnswer: "",
    },
    ...overrides,
  });
}

function mockPageApi(
  drillValue: PracticeDrillView,
  options: { rubric?: CareerProfileRubricStudy | null; failRubric?: boolean } = {},
) {
  const rubricPath = `/api/v1/career-profiles/${encodeURIComponent(drillValue.careerProfileKey)}/rubric?version=${drillValue.profileVersionNumber}`;
  serverApiJsonMock.mockImplementation(async (path: string) => {
    if (path === `/api/v1/practice-drills/${drillValue.id}`) return drillValue as never;
    if (path === rubricPath) {
      if (options.failRubric) throw new Error("rubric unavailable");
      return (options.rubric ?? null) as never;
    }
    throw new Error(`unexpected path: ${path}`);
  });
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
});

afterEach(cleanup);

describe("PracticeDrillPage", () => {
  it("page_renders_drill_from_get", async () => {
    mockPageApi(drill());

    render(await PracticeDrillPage({ params: Promise.resolve({ id: "drill-1" }) }));

    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/practice-drills/drill-1");
    expect(screen.getByText("How do you prevent deadlocks?")).toBeTruthy();
  });

  it("page_requests_exact_version_rubric_and_shows_guidance", async () => {
    const drillValue = evaluatedDrill({ profileVersionNumber: 3 });
    mockPageApi(drillValue, { rubric: rubricFixture });

    render(await PracticeDrillPage({ params: Promise.resolve({ id: "drill-1" }) }));

    expect(serverApiJsonMock).toHaveBeenCalledWith(
      "/api/v1/career-profiles/dotnet-backend-engineer/rubric?version=3",
    );
    expect(screen.getByText("How do you prevent deadlocks?")).toBeTruthy();
    expect(screen.getByText("Band 7-8: Strong.")).toBeTruthy();
    expect(screen.getByText("To reach band 9-10: Exceptional.")).toBeTruthy();
  });

  it("page_tolerates_rubric_fetch_failure", async () => {
    const drillValue = evaluatedDrill({ profileVersionNumber: 3 });
    mockPageApi(drillValue, { failRubric: true });

    const { container } = render(
      await PracticeDrillPage({ params: Promise.resolve({ id: "drill-1" }) }),
    );

    expect(serverApiJsonMock).toHaveBeenCalledWith(
      "/api/v1/career-profiles/dotnet-backend-engineer/rubric?version=3",
    );
    expect(screen.getByText("How do you prevent deadlocks?")).toBeTruthy();
    expect(screen.getByText("Score: 8.0")).toBeTruthy();
    expect(container.querySelector('section[aria-label^="Rubric guidance for"]')).toBeNull();
  });

  it("page_redirects_unauthenticated", async () => {
    serverApiJsonMock.mockRejectedValueOnce(new UnauthorizedError());

    await expect(
      PracticeDrillPage({ params: Promise.resolve({ id: "drill-1" }) }),
    ).rejects.toThrow("redirect:/signin?returnUrl=%2Fpractice%2Fdrill-1");
  });

  it("page_shows_connecting_shell_when_not_ready", async () => {
    serverApiJsonMock.mockRejectedValueOnce(new NotReadyError());

    render(await PracticeDrillPage({ params: Promise.resolve({ id: "drill-1" }) }));

    expect(screen.getByRole("status").textContent).toContain("Connecting");
  });

  it("page_not_found_on_404_api_error", async () => {
    serverApiJsonMock.mockRejectedValueOnce(new ApiError(404, "Practice drill not found.", "PRACTICE_DRILL_NOT_FOUND"));

    await expect(
      PracticeDrillPage({ params: Promise.resolve({ id: "drill-1" }) }),
    ).rejects.toThrow("notFound");
  });

  it("page_remounts_the_room_for_a_new_drill_id", async () => {
    const first = drill({ id: "drill-1", question: "How do you prevent deadlocks?" });
    const second = drill({ id: "drill-2", question: "What causes a race condition?" });
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/practice-drills/drill-1") return first as never;
      if (path === "/api/v1/practice-drills/drill-2") return second as never;
      if (path === "/api/v1/career-profiles/dotnet-backend-engineer/rubric?version=2") {
        return null as never;
      }
      throw new Error(`unexpected path: ${path}`);
    });
    const { rerender } = render(
      await PracticeDrillPage({ params: Promise.resolve({ id: "drill-1" }) }),
    );
    expect(screen.getByText("How do you prevent deadlocks?")).toBeTruthy();

    rerender(await PracticeDrillPage({ params: Promise.resolve({ id: "drill-2" }) }));

    expect(screen.getByText("What causes a race condition?")).toBeTruthy();
    expect(screen.queryByText("How do you prevent deadlocks?")).toBeNull();
  });
});
