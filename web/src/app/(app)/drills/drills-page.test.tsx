// @vitest-environment jsdom
import { cleanup, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import { apiFetch, getBootstrap, invalidateBootstrap, type AiAccess } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { interviewDrills } from "@/lib/drills/interview-drills";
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
vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  getBootstrap: vi.fn(),
  invalidateBootstrap: vi.fn(),
}));

const serverApiJsonMock = vi.mocked(serverApiJson);
const apiFetchMock = vi.mocked(apiFetch);
const getBootstrapMock = vi.mocked(getBootstrap);
const invalidateBootstrapMock = vi.mocked(invalidateBootstrap);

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
      {
        id: `${profileKey}:sample.competency:mid:1`,
        competencyKey: "sample.competency",
        competencyDisplayName: "Sample competency",
        level: "mid",
        question: "Sample mid prep question?",
        modelAnswer: "Sample model answer.",
        rubricSignal: "Technical Accuracy: sample signal.",
        source: {
          title: "Sample source",
          publisher: "Example Docs",
          url: "https://example.org/source",
        },
      },
      {
        id: `${profileKey}:other.competency:senior:1`,
        competencyKey: "other.competency",
        competencyDisplayName: "Other competency",
        level: "senior",
        question: "Other competency question?",
        modelAnswer: "Ordered model answer.",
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
    if (path.startsWith("/api/v1/interview-prep/")) {
      return prepBankFor(decodeURIComponent(path.split("/").pop() ?? "")) as never;
    }
    throw new Error(`unexpected path: ${path}`);
  });
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
  apiFetchMock.mockReset();
  getBootstrapMock.mockReset();
  invalidateBootstrapMock.mockReset();
  getBootstrapMock.mockResolvedValue({
    aiConsentState: "current",
    aiAccess: {
      keyState: "active",
      keySource: "personal",
      maskedKey: null,
      tier: "unknown",
      limitedMode: false,
      aiAvailable: true,
    },
  } as never);
  apiFetchMock.mockImplementation(async (path: string) => {
    if (path === "/api/v1/answer-coach/evaluations") return [] as never;
    if (path === "/api/v1/interview-drill-progress") return [] as never;
    if (path === "/api/v1/prep-bank-progress") return [] as never;
    if (path.startsWith("/api/v1/interview-prep/")) {
      return prepBankFor(decodeURIComponent(path.split("/").pop() ?? "")) as never;
    }
    throw new Error(`unexpected api path: ${path}`);
  });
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
    expect(await screen.findByText("0 of 4 drilled")).toBeTruthy();
    await screen.findByRole("group", { name: "Filter prep questions by status" });
    expect(
      screen.getByRole("navigation", { name: "Career Profile" })
        .querySelector("[aria-pressed='true']")
        ?.textContent,
    ).toContain("Engineering Manager");
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/career-profiles");
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/bootstrap");
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/interview-drill-progress");
    const draft = screen.getByLabelText("Write your answer (optional)") as HTMLTextAreaElement;
    expect(draft.getAttribute("maxlength")).toBe("2000");
    expect(screen.getAllByRole("region", { name: "AI answer coach" })).toHaveLength(2);
    expect(screen.getAllByRole("button", { name: "Get AI feedback" })).toHaveLength(2);
    expect(screen.queryByText(/AI features need your own Gemini API key/)).toBeNull();
  });

  it("renders the optional drill draft and limited-mode AI answer coach notices", async () => {
    mockApi("ai-engineer");
    const missingKey: AiAccess = {
      keyState: "missing",
      keySource: "none",
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    };
    render(
      <AiAccessProvider initialAiAccess={missingKey} initialAiConsentState="current">
        {await DrillsPage()}
      </AiAccessProvider>,
    );
    await screen.findByText("0 of 3 drilled");
    await screen.findByRole("group", { name: "Filter prep questions by status" });
    await waitFor(() => expect(screen.queryByText("Loading saved AI feedback.")).toBeNull());
    expect(screen.getByLabelText("Write your answer (optional)")).toBeTruthy();

    const panels = screen.getAllByRole("region", { name: "AI answer coach" });
    expect(panels).toHaveLength(2);
    for (const panel of panels) {
      expect(within(panel).getByRole("status").textContent).toContain(
        "AI features need your own Gemini API key",
      );
      expect(
        within(panel).getByRole("link", { name: "Add Gemini API key" }).getAttribute("href"),
      ).toBe("/settings#gemini-key");
      const request = within(panel).getByRole("button", {
        name: "Get AI feedback",
      }) as HTMLButtonElement;
      expect(request.disabled).toBe(true);
    }
  });

  it("selects the requested profile from the query string", async () => {
    mockApi("engineering-manager");

    render(await DrillsPage({ searchParams: Promise.resolve({ profile: "ai-engineer" }) }));

    expect(screen.getByRole("heading", { level: 2, name: "Drills for AI Engineer" })).toBeTruthy();
    expect(await screen.findByText("0 of 3 drilled")).toBeTruthy();
    expect(
      screen.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeTruthy();
    await screen.findByRole("group", { name: "Filter prep questions by status" });
    expect(screen.getByText("Sample prep question?")).toBeTruthy();
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/interview-prep/ai-engineer");
  });

  it("prefills the prep bank from the competency and question query values", async () => {
    mockApi("engineering-manager");

    render(
      await DrillsPage({
        searchParams: Promise.resolve({
          profile: "ai-engineer",
          competency: "sample.competency",
          question: "ai-engineer:sample.competency:mid:1",
        }),
      }),
    );

    expect(
      await screen.findByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeTruthy();
    await screen.findByRole("group", { name: "Filter prep questions by status" });
    expect(screen.getByRole("region", { name: "Interview Prep Bank" }).id).toBe("prep-bank");
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe(
      "sample.competency",
    );
    expect(
      screen.getByRole("heading", { level: 3, name: "Sample mid prep question?" }),
    ).toBeTruthy();
    expect(screen.queryByRole("region", { name: "Model answer" })).toBeNull();
  });

  it("trims repeated competency and question query values and ignores blanks", async () => {
    mockApi("engineering-manager");
    const { unmount } = render(
      await DrillsPage({
        searchParams: Promise.resolve({
          profile: "ai-engineer",
          competency: [" sample.competency ", "other.competency"],
          question: [" ai-engineer:sample.competency:mid:1 ", "ai-engineer:sample.competency:junior:1"],
        }),
      }),
    );
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe(
      "sample.competency",
    );
    expect(
      screen.getByRole("heading", { level: 3, name: "Sample mid prep question?" }),
    ).toBeTruthy();
    unmount();

    render(
      await DrillsPage({
        searchParams: Promise.resolve({
          profile: "ai-engineer",
          competency: "  ",
          question: "  ",
        }),
      }),
    );
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe("all");
    expect(
      screen.getByRole("heading", { level: 3, name: "Sample prep question?" }),
    ).toBeTruthy();
  });

  it("falls back to the first profile for unknown query values", async () => {
    mockApi("missing-profile");

    render(await DrillsPage({ searchParams: Promise.resolve({ profile: "missing" }) }));

    expect(
      screen.getByRole("heading", { level: 2, name: "Drills for .NET Backend Engineer" }),
    ).toBeTruthy();
    expect(await screen.findByText("0 of 3 drilled")).toBeTruthy();
  });

  it("focuses the requested drill from the query string", async () => {
    mockApi("engineering-manager");
    const aiDrills = interviewDrills["ai-engineer"];
    const requested = aiDrills.find((drill) => drill.id === "ai-eval-release-decision")!;

    render(
      await DrillsPage({
        searchParams: Promise.resolve({ profile: "ai-engineer", drill: "ai-eval-release-decision" }),
      }),
    );

    expect(screen.getByRole("heading", { level: 2, name: requested.title })).toBeTruthy();
    expect(screen.queryByRole("heading", { level: 2, name: aiDrills[0].title })).toBeNull();
  });

  it("uses the first drill query value, ignores blanks and falls back for unknown drills", async () => {
    mockApi("engineering-manager");
    const aiDrills = interviewDrills["ai-engineer"];
    const requested = aiDrills.find((drill) => drill.id === "ai-eval-release-decision")!;

    render(
      await DrillsPage({
        searchParams: Promise.resolve({
          profile: "ai-engineer",
          drill: ["ai-eval-release-decision", "ai-rag-retrieval-quality"],
        }),
      }),
    );
    expect(screen.getByRole("heading", { level: 2, name: requested.title })).toBeTruthy();

    cleanup();
    render(
      await DrillsPage({
        searchParams: Promise.resolve({ profile: "ai-engineer", drill: "unknown-drill" }),
      }),
    );
    expect(screen.getByRole("heading", { level: 2, name: aiDrills[0].title })).toBeTruthy();

    cleanup();
    render(
      await DrillsPage({
        searchParams: Promise.resolve({ profile: "ai-engineer", drill: "  " }),
      }),
    );
    expect(screen.getByRole("heading", { level: 2, name: aiDrills[0].title })).toBeTruthy();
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

  it("renders the connecting shell while the API is not ready", async () => {
    serverApiJsonMock.mockRejectedValue(new NotReadyError());

    render(await DrillsPage());

    expect(screen.getByText("Connecting")).toBeTruthy();
  });
});
