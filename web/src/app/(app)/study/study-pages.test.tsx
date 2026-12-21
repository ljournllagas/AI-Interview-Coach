// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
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
        "Build a source-grounded study workspace from your own resources; generate lessons, retrieval quizzes and references with a Gemini key, and keep learning records.",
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
