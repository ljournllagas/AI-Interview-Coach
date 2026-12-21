// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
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

beforeEach(() => {
  serverApiJsonMock.mockReset();
});

afterEach(cleanup);

describe("PracticeDrillPage", () => {
  it("page_renders_drill_from_get", async () => {
    serverApiJsonMock.mockResolvedValueOnce(drill());

    render(await PracticeDrillPage({ params: Promise.resolve({ id: "drill-1" }) }));

    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/practice-drills/drill-1");
    expect(screen.getByText("How do you prevent deadlocks?")).toBeTruthy();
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
    serverApiJsonMock
      .mockResolvedValueOnce(drill({ id: "drill-1", question: "How do you prevent deadlocks?" }))
      .mockResolvedValueOnce(drill({ id: "drill-2", question: "What causes a race condition?" }));
    const { rerender } = render(
      await PracticeDrillPage({ params: Promise.resolve({ id: "drill-1" }) }),
    );
    expect(screen.getByText("How do you prevent deadlocks?")).toBeTruthy();

    rerender(await PracticeDrillPage({ params: Promise.resolve({ id: "drill-2" }) }));

    expect(screen.getByText("What causes a race condition?")).toBeTruthy();
    expect(screen.queryByText("How do you prevent deadlocks?")).toBeNull();
  });
});
