// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";

import AnswersPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/answers" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  usePathname: () => "/answers",
  useRouter: () => ({ push: vi.fn(), refresh: vi.fn(), replace: vi.fn() }),
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);

function validPrepItem(overrides: Record<string, unknown> = {}) {
  return {
    profileKey: "dotnet-backend-engineer",
    profileDisplayName: ".NET Backend Engineer",
    competencyKey: "dotnet.csharp-type-system",
    competencyDisplayName: "C# type system and language features",
    questionId: "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
    question: "Explain value and reference types.",
    answerDraft: "Draft answer.",
    rating: "needs-practice",
    saved: true,
    updatedAt: "2026-12-22T09:00:00Z",
    deepLink: "/drills?profile=dotnet-backend-engineer#prep-bank",
    ...overrides,
  };
}

function validPayload() {
  return {
    counts: {
      prepBank: 1,
      practiceDrill: 0,
      interview: 0,
      codingAttempt: 0,
      answerCoach: 0,
      total: 1,
    },
    prepBank: [
      validPrepItem(),
      validPrepItem({ question: "Duplicate ignored question" }),
      validPrepItem({ questionId: "missing-question-fields", question: "" }),
    ],
    practiceDrills: [],
    interviewAnswers: [],
    codingAttempts: [],
    answerCoach: [],
  };
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
});

afterEach(cleanup);

describe("AnswersPage", () => {
  it("redirects unauthorized sessions to sign-in with the return URL", async () => {
    serverApiJsonMock.mockRejectedValue(new UnauthorizedError());

    await expect(AnswersPage()).rejects.toThrow("redirect:/signin?returnUrl=%2Fanswers");
  });

  it("renders the connecting shell while the API is not ready", async () => {
    serverApiJsonMock.mockRejectedValue(new NotReadyError());

    render(await AnswersPage());

    expect(screen.getByText("Connecting")).toBeTruthy();
  });

  it("renders the header, description and normalized library on success", async () => {
    serverApiJsonMock.mockResolvedValue(validPayload());

    render(await AnswersPage());

    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/answer-library");
    expect(screen.getByRole("heading", { level: 1, name: "My Answers" })).toBeTruthy();
    expect(
      screen.getByText(
        "Revisit your saved answers, practice drills, interview answers, coding attempts and AI feedback in one read-only place.",
      ),
    ).toBeTruthy();
    expect(screen.getByText("Explain value and reference types.")).toBeTruthy();
    expect(screen.getByText("Showing 1 of 1 answers.")).toBeTruthy();
    expect(screen.queryByText("Duplicate ignored question")).toBeNull();
  });

  it.each([
    ["api error", new ApiError(500, "boom")],
    ["null payload", null],
    ["array payload", []],
    ["string payload", "not a library"],
    ["number payload", 42],
  ])("passes the load-failed state for %s", async (_label, outcome) => {
    if (outcome instanceof Error) {
      serverApiJsonMock.mockRejectedValue(outcome);
    } else {
      serverApiJsonMock.mockResolvedValue(outcome);
    }

    render(await AnswersPage());

    expect(screen.getByRole("heading", { level: 1, name: "My Answers" })).toBeTruthy();
    expect(screen.getByRole("alert").textContent).toContain(
      "Couldn't load your answers. Try again.",
    );
    expect(screen.getByRole("button", { name: "Retry" })).toBeTruthy();
    expect(screen.queryByRole("group", { name: "Answer sources" })).toBeNull();
  });
});
