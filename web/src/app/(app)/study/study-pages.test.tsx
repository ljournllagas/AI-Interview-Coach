// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import type { Bootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { StudyWorkspaceView } from "@/lib/study/types";

import StudyPage from "./page";
import StudyWorkspacePage from "./[id]/page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/study" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  notFound: () => {
    throw new Error("notFound");
  },
  useRouter: () => ({ push: vi.fn(), refresh: vi.fn(), replace: vi.fn() }),
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);

const bootstrap: Bootstrap = {
  appVersion: "dev",
  profileComplete: true,
  aiConsentState: "current",
  consentVersion: "2026-12-19",
  voiceConsentState: "never",
  voiceConsentVersion: "2026-12-13",
  csrfToken: "token",
  budget: { capPhp: 1000, spentPhp: 0, reservedPhp: 0, remainingPhp: 1000, warning: false },
  onboarding: { complete: true, currentStep: null },
  primaryCareerProfileKey: "dotnet-backend-engineer",
  selectedCareerProfileKeys: ["dotnet-backend-engineer"],
  aiAccess: {
    keyState: "active",
    keySource: "personal",
    maskedKey: "••••••••1234",
    tier: "paid",
    limitedMode: false,
    aiAvailable: true,
  },
};

const workspace: StudyWorkspaceView = {
  id: "ws-1",
  topic: "Distributed systems",
  missionMarkdown: "Mission",
  notesMarkdown: "",
  careerProfileKey: null,
  careerProfileDisplayName: null,
  competencyKey: null,
  competencyDisplayName: null,
  resources: [],
  lessons: [],
  referenceDocs: [],
  learningRecords: [],
  createdAt: "2026-12-19T00:00:00Z",
  updatedAt: "2026-12-19T00:00:00Z",
};

const focusedWorkspace: StudyWorkspaceView = {
  ...workspace,
  resources: [
    {
      id: "res-1",
      kind: "knowledge",
      title: "Queue guide",
      url: "https://example.com/queues",
      notes: "At-least-once allows duplicates.",
      createdAt: "2026-12-19T00:00:00Z",
      updatedAt: "2026-12-19T00:00:00Z",
    },
  ],
  referenceDocs: [
    {
      id: "ref-1",
      studyWorkspaceId: "ws-1",
      title: "Queue reference",
      bodyMarkdown: "Reference notes.",
      citations: [],
      promptVersion: "study-reference-1",
      modelId: "test-reasoning",
      createdAt: "2026-12-19T00:00:00Z",
      updatedAt: "2026-12-19T00:00:00Z",
    },
  ],
  learningRecords: [
    {
      id: "rec-1",
      studyWorkspaceId: "ws-1",
      title: "My takeaway",
      bodyMarkdown: "Queues trade latency for resilience.",
      createdAt: "2026-12-19T00:00:00Z",
      updatedAt: "2026-12-19T00:00:00Z",
    },
  ],
};

afterEach(() => {
  cleanup();
  serverApiJsonMock.mockReset();
});

