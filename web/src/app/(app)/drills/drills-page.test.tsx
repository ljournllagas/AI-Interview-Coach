// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import { apiFetch, getBootstrap, invalidateBootstrap, type AiAccess } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { levelsForDrill } from "@/lib/drills/drill-levels";
import { interviewDrills } from "@/lib/drills/interview-drills";
import { serverApiJson } from "@/lib/api/server-fetch";

import DrillsPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/drills" }),
}));

const navigationMock = vi.hoisted(() => {
  let search = "";
  const listeners = new Set<() => void>();
  return {
    get: () => search,
    subscribe: (listener: () => void) => {
      listeners.add(listener);
      return () => {
        listeners.delete(listener);
      };
    },
    sync: () => {
      const next = window.location.search.replace(/^\?/, "");
      if (next === search) return;
      search = next;
      for (const listener of listeners) listener();
    },
  };
});

vi.mock("next/navigation", async () => {
  const React = await import("react");
  return {
    redirect: (url: string) => {
      throw new Error(`redirect:${url}`);
    },
    useSearchParams: () => {
      const search = React.useSyncExternalStore(
        navigationMock.subscribe,
        navigationMock.get,
        navigationMock.get,
      );
      return React.useMemo(() => new URLSearchParams(search), [search]);
    },
  };
});

const originalPushState = window.history.pushState;
const originalReplaceState = window.history.replaceState;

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

/** The Prep Bank's own level filter; the drills view has a level select too. */
function prepLevelSelect() {
  return within(document.getElementById("prep-bank") as HTMLElement).getByLabelText(
    "Level",
  ) as HTMLSelectElement;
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
  window.history.pushState = (data: unknown, unused: string, url?: string | URL | null) => {
    originalPushState.call(window.history, data, unused, url);
    navigationMock.sync();
  };
  window.history.replaceState = (data: unknown, unused: string, url?: string | URL | null) => {
    originalReplaceState.call(window.history, data, unused, url);
    navigationMock.sync();
  };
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
    if (path === "/api/v1/interview-drill-progress/drafts") return [] as never;
    if (path === "/api/v1/prep-bank-progress") return [] as never;
    if (path.startsWith("/api/v1/interview-prep/")) {
      return prepBankFor(decodeURIComponent(path.split("/").pop() ?? "")) as never;
    }
    throw new Error(`unexpected api path: ${path}`);
  });
  window.localStorage.clear();
  window.history.replaceState(null, "", "/drills");
});

