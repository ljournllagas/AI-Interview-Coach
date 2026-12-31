// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { ApiError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { accountStorageKey } from "@/lib/drills/drafts";

import ProjectPage from "./page";

const { notFoundMock, redirectMock } = vi.hoisted(() => ({
  notFoundMock: vi.fn(() => {
    throw new Error("notFound");
  }),
  redirectMock: vi.fn((url: string) => {
    throw new Error(`redirect:${url}`);
  }),
}));

vi.mock("next/headers", () => ({ headers: async () => new Headers() }));
vi.mock("next/navigation", () => ({ notFound: notFoundMock, redirect: redirectMock }));
vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn(), serverApiJsonOrNull: vi.fn() }));
vi.mock("@/components/projects/project-guide", () => ({
  ProjectGuide: ({
    competencyNames,
    accountKey,
  }: {
    competencyNames: Record<string, string> | null;
    accountKey: string | null;
  }) => (
    <>
      <p>guide {competencyNames ? Object.values(competencyNames).join(",") : "without names"}</p>
      <p>account {accountKey ?? "unknown"}</p>
    </>
  ),
}));

const serverApiJsonMock = vi.mocked(serverApiJson);
const progress = { project: {}, doneIds: [], answers: {} };
const page = () => ProjectPage({ params: Promise.resolve({ profileKey: "dotnet-backend-engineer" }) });

function respond(project: () => Promise<unknown>, competencies: () => Promise<unknown>) {
  serverApiJsonMock.mockImplementation((path: string) => {
    if (path === "/auth/me") return Promise.resolve({ email: "learner@example.com" }) as Promise<never>;
    return (path.endsWith("/project") ? project() : competencies()) as Promise<never>;
  });
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
});
afterEach(cleanup);

describe("ProjectPage", () => {
  it("gives the guide the project and the competency names", async () => {
    respond(
      async () => progress,
      async () => ({ competencies: [{ key: "a", displayName: "Alpha" }] }),
    );

    render(await page());

    expect(screen.getByText("guide Alpha")).toBeTruthy();
    expect(screen.getByText(`account ${accountStorageKey("learner@example.com")}`)).toBeTruthy();
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/career-profiles/dotnet-backend-engineer/project");
  });

  it("still shows the steps when the competencies request fails", async () => {
    respond(
      async () => progress,
      async () => {
        throw new ApiError(500, "boom");
      },
    );

    render(await page());

    expect(screen.getByText("guide without names")).toBeTruthy();
  });

  it("shows the not-found page when no project is offered", async () => {
    respond(
      async () => {
        throw new ApiError(404, "Project not found.", "PROJECT_NOT_FOUND");
      },
      async () => ({ competencies: [] }),
    );

    await expect(page()).rejects.toThrow("notFound");
  });

  it("fails the page when the account is unknown, so kept notes are never skipped", async () => {
    serverApiJsonMock.mockImplementation((path: string) => {
      if (path === "/auth/me") return Promise.reject(new ApiError(500, "boom")) as Promise<never>;
      return Promise.resolve(progress) as Promise<never>;
    });

    await expect(page()).rejects.toThrow("boom");
  });

  it("sends a signed-out user to sign in", async () => {
    respond(
      async () => {
        throw new UnauthorizedError();
      },
      async () => ({ competencies: [] }),
    );

    await expect(page()).rejects.toThrow(
      "redirect:/signin?returnUrl=%2Fcareer-profiles%2Fdotnet-backend-engineer%2Fproject",
    );
  });
});
