// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { createHash } from "node:crypto";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { drillsStorageKey } from "@/lib/drills/progress";
import { interviewDrills } from "@/lib/drills/interview-drills";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";

import DrillsPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/drills" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);

const profiles = [
  {
    key: "dotnet-backend-engineer",
    displayName: ".NET Backend Engineer",
    description: "Backend engineering.",
    currentVersion: 2,
  },
  { key: "ai-engineer", displayName: "AI Engineer", description: "AI systems.", currentVersion: 2 },
  {
    key: "engineering-manager",
    displayName: "Engineering Manager",
    description: "Leads teams.",
    currentVersion: 2,
  },
];

function prepBankFor(profileKey: string) {
  return {
    profileKey,
    profileVersion: 1,
    items: [
      {
        id: `${profileKey}:sample.competency:junior:1`,
        competencyKey: "sample.competency",
        competencyDisplayName: "Sample competency",
        level: "junior",
        question: "Sample prep question?",
        modelAnswer: "Sample model answer.",
        rubricSignal: "Technical Accuracy: sample signal.",
        source: {
          title: "Sample source",
          publisher: "Example Docs",
          url: "https://example.org/source",
        },
      },
    ],
  };
}

function mockApi(primaryCareerProfileKey: string | null, profileList = profiles) {
  serverApiJsonMock.mockImplementation(async (path: string) => {
    if (path === "/api/v1/career-profiles") return profileList as never;
    if (path === "/api/v1/bootstrap") {
      return { primaryCareerProfileKey } as never;
    }
    if (path === "/auth/me") return { email: "Ada@Example.test" } as never;
    if (path.startsWith("/api/v1/interview-prep/")) {
      return prepBankFor(decodeURIComponent(path.split("/").pop() ?? "")) as never;
    }
    throw new Error(`unexpected path: ${path}`);
  });
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
  window.localStorage.clear();
});

afterEach(() => {
  cleanup();
  window.localStorage.clear();
});

describe("DrillsPage", () => {
  it("renders the Interview Drills page and defaults to the primary Career Profile", async () => {
    mockApi("engineering-manager");

    render(await DrillsPage());

    expect(screen.getByRole("heading", { level: 1, name: "Interview Drills" })).toBeTruthy();
    expect(
      screen.getByText(/Practice role-specific interview answers.*No Gemini API key needed\./),
    ).toBeTruthy();
    expect(screen.getByRole("heading", { level: 2, name: "Drills for Engineering Manager" })).toBeTruthy();
    expect(
      screen.getByRole("navigation", { name: "Career Profile" })
        .querySelector("[aria-pressed='true']")
        ?.textContent,
    ).toContain("Engineering Manager");
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/career-profiles");
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/bootstrap");
  });

  it("selects the requested profile from the query string", async () => {
    mockApi("engineering-manager");

    render(await DrillsPage({ searchParams: Promise.resolve({ profile: "ai-engineer" }) }));

    expect(screen.getByRole("heading", { level: 2, name: "Drills for AI Engineer" })).toBeTruthy();
    expect(screen.getByText("0 of 3 drilled")).toBeTruthy();
    expect(
      screen.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeTruthy();
    expect(screen.getByText("Sample prep question?")).toBeTruthy();
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/interview-prep/ai-engineer");
  });

  it("falls back to the first profile for unknown query values", async () => {
    mockApi("missing-profile");

    render(await DrillsPage({ searchParams: Promise.resolve({ profile: "missing" }) }));

    expect(
      screen.getByRole("heading", { level: 2, name: "Drills for .NET Backend Engineer" }),
    ).toBeTruthy();
  });

  it("shows an empty state when no Career Profiles are published", async () => {
    mockApi(null, []);

    render(await DrillsPage());

    expect(screen.getByText("No active career profiles")).toBeTruthy();
    expect(
      screen.getByText("Interview Drills appear once a Career Profile is published."),
    ).toBeTruthy();
    expect(screen.queryByRole("navigation", { name: "Career Profile" })).toBeNull();
  });

  it("redirects signed-out visitors to sign in", async () => {
    serverApiJsonMock.mockRejectedValue(new UnauthorizedError());

    await expect(DrillsPage()).rejects.toThrow("redirect:/signin?returnUrl=%2Fdrills");
  });

  it("scopes saved drill progress to a hashed account key without exposing the email", async () => {
    mockApi("ai-engineer");
    const accountKey = createHash("sha256")
      .update("ada@example.test")
      .digest("hex")
      .slice(0, 24);
    const drillId = interviewDrills["ai-engineer"][0].id;
    window.localStorage.setItem(
      drillsStorageKey(accountKey),
      JSON.stringify({
        "ai-engineer": { [drillId]: { rating: "solid", updatedAt: "2026-12-19T10:00:00.000Z" } },
      }),
    );

    const { container } = render(await DrillsPage());

    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();
    expect(serverApiJsonMock).toHaveBeenCalledWith("/auth/me");
    expect(container.innerHTML).not.toContain("ada@example.test");
    expect(container.innerHTML).not.toContain(accountKey);
    expect(drillsStorageKey(accountKey)).toBe(`interview-drills-v1:${accountKey}`);
  });

  it("renders the connecting shell while the API is not ready", async () => {
    serverApiJsonMock.mockRejectedValue(new NotReadyError());

    render(await DrillsPage());

    expect(screen.getByText("Connecting")).toBeTruthy();
  });
});