describe("StudyPage", () => {
  it("lists workspaces and prefills profile and competency from query params", async () => {
    serverApiJsonMock.mockImplementation(async (path) => {
      if (path === "/api/v1/study-workspaces") {
        return [
          {
            id: "ws-1",
            topic: "Existing queues workspace",
            careerProfileKey: "dotnet-backend-engineer",
            careerProfileDisplayName: ".NET Backend Engineer",
            competencyKey: "dotnet.async-concurrency",
            resourceCount: 1,
            lessonCount: 0,
            referenceDocCount: 0,
            learningRecordCount: 0,
            createdAt: "2026-12-19T00:00:00Z",
            updatedAt: "2026-12-19T00:00:00Z",
          },
        ];
      }
      if (path === "/api/v1/career-profiles") {
        return [
          {
            key: "dotnet-backend-engineer",
            displayName: ".NET Backend Engineer",
            description: "",
            currentVersion: 1,
          },
        ];
      }
      if (path.endsWith("/competencies")) {
        return {
          key: "dotnet-backend-engineer",
          version: 1,
          rubricVersion: "1",
          competencies: [
            {
              key: "dotnet.async-concurrency",
              category: "Runtime",
              displayName: "Async and concurrency",
              description: "",
              coverageWeight: 0.1,
              levelExpectations: {},
              skills: [],
            },
          ],
          rubricDimensions: [],
        };
      }
      throw new Error(`unexpected path ${path}`);
    });

    render(
      await StudyPage({
        searchParams: Promise.resolve({
          profile: "dotnet-backend-engineer",
          competency: "dotnet.async-concurrency",
        }),
      }),
    );

    expect(screen.getByRole("heading", { name: "Study" })).toBeTruthy();
    expect(
      screen.getByText(
        "Pick a topic to get a short lesson with a quiz. Your lessons, sources and notes stay in one workspace.",
      ),
    ).toBeTruthy();
    expect(
      screen.getByRole("link", { name: "Open Interview Drills" }).getAttribute("href"),
    ).toBe("/drills?profile=dotnet-backend-engineer");
    expect(screen.getByRole("heading", { name: "Existing study workspaces for this competency" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Open existing workspace: Existing queues workspace" })).toBeTruthy();
    expect((screen.getByLabelText("Career Profile (optional)") as HTMLSelectElement).value).toBe(
      "dotnet-backend-engineer",
    );
    expect((screen.getByLabelText("Competency (optional)") as HTMLSelectElement).value).toBe(
      "dotnet.async-concurrency",
    );
    expect(screen.getByLabelText("Topic")).toBeTruthy();
  });

  it("lists existing workspaces before a collapsed create form and preselects the default profile", async () => {
    serverApiJsonMock.mockImplementation(async (path) => {
      if (path === "/api/v1/study-workspaces") {
        return [
          {
            id: "ws-1",
            topic: "Existing queues workspace",
            careerProfileKey: "dotnet-backend-engineer",
            careerProfileDisplayName: ".NET Backend Engineer",
            competencyKey: null,
            resourceCount: 1,
            lessonCount: 1,
            referenceDocCount: 0,
            learningRecordCount: 0,
            createdAt: "2026-12-19T00:00:00Z",
            updatedAt: "2026-12-19T00:00:00Z",
          },
        ];
      }
      if (path === "/api/v1/career-profiles") {
        return [
          {
            key: "dotnet-backend-engineer",
            displayName: ".NET Backend Engineer",
            description: "",
            currentVersion: 1,
          },
        ];
      }
      if (path === "/api/v1/bootstrap") {
        return bootstrap;
      }
      if (path.endsWith("/competencies")) {
        return {
          key: "dotnet-backend-engineer",
          version: 1,
          rubricVersion: "1",
          competencies: [],
          rubricDimensions: [],
        };
      }
      throw new Error(`unexpected path ${path}`);
    });

    render(await StudyPage());

    expect(screen.getByRole("heading", { name: "Your study workspaces" })).toBeTruthy();
    expect(
      screen.getByRole("link", { name: "Open workspace: Existing queues workspace" }),
    ).toBeTruthy();
    expect(screen.queryByLabelText("Topic")).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "New study workspace" }));
    expect((screen.getByLabelText("Career Profile (optional)") as HTMLSelectElement).value).toBe(
      "dotnet-backend-engineer",
    );
  });
  it("offers the first non-proficient learning plan items as one-press study topics", async () => {
    const planItems = [
      { id: "p1", competencyKey: "plan.proficient", competencyDisplayName: "Proficient topic", mastery: "proficient" },
      { id: "p2", competencyKey: "plan.one", competencyDisplayName: "First weak topic", mastery: "developing" },
      { id: "p3", competencyKey: "plan.two", competencyDisplayName: "Second weak topic", mastery: "not_started" },
      { id: "p4", competencyKey: "plan.three", competencyDisplayName: "Third weak topic", mastery: "developing" },
      { id: "p5", competencyKey: "plan.four", competencyDisplayName: "Fourth weak topic", mastery: "not_started" },
    ].map((item) => ({
      ...item,
      category: "Runtime",
      coverageWeight: 0.05,
      masteryScore: null,
      evidenceCount: 0,
      interviewEvidenceCount: 0,
      drillEvidenceCount: 0,
      codingEvidenceCount: 0,
      lastPracticedAt: null,
      nextReviewAt: null,
      reviewDue: false,
      createdAt: "2026-12-19T00:00:00Z",
      updatedAt: "2026-12-19T00:00:00Z",
    }));
    serverApiJsonMock.mockImplementation(async (path) => {
      if (path === "/api/v1/study-workspaces") return [];
      if (path === "/api/v1/career-profiles") {
        return [
          {
            key: "dotnet-backend-engineer",
            displayName: ".NET Backend Engineer",
            description: "",
            currentVersion: 1,
          },
        ];
      }
      if (path === "/api/v1/bootstrap") return bootstrap;
      if (path.endsWith("/competencies")) {
        return {
          key: "dotnet-backend-engineer",
          version: 1,
          rubricVersion: "1",
          competencies: planItems.map((item) => ({
            key: item.competencyKey,
            category: "Runtime",
            displayName: item.competencyDisplayName,
            description: "",
            coverageWeight: 0.05,
            levelExpectations: {},
            skills: [],
          })),
          rubricDimensions: [],
        };
      }
      if (path === "/api/v1/learning-plan?careerProfileKey=dotnet-backend-engineer") {
        return {
          careerProfileKey: "dotnet-backend-engineer",
          displayName: ".NET Backend Engineer",
          profileVersionNumber: 1,
          completedCount: 0,
          suggested: [],
          items: planItems,
        };
      }
      throw new Error(`unexpected path ${path}`);
    });

    render(await StudyPage());

    const topics = screen.getByRole("list", { name: "Suggested study topics" });
    expect(
      within(topics)
        .getAllByRole("button")
        .map((button) => button.textContent),
    ).toEqual(["First weak topic", "Second weak topic", "Third weak topic"]);
    expect(screen.queryByRole("button", { name: "Proficient topic" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Fourth weak topic" })).toBeNull();
    expect(screen.queryByLabelText("Topic")).toBeNull();

    expect(screen.getByRole("heading", { name: "Start a lesson" })).toBeTruthy();
  });

  it("falls_back_to_the_highest_weight_competencies_when_the_plan_has_none", async () => {
    const competency = (key: string, displayName: string, coverageWeight: number) => ({
      key,
      category: "Runtime",
      displayName,
      description: "",
      coverageWeight,
      levelExpectations: {},
      skills: [],
    });
    serverApiJsonMock.mockImplementation(async (path) => {
      if (path === "/api/v1/study-workspaces") return [];
      if (path === "/api/v1/career-profiles") {
        return [
          {
            key: "dotnet-backend-engineer",
            displayName: ".NET Backend Engineer",
            description: "",
            currentVersion: 1,
          },
        ];
      }
      if (path === "/api/v1/bootstrap") return bootstrap;
      if (path.endsWith("/competencies")) {
        return {
          key: "dotnet-backend-engineer",
          version: 1,
          rubricVersion: "1",
          competencies: [
            competency("weight.low", "Lowest weight", 0.05),
            competency("weight.high", "Highest weight", 0.2),
            competency("weight.mid", "Middle weight", 0.1),
            competency("weight.second", "Second weight", 0.15),
          ],
          rubricDimensions: [],
        };
      }
      if (path === "/api/v1/learning-plan?careerProfileKey=dotnet-backend-engineer") {
        return {
          careerProfileKey: "dotnet-backend-engineer",
          displayName: ".NET Backend Engineer",
          profileVersionNumber: 1,
          completedCount: 1,
          suggested: [],
          items: [
            {
              id: "p1",
              competencyKey: "weight.low",
              competencyDisplayName: "Lowest weight",
              category: "Runtime",
              coverageWeight: 0.05,
              mastery: "proficient",
              masteryScore: 90,
              evidenceCount: 1,
              interviewEvidenceCount: 1,
              drillEvidenceCount: 0,
              codingEvidenceCount: 0,
              lastPracticedAt: null,
              nextReviewAt: null,
              reviewDue: false,
              createdAt: "2026-12-19T00:00:00Z",
              updatedAt: "2026-12-19T00:00:00Z",
            },
          ],
        };
      }
      throw new Error(`unexpected path ${path}`);
    });

    render(await StudyPage());

    const topics = screen.getByRole("list", { name: "Suggested study topics" });
    expect(
      within(topics)
        .getAllByRole("button")
        .map((button) => button.textContent),
    ).toEqual(["Highest weight", "Second weight", "Middle weight"]);
    expect(screen.queryByRole("button", { name: "Lowest weight" })).toBeNull();
  });

  describe("topic from a link", () => {
    const openStudy = async (overrides: Partial<Bootstrap>, workspaces: unknown[] = []) => {
      serverApiJsonMock.mockImplementation(async (path) => {
        if (path === "/api/v1/study-workspaces") return workspaces;
        if (path === "/api/v1/career-profiles") {
          return [{ key: "data-engineer", displayName: "Data Engineer", description: "", currentVersion: 1 }];
        }
        if (path === "/api/v1/bootstrap") return { ...bootstrap, ...overrides };
        if (path.endsWith("/competencies")) {
          return {
            competencies: [
              { key: "data.modeling", displayName: "Data modeling", coverageWeight: 0.1 },
              { key: "data.quality", displayName: "Data quality", coverageWeight: 0.2 },
            ],
          };
        }
        throw new Error(`unexpected path ${path}`);
      });
      render(
        await StudyPage({
          searchParams: Promise.resolve({ profile: "data-engineer", competency: "data.modeling" }),
        }),
      );
    };

    it("offers only the linked topic, with the form closed", async () => {
      await openStudy({});
      const topics = screen.getByRole("list", { name: "Suggested study topics" });
      expect(within(topics).getAllByRole("button").map((button) => button.textContent)).toEqual([
        "Data modeling",
      ]);
      expect(screen.queryByLabelText("Topic")).toBeNull();
    });

    it.each([
      ["AI is not available", { aiAccess: { ...bootstrap.aiAccess, aiAvailable: false } }],
      ["consent is not current", { aiConsentState: "outdated" as const }],
      ["the budget is used up", { budget: { ...bootstrap.budget, remainingPhp: 0 } }],
    ])("keeps the prefilled form when %s", async (_reason, overrides) => {
      await openStudy(overrides);
      expect(screen.queryByRole("list", { name: "Suggested study topics" })).toBeNull();
      expect((screen.getByLabelText("Competency (optional)") as HTMLSelectElement).value).toBe(
        "data.modeling",
      );
    });

    it("points at the existing workspace instead of starting the same topic twice", async () => {
      await openStudy({}, [
        {
          id: "ws-9",
          topic: "Data modeling",
          careerProfileKey: "data-engineer",
          careerProfileDisplayName: "Data Engineer",
          competencyKey: "data.modeling",
          resourceCount: 1,
          lessonCount: 1,
          referenceDocCount: 0,
          learningRecordCount: 0,
          createdAt: "2026-12-19T00:00:00Z",
          updatedAt: "2026-12-19T00:00:00Z",
        },
      ]);
      expect(screen.queryByRole("list", { name: "Suggested study topics" })).toBeNull();
      expect(
        screen.getByRole("link", { name: "Open existing workspace: Data modeling" }).getAttribute("href"),
      ).toBe("/study/ws-9");
    });
  });

  it("keeps_the_current_empty_state_without_a_primary_profile", async () => {
    serverApiJsonMock.mockImplementation(async (path) => {
      if (path === "/api/v1/study-workspaces") return [];
      if (path === "/api/v1/career-profiles") {
        return [
          {
            key: "dotnet-backend-engineer",
            displayName: ".NET Backend Engineer",
            description: "",
            currentVersion: 1,
          },
        ];
      }
      if (path === "/api/v1/bootstrap") {
        return { ...bootstrap, primaryCareerProfileKey: null };
      }
      if (path.endsWith("/competencies")) {
        return {
          key: "dotnet-backend-engineer",
          version: 1,
          rubricVersion: "1",
          competencies: [
            {
              key: "dotnet.async-concurrency",
              category: "Runtime",
              displayName: "Async and concurrency",
              description: "",
              coverageWeight: 0.1,
              levelExpectations: {},
              skills: [],
            },
          ],
          rubricDimensions: [],
        };
      }
      throw new Error(`unexpected path ${path}`);
    });

    render(await StudyPage());

    expect(
      screen.getByText(
        "No study workspaces yet. Create one to keep resources, notes and learning records.",
      ),
    ).toBeTruthy();
    expect(screen.queryByRole("list", { name: "Suggested study topics" })).toBeNull();
    expect(
      serverApiJsonMock.mock.calls.some(([path]) => path.startsWith("/api/v1/learning-plan")),
    ).toBe(false);
  });
});

describe("StudyWorkspacePage", () => {
  it("renders the workspace detail page", async () => {
    serverApiJsonMock.mockImplementation(async (path) => {
      if (path === "/api/v1/study-workspaces/ws-1") return workspace;
      if (path === "/api/v1/bootstrap") return bootstrap;
      throw new Error(`unexpected path ${path}`);
    });

    render(await StudyWorkspacePage({ params: Promise.resolve({ id: "ws-1" }) }));
    expect(screen.getByRole("heading", { name: "Distributed systems" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Mission" })).toBeTruthy();
  });

  it("maps missing workspace to notFound", async () => {
    serverApiJsonMock.mockImplementation(async (path) => {
      if (path === "/api/v1/study-workspaces/ws-missing") {
        throw new ApiError(404, "Study workspace not found.", "STUDY_WORKSPACE_NOT_FOUND");
      }
      return bootstrap;
    });

    await expect(
      StudyWorkspacePage({ params: Promise.resolve({ id: "ws-missing" }) }),
    ).rejects.toThrow("notFound");
  });

  it("forwards first trimmed focus query values and ignores blank or unknown ones", async () => {
    const scrollIntoView = vi.fn();
    Object.defineProperty(HTMLElement.prototype, "scrollIntoView", {
      value: scrollIntoView,
      configurable: true,
      writable: true,
    });
    serverApiJsonMock.mockImplementation(async (path) => {
      if (path === "/api/v1/study-workspaces/ws-1") return focusedWorkspace;
      if (path === "/api/v1/bootstrap") return bootstrap;
      throw new Error(`unexpected path ${path}`);
    });

    render(
      await StudyWorkspacePage({
        params: Promise.resolve({ id: "ws-1" }),
        searchParams: Promise.resolve({
          resource: ["  res-1  ", "res-2"],
          reference: "   ",
          record: ["rec-1"],
        }),
      }),
    );

    expect(
      (screen.getByText("Show resources (1)").closest("details") as HTMLDetailsElement).open,
    ).toBe(true);
    expect(
      (screen.getByText("Show learning records (1)").closest("details") as HTMLDetailsElement).open,
    ).toBe(true);
    expect(
      (screen.getByText("Show reference documents (1)").closest("details") as HTMLDetailsElement).open,
    ).toBe(false);
    expect(document.activeElement?.id).toBe("study-resource-res-1");
    expect(scrollIntoView).toHaveBeenCalledWith({ block: "start" });
    cleanup();

    render(
      await StudyWorkspacePage({
        params: Promise.resolve({ id: "ws-1" }),
        searchParams: Promise.resolve({
          resource: "   ",
          reference: "missing",
          record: [],
        }),
      }),
    );

    expect(
      (screen.getByText("Show resources (1)").closest("details") as HTMLDetailsElement).open,
    ).toBe(false);
    expect(
      (screen.getByText("Show reference documents (1)").closest("details") as HTMLDetailsElement).open,
    ).toBe(false);
    expect(
      (screen.getByText("Show learning records (1)").closest("details") as HTMLDetailsElement).open,
    ).toBe(false);
    expect(document.activeElement?.id).not.toBe("study-resource-res-1");
  });
});
