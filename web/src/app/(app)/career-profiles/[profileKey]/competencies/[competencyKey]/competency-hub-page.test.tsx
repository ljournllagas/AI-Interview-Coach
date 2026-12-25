// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson, serverApiJsonOrNull } from "@/lib/api/server-fetch";
import type { Bootstrap } from "@/lib/api/client";
import type { CompetencyHubView } from "@/lib/career-profiles/types";

import CompetencyHubPage from "./page";

const { notFoundMock, redirectMock } = vi.hoisted(() => ({
  notFoundMock: vi.fn(() => {
    throw new Error("notFound");
  }),
  redirectMock: vi.fn((url: string) => {
    throw new Error(`redirect:${url}`);
  }),
}));

vi.mock("next/headers", () => ({
  headers: async () =>
    new Headers({
      "x-pathname": "/career-profiles/dotnet-backend-engineer/competencies/dotnet.efcore-data-access",
    }),
}));

vi.mock("next/navigation", () => ({
  notFound: notFoundMock,
  redirect: redirectMock,
}));

vi.mock("@/lib/api/server-fetch", () => ({
  serverApiJson: vi.fn(),
  serverApiJsonOrNull: vi.fn(),
}));

const serverApiJsonMock = vi.mocked(serverApiJson);
const serverApiJsonOrNullMock = vi.mocked(serverApiJsonOrNull);

function hubFixture(overrides: Partial<CompetencyHubView> = {}): CompetencyHubView {
  return {
    profileKey: "dotnet-backend-engineer",
    profileDisplayName: ".NET Backend Engineer",
    profileVersionNumber: 3,
    rubricVersion: "2",
    competency: {
      key: "dotnet.efcore-data-access",
      category: "SQL, data modeling, and EF Core",
      displayName: "EF Core data access",
      description: "Model configuration and query translation with EF Core.",
      coverageWeight: 0.05,
      levelExpectations: {
        junior: "Junior expectation.",
        mid: "Mid expectation.",
        senior: "Senior expectation.",
        architect: "Architect expectation.",
      },
      skills: [],
    },
    mastery: {
      mastery: "not_started",
      masteryScore: null,
      evidenceCount: 0,
      interviewEvidenceCount: 0,
      drillEvidenceCount: 0,
      codingEvidenceCount: 0,
      lastPracticedAt: null,
      nextReviewAt: null,
      reviewDue: false,
    },
    studyResources: [],
    studyWorkspaces: [],
    prepQuestions: [],
    drills: [],
    codingChallenges: [],
    ...overrides,
  };
}

function bootstrapFixture(overrides: Partial<Bootstrap> = {}): Bootstrap {
  return {
    appVersion: "dev",
    profileComplete: true,
    aiConsentState: "current",
    consentVersion: "2026-12-21",
    voiceConsentState: "current",
    voiceConsentVersion: "2026-12-21",
    csrfToken: "token",
    budget: {
      capPhp: 1000,
      spentPhp: 0,
      reservedPhp: 0,
      remainingPhp: 1000,
      warning: false,
    },
    onboarding: { complete: true, currentStep: null },
    primaryCareerProfileKey: "dotnet-backend-engineer",
    selectedCareerProfileKeys: ["dotnet-backend-engineer"],
    aiAccess: {
      keyState: "active",
      keySource: "personal",
      maskedKey: null,
      tier: null,
      limitedMode: false,
      aiAvailable: true,
    },
    ...overrides,
  };
}

const params = { profileKey: "dotnet-backend-engineer", competencyKey: "dotnet.efcore-data-access" };

beforeEach(() => {
  serverApiJsonMock.mockReset();
  serverApiJsonOrNullMock.mockReset();
  notFoundMock.mockClear();
  redirectMock.mockClear();
});

afterEach(cleanup);