afterEach(() => {
  cleanup();
  window.history.pushState = originalPushState;
  window.history.replaceState = originalReplaceState;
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
    expect(await screen.findByText(`0 of ${interviewDrills["engineering-manager"].length} drilled`)).toBeTruthy();
    await screen.findByRole("combobox", {
      name: "Status",
      hidden: true,
    });
    expect(screen.getByLabelText("Career Profile").tagName).toBe("SELECT");
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe(
      "engineering-manager",
    );
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/career-profiles");
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/bootstrap");
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/interview-drill-progress");
    const draft = screen.getByLabelText("Write your answer (optional)") as HTMLTextAreaElement;
    expect(draft.getAttribute("maxlength")).toBe("2000");
    expect(screen.getAllByRole("region", { name: "AI answer coach" })).toHaveLength(1);
    expect(screen.getAllByRole("button", { name: "Get AI feedback" })).toHaveLength(1);
    expect(screen.queryByText(/AI features need your own Gemini API key/)).toBeNull();

    const nav = screen.getByRole("navigation", { name: "Practice type" });
    expect(within(nav).getByRole("link", { name: "Practice drills" }).getAttribute("aria-current")).toBe(
      "page",
    );
    expect(
      within(nav).getByRole("link", { name: "Practice drills" }).getAttribute("href"),
    ).toBe("/drills?view=drills&profile=engineering-manager");
    expect(screen.queryByRole("heading", { level: 2, name: /Interview Prep Bank/ })).toBeNull();
  });

  it("renders the compact limited-mode answer coach notice on both views without a request button", async () => {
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
    await screen.findByText(`0 of ${interviewDrills["ai-engineer"].length} drilled`);
    await waitFor(() => expect(screen.queryByText("Loading saved AI feedback.")).toBeNull());
    const drillPanel = screen.getByRole("region", { name: "AI answer coach" });
    expect(within(drillPanel).getByRole("status").textContent).toContain(
      "AI features need your own Gemini API key.",
    );
    expect(
      within(drillPanel).getByRole("link", { name: "Add Gemini API key" }).getAttribute("href"),
    ).toBe("/settings#gemini-key");
    expect(within(drillPanel).queryByRole("button", { name: "Get AI feedback" })).toBeNull();
    expect(within(drillPanel).queryByText(/Uses your Gemini API key and monthly AI budget/)).toBeNull();

    fireEvent.click(screen.getByRole("link", { name: "Prep Bank" }));
    const prepPanel = screen.getByRole("region", { name: "AI answer coach" });
    expect(within(prepPanel).getByRole("status").textContent).toContain(
      "AI features need your own Gemini API key.",
    );
    expect(within(prepPanel).queryByRole("button", { name: "Get AI feedback" })).toBeNull();
    expect(screen.getByLabelText("Write your answer first (optional)")).toBeTruthy();
  });

  it("selects the requested profile from the query string and keeps it on the protocol links", async () => {
    mockApi("engineering-manager");

    render(await DrillsPage({ searchParams: Promise.resolve({ profile: "ai-engineer" }) }));

    expect(screen.getByRole("heading", { level: 2, name: "Drills for AI Engineer" })).toBeTruthy();
    expect(await screen.findByText(`0 of ${interviewDrills["ai-engineer"].length} drilled`)).toBeTruthy();
    expect(
      screen.getByRole("link", { name: "Prep Bank" }).getAttribute("href"),
    ).toBe("/drills?view=prep-bank&profile=ai-engineer");
    expect(screen.queryByRole("heading", { level: 2, name: /Interview Prep Bank/ })).toBeNull();

    fireEvent.click(screen.getByRole("link", { name: "Prep Bank" }));
    expect(
      screen.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeTruthy();
    await screen.findByRole("combobox", { name: "Status" });
    expect(screen.getByText("Sample prep question?")).toBeTruthy();
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/interview-prep/ai-engineer");
  });

  it("opens Interview Drills on the learner's default target level", async () => {
    mockApi("ai-engineer");
    const base = serverApiJsonMock.getMockImplementation()!;
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") return { defaultTargetLevel: "junior" } as never;
      if (path === "/auth/me") return { email: "learner@example.com" } as never;
      return base(path);
    });

    render(await DrillsPage({ searchParams: Promise.resolve({ profile: "ai-engineer" }) }));

    const drills = interviewDrills["ai-engineer"];
    const juniorCount = drills.filter((drill) => levelsForDrill(drill.id).includes("junior")).length;
    expect(await screen.findByText(`0 of ${drills.length} drilled`)).toBeTruthy();
    const level = screen.getByLabelText("Level", { selector: "#drills-level" }) as HTMLSelectElement;
    expect(level.value).toBe("junior");
    expect(
      screen.getByText(
        `Showing ${juniorCount} of ${drills.length} drills, starting at your target level: Junior.`,
      ),
    ).toBeTruthy();
    expect(screen.getByRole("button", { name: "Show all levels" })).toBeTruthy();
  });

  it("opens the Prep Bank on the learner's default target level", async () => {
    mockApi("engineering-manager");
    const base = serverApiJsonMock.getMockImplementation()!;
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/developer-profile") return { defaultTargetLevel: "senior" } as never;
      if (path === "/auth/me") return { email: "learner@example.com" } as never;
      return base(path);
    });

    render(
      await DrillsPage({
        searchParams: Promise.resolve({ profile: "ai-engineer", view: "prep-bank" }),
      }),
    );

    await screen.findByRole("combobox", { name: "Status" });
    expect(prepLevelSelect().value).toBe("senior");
    expect(
      screen.getByRole("heading", { level: 3, name: "Other competency question?" }),
    ).toBeTruthy();
    expect(screen.getByRole("button", { name: "Show all levels" })).toBeTruthy();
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
    await screen.findByRole("combobox", { name: "Status" });
    expect(screen.getByRole("region", { name: "Interview Prep Bank" }).id).toBe("prep-bank");
    expect(prepLevelSelect().value).toBe("all");
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe(
      "sample.competency",
    );
    expect((screen.getByLabelText("Status") as HTMLSelectElement).value).toBe("all");
    expect(screen.getByRole("button", { name: "Bookmarked only" }).getAttribute("aria-pressed")).toBe(
      "false",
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
          view: "prep-bank",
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
    expect(await screen.findByText(`0 of ${interviewDrills["dotnet-backend-engineer"].length} drilled`)).toBeTruthy();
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

  it("opens Practice drills without a view unless competency or question selects the Prep Bank", async () => {
    mockApi("ai-engineer");
    const cases: Array<{
      params: Record<string, string>;
      view: "drills" | "prep-bank";
    }> = [
      { params: {}, view: "drills" },
      { params: { view: "unknown" }, view: "drills" },
      { params: { view: "unknown", competency: "sample.competency" }, view: "prep-bank" },
      { params: { competency: "sample.competency" }, view: "prep-bank" },
      { params: { question: "ai-engineer:sample.competency:mid:1" }, view: "prep-bank" },
      { params: { view: "drills", question: "ai-engineer:sample.competency:mid:1" }, view: "drills" },
      { params: { view: "prep-bank" }, view: "prep-bank" },
      { params: { view: "prep-bank", competency: "sample.competency" }, view: "prep-bank" },
    ];

    for (const testCase of cases) {
      render(
        await DrillsPage({
          searchParams: Promise.resolve({ profile: "ai-engineer", ...testCase.params }),
        }),
      );
      const nav = screen.getByRole("navigation", { name: "Practice type" });
      const active = within(nav)
        .getAllByRole("link")
        .filter((link) => link.getAttribute("aria-current") === "page")
        .map((link) => link.textContent);
      expect(active).toEqual([testCase.view === "drills" ? "Practice drills" : "Prep Bank"]);
      if (testCase.view === "drills") {
        expect(
          screen.getByRole("heading", { level: 2, name: "Drills for AI Engineer" }),
        ).toBeTruthy();
        expect(screen.queryByRole("heading", { level: 2, name: /Interview Prep Bank/ })).toBeNull();
      } else {
        expect(
          screen.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
        ).toBeTruthy();
        expect(screen.queryByRole("heading", { level: 2, name: "Drills for AI Engineer" })).toBeNull();
      }
      cleanup();
    }
  });

  it("uses the first view query value when repeated", async () => {
    mockApi("ai-engineer");
    render(
      await DrillsPage({
        searchParams: Promise.resolve({
          profile: "ai-engineer",
          view: ["prep-bank", "drills"],
        }),
      }),
    );
    expect(
      screen.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeTruthy();
  });
});