describe("CompetencyHubPage", () => {
  it("fetches the hub and secondary data in parallel and resolves the saved level", async () => {
    const hub = hubFixture();
    serverApiJsonMock.mockImplementation((async (path: string) => {
      if (
        path ===
        "/api/v1/career-profiles/dotnet-backend-engineer/competencies/dotnet.efcore-data-access/hub"
      ) {
        return hub;
      }
      throw new Error(`unexpected ${path}`);
    }) as typeof serverApiJson);
    serverApiJsonOrNullMock.mockImplementation((async (path: string) => {
      if (path === "/api/v1/developer-profile") return { defaultTargetLevel: "senior" };
      if (path === "/api/v1/bootstrap") return bootstrapFixture();
      if (path === "/auth/me") return { email: "ada@example.com" };
      throw new Error(`unexpected ${path}`);
    }) as typeof serverApiJsonOrNull);

    render(await CompetencyHubPage({ params: Promise.resolve(params) }));

    expect(screen.getByRole("heading", { level: 1, name: "EF Core data access" })).toBeTruthy();
    // The account scopes the saved "Start here" checks.
    expect(screen.getByText(/your checks are saved in this browser\./)).toBeTruthy();
    expect(screen.getAllByText("Senior").length).toBeGreaterThan(0);
    expect(screen.getAllByText("Senior expectation.").length).toBeGreaterThan(0);
    expect(screen.getByRole("link", { name: "Mock interview" }).getAttribute("href")).toBe(
      "/interviews/new?profile=dotnet-backend-engineer&level=senior&mode=learning&competency=dotnet.efcore-data-access",
    );
    expect(serverApiJsonMock).toHaveBeenCalledWith(
      "/api/v1/career-profiles/dotnet-backend-engineer/competencies/dotnet.efcore-data-access/hub",
    );
    expect(serverApiJsonOrNullMock).toHaveBeenCalledWith("/api/v1/developer-profile");
    expect(serverApiJsonOrNullMock).toHaveBeenCalledWith("/api/v1/bootstrap");
    expect(serverApiJsonOrNullMock).toHaveBeenCalledWith("/auth/me");
  });

  it("falls back to Mid-level and not-blocked AI when secondary fetches return null", async () => {
    serverApiJsonMock.mockImplementation((async () => hubFixture()) as typeof serverApiJson);
    serverApiJsonOrNullMock.mockImplementation((async () => null) as typeof serverApiJsonOrNull);

    render(await CompetencyHubPage({ params: Promise.resolve(params) }));

    expect(screen.getAllByText("Mid-level").length).toBeGreaterThan(0);
    expect(screen.getAllByText("Mid expectation.").length).toBeGreaterThan(0);
    expect(screen.getByRole("link", { name: "Mock interview" })).toBeTruthy();
  });

  it("renders AI blockers from bootstrap as settings links", async () => {
    serverApiJsonMock.mockImplementation((async () => hubFixture()) as typeof serverApiJson);
    serverApiJsonOrNullMock.mockImplementation((async (path: string) => {
      if (path === "/api/v1/developer-profile") return null;
      return bootstrapFixture({
        aiAccess: {
          keyState: "missing",
          keySource: "none",
          maskedKey: null,
          tier: null,
          limitedMode: true,
          aiAvailable: false,
        },
      });
    }) as typeof serverApiJsonOrNull);

    const { unmount } = render(await CompetencyHubPage({ params: Promise.resolve(params) }));
    expect(screen.queryByRole("link", { name: "Mock interview" })).toBeNull();
    expect(screen.getByRole("link", { name: "Add Gemini API key" }).getAttribute("href")).toBe(
      "/settings#gemini-key",
    );
    unmount();

    serverApiJsonOrNullMock.mockImplementation((async (path: string) => {
      if (path === "/api/v1/developer-profile") return null;
      return bootstrapFixture({
        aiConsentState: "outdated",
        aiAccess: {
          keyState: "active",
          keySource: "personal",
          maskedKey: null,
          tier: null,
          limitedMode: false,
          aiAvailable: false,
        },
      });
    }) as typeof serverApiJsonOrNull);

    render(await CompetencyHubPage({ params: Promise.resolve(params) }));
    expect(screen.getByRole("link", { name: "Review AI consent" }).getAttribute("href")).toBe(
      "/settings#privacy",
    );
  });

  it("encodes awaited route params before fetching and building links", async () => {
    const hub = hubFixture({
      profileKey: "a b/c",
      competency: {
        ...hubFixture().competency,
        key: "x?y",
      },
    });
    serverApiJsonMock.mockImplementation((async () => hub) as typeof serverApiJson);
    serverApiJsonOrNullMock.mockImplementation((async () => null) as typeof serverApiJsonOrNull);

    render(
      await CompetencyHubPage({
        params: Promise.resolve({ profileKey: "a b/c", competencyKey: "x?y" }),
      }),
    );

    expect(serverApiJsonMock).toHaveBeenCalledWith(
      "/api/v1/career-profiles/a%20b%2Fc/competencies/x%3Fy/hub",
    );
    expect(
      screen
        .getByRole("link", { name: "Back to Learning Map" })
        .getAttribute("href"),
    ).toBe("/career-profiles?profile=a%20b%2Fc");
    expect(screen.getByRole("link", { name: "Mock interview" }).getAttribute("href")).toBe(
      "/interviews/new?profile=a%20b%2Fc&level=mid&mode=learning&competency=x%3Fy",
    );
  });

  it("redirects to sign in when the hub or a secondary fetch is unauthorized", async () => {
    serverApiJsonMock.mockRejectedValue(new UnauthorizedError());
    serverApiJsonOrNullMock.mockResolvedValue(null as never);

    await expect(CompetencyHubPage({ params: Promise.resolve(params) })).rejects.toThrow(
      "redirect:/signin?returnUrl=%2Fcareer-profiles%2Fdotnet-backend-engineer%2Fcompetencies%2Fdotnet.efcore-data-access",
    );
    expect(redirectMock).toHaveBeenCalledWith(
      "/signin?returnUrl=%2Fcareer-profiles%2Fdotnet-backend-engineer%2Fcompetencies%2Fdotnet.efcore-data-access",
    );

    serverApiJsonMock.mockResolvedValue(hubFixture() as never);
    serverApiJsonOrNullMock.mockRejectedValue(new UnauthorizedError());

    await expect(CompetencyHubPage({ params: Promise.resolve(params) })).rejects.toThrow(
      "redirect:/signin?returnUrl=%2Fcareer-profiles%2Fdotnet-backend-engineer%2Fcompetencies%2Fdotnet.efcore-data-access",
    );
  });

  it("renders the connecting shell when the hub or a secondary fetch is not ready", async () => {
    serverApiJsonMock.mockRejectedValue(new NotReadyError());
    serverApiJsonOrNullMock.mockResolvedValue(null as never);

    render(await CompetencyHubPage({ params: Promise.resolve(params) }));
    expect(screen.getByText("Connecting")).toBeTruthy();
    cleanup();

    serverApiJsonMock.mockResolvedValue(hubFixture() as never);
    serverApiJsonOrNullMock.mockRejectedValue(new NotReadyError());

    render(await CompetencyHubPage({ params: Promise.resolve(params) }));
    expect(screen.getByText("Connecting")).toBeTruthy();
  });

  it("maps a hub 404 to notFound and rethrows other failures", async () => {
    serverApiJsonMock.mockRejectedValue(
      new ApiError(404, "Competency not found.", "COMPETENCY_NOT_FOUND"),
    );
    serverApiJsonOrNullMock.mockResolvedValue(null as never);

    await expect(CompetencyHubPage({ params: Promise.resolve(params) })).rejects.toThrow("notFound");
    expect(notFoundMock).toHaveBeenCalledOnce();

    const boom = new ApiError(500, "Server error.", "INTERNAL_ERROR");
    serverApiJsonMock.mockRejectedValue(boom);

    await expect(CompetencyHubPage({ params: Promise.resolve(params) })).rejects.toBe(boom);
    expect(notFoundMock).toHaveBeenCalledOnce();
  });
});
