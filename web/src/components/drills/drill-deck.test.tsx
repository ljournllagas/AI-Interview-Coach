// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import { UnsavedChangesGuard } from "@/components/app-shell/unsaved-changes-guard";
import { GlossaryProvider } from "@/components/glossary/glossary-provider";
import { apiFetch } from "@/lib/api/client";
import { getBootstrap, invalidateBootstrap, type AiAccess } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { AnswerCoachEvaluation } from "@/lib/answer-coach/types";
import { learningLevels } from "@/lib/career-profiles/types";
import { levelsForDrill } from "@/lib/drills/drill-levels";
import { interviewDrills } from "@/lib/drills/interview-drills";
import type { PrepBank } from "@/lib/prep-bank/types";

import { DrillDeck } from "./drill-deck";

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
    useRouter: () => ({ push: vi.fn() }),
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

vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  getBootstrap: vi.fn(),
  invalidateBootstrap: vi.fn(),
}));

const originalPushState = window.history.pushState;
const originalReplaceState = window.history.replaceState;

const apiFetchMock = vi.mocked(apiFetch);
const getBootstrapMock = vi.mocked(getBootstrap);
const invalidateBootstrapMock = vi.mocked(invalidateBootstrap);

const progressPath = "/api/v1/interview-drill-progress";
const coachPath = "/api/v1/answer-coach/evaluations";
const coachPostPrefix = "/api/v1/answer-coach/interview-drills/";

type ProgressRow = {
  profileKey: string;
  drillId: string;
  competencyKey: string;
  rating: string;
  updatedAt: string;
};

let progressRows: ProgressRow[] = [];

type DraftRow = { profileKey: string; drillId: string; answerDraft: string; updatedAt: string };

let draftRows: DraftRow[] = [];
const draftsPath = `${progressPath}/drafts`;

function progressRow(
  profileKey: string,
  drillId: string,
  rating: string,
  updatedAt = "2026-12-21T10:00:00.000Z",
): ProgressRow {
  const drill = interviewDrills[profileKey]?.find((entry) => entry.id === drillId);
  return {
    profileKey,
    drillId,
    competencyKey: drill?.competencyKey ?? "sample.competency",
    rating,
    updatedAt,
  };
}

function prepBankFor(profileKey: string): PrepBank {
  return {
    profileKey,
    profileVersion: 1,
    items: [
      {
        id: `${profileKey}:sample:junior:1`,
        competencyKey: "sample.competency",
        competencyDisplayName: "Sample competency",
        level: "junior",
        question: `Sample prep question for ${profileKey}?`,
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
        question: `Sample mid prep question for ${profileKey}?`,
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
        question: `Other competency question for ${profileKey}?`,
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

function deferred<T>() {
  let resolve!: (value: T) => void;
  let reject!: (reason?: unknown) => void;
  const promise = new Promise<T>((res, rej) => {
    resolve = res;
    reject = rej;
  });
  return { promise, resolve, reject };
}

function overrideApiFetch(
  handler: (path: string, init?: RequestInit) => Promise<unknown> | undefined,
) {
  const base = apiFetchMock.getMockImplementation()!;
  apiFetchMock.mockImplementation((path: string, init?: RequestInit) => {
    const result = handler(path, init);
    return result === undefined ? base(path, init) : result;
  });
}

const profiles = [
  { key: "dotnet-backend-engineer", displayName: ".NET Backend Engineer" },
  { key: "ai-engineer", displayName: "AI Engineer" },
  { key: "cloud-solutions-architect", displayName: "Cloud Solutions Architect" },
  { key: "platform-sre-engineer", displayName: "Platform / SRE Engineer" },
  { key: "security-engineer", displayName: "Security Engineer" },
  { key: "data-engineer", displayName: "Data Engineer" },
  { key: "ml-platform-engineer", displayName: "ML Platform Engineer" },
  { key: "engineering-manager", displayName: "Engineering Manager" },
  { key: "forward-deployed-ai-engineer", displayName: "Forward-Deployed AI Engineer" },
  { key: "data-scientist", displayName: "Data Scientist" },
  { key: "full-stack-product-engineer", displayName: "Full-Stack Product Engineer" },
];

const aiDrills = interviewDrills["ai-engineer"];
const managerDrills = interviewDrills["engineering-manager"];

beforeEach(() => {
  window.history.pushState = (data: unknown, unused: string, url?: string | URL | null) => {
    originalPushState.call(window.history, data, unused, url);
    navigationMock.sync();
  };
  window.history.replaceState = (data: unknown, unused: string, url?: string | URL | null) => {
    originalReplaceState.call(window.history, data, unused, url);
    navigationMock.sync();
  };
  window.localStorage.clear();
  window.history.replaceState(null, "", "/drills");
  progressRows = [];
  draftRows = [];
  getBootstrapMock.mockReset();
  invalidateBootstrapMock.mockReset();
  getBootstrapMock.mockResolvedValue({
    aiConsentState: "current",
    aiAccess: activeAiAccess,
  } as never);
  apiFetchMock.mockReset();
  apiFetchMock.mockImplementation(async (path: string, init?: RequestInit) => {
    if (path === coachPath) {
      return [];
    }
    if (path === progressPath) {
      return progressRows;
    }
    if (path === draftsPath) {
      return draftRows;
    }
    if (path.startsWith(`${progressPath}/`) && path.endsWith("/draft") && init?.method === "PUT") {
      const segments = path.split("/");
      segments.pop();
      const drillId = decodeURIComponent(segments.pop() ?? "");
      const profileKey = decodeURIComponent(segments.pop() ?? "");
      const body = JSON.parse(String(init.body ?? "{}")) as { answerDraft?: string };
      const text = (body.answerDraft ?? "").trim();
      draftRows = draftRows.filter(
        (row) => !(row.profileKey === profileKey && row.drillId === drillId),
      );
      if (text.length === 0) {
        return { profileKey, drillId, answerDraft: null, updatedAt: null };
      }
      const saved = { profileKey, drillId, answerDraft: text, updatedAt: "2026-12-24T10:00:00.000Z" };
      draftRows = [...draftRows, saved];
      return saved;
    }
    if (path === "/api/v1/prep-bank-progress") {
      return [];
    }
    if (path.startsWith("/api/v1/prep-bank-progress/")) {
      throw new Error(`unexpected prep bank progress mutation: ${path}`);
    }
    if (path.startsWith(`${progressPath}/`)) {
      if (init?.method === "DELETE") {
        const profileKey = decodeURIComponent(path.split("/").pop() ?? "");
        progressRows = progressRows.filter((row) => row.profileKey !== profileKey);
        return undefined;
      }
      if (init?.method === "PUT") {
        const segments = path.split("/");
        const drillId = decodeURIComponent(segments.pop() ?? "");
        const profileKey = decodeURIComponent(segments.pop() ?? "");
        const body = JSON.parse(String(init.body ?? "{}")) as { rating?: string };
        const saved = progressRow(profileKey, drillId, body.rating ?? "solid");
        progressRows = [
          ...progressRows.filter(
            (row) => !(row.profileKey === profileKey && row.drillId === drillId),
          ),
          saved,
        ];
        return saved;
      }
    }
    if (path.startsWith("/api/v1/interview-prep/")) {
      const profileKey = decodeURIComponent(path.split("/").pop() ?? "");
      if (profileKey === "unknown-profile") {
        throw new Error("not found");
      }
      return prepBankFor(profileKey);
    }
    throw new Error(`unexpected apiFetch: ${path}`);
  });
});

afterEach(() => {
  cleanup();
  window.sessionStorage.clear();
  window.history.pushState = originalPushState;
  window.history.replaceState = originalReplaceState;
  window.localStorage.clear();
  vi.unstubAllGlobals();
});

function mockWideLayout(wide: boolean) {
  vi.stubGlobal("matchMedia", (query: string) => ({
    matches: wide && query.includes("1280px"),
    media: query,
    onchange: null,
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
    addListener: vi.fn(),
    removeListener: vi.fn(),
    dispatchEvent: vi.fn(),
  }));
}

function renderDeck(
  initialProfileKey = "ai-engineer",
  initialDrillId?: string | null,
  initialPrepBank: PrepBank | null = prepBankFor(initialProfileKey),
  initialCompetencyKey: string | null = null,
  initialQuestionId: string | null = null,
  initialView: "drills" | "prep-bank" = "drills",
) {
  return render(
    <DrillDeck
      profiles={profiles}
      initialProfileKey={initialProfileKey}
      initialPrepBank={initialPrepBank}
      initialView={initialView}
      initialDrillId={initialDrillId}
      initialCompetencyKey={initialCompetencyKey}
      initialQuestionId={initialQuestionId}
    />,
  );
}

async function navigateTo(url: string) {
  await act(async () => {
    window.history.pushState(null, "", url);
  });
}

function propsFromLocation(fallbackProfileKey: string) {
  const params = new URLSearchParams(window.location.search);
  const requestedProfile = params.get("profile");
  const initialProfileKey =
    requestedProfile && profiles.some((profile) => profile.key === requestedProfile)
      ? requestedProfile
      : fallbackProfileKey;
  const rawView = params.get("view")?.trim();
  const initialView: "drills" | "prep-bank" =
    rawView === "drills" || rawView === "prep-bank"
      ? rawView
      : params.get("competency")?.trim() || params.get("question")?.trim()
        ? "prep-bank"
        : "drills";
  return {
    initialProfileKey,
    initialPrepBank: prepBankFor(initialProfileKey),
    initialView,
    initialDrillId: params.get("drill")?.trim() || null,
    initialCompetencyKey: params.get("competency")?.trim() || null,
    initialQuestionId: params.get("question")?.trim() || null,
  };
}

/** The Prep Bank's own level filter; the drills view has a level select too. */
function prepLevelSelect() {
  return within(document.getElementById("prep-bank") as HTMLElement).getByLabelText(
    "Level",
  ) as HTMLSelectElement;
}

function chooseProfile(key: string) {
  const picker = screen.getByLabelText("Career Profile") as HTMLSelectElement;
  fireEvent.change(picker, { target: { value: key } });
}

async function waitForPanelReady() {
  await screen.findByRole("combobox", {
    name: "Status",
    hidden: true,
  });
}

/** A rated drill is not the start drill (R34), so a test about one opens it. */
function openListedDrill(index: number) {
  const list = screen.getByRole("complementary", { name: "Drill list" });
  fireEvent.click(within(list).getAllByRole("button")[index]);
}

async function renderReadyDeck(
  initialProfileKey = "ai-engineer",
  initialDrillId?: string | null,
  initialView: "drills" | "prep-bank" = "drills",
) {
  const view = renderDeck(
    initialProfileKey,
    initialDrillId,
    prepBankFor(initialProfileKey),
    null,
    null,
    initialView,
  );
  if (initialView === "drills") {
    await screen.findByText(/^\d+ of \d+ drilled$/);
  }
  await waitForPanelReady();
  return view;
}

function prepCalls() {
  return apiFetchMock.mock.calls.filter(([path]) =>
    String(path).startsWith("/api/v1/interview-prep/"),
  );
}

function saveCalls() {
  return apiFetchMock.mock.calls.filter(([, init]) => init?.method === "PUT");
}

function resetCalls() {
  return apiFetchMock.mock.calls.filter(([, init]) => init?.method === "DELETE");
}

const activeAiAccess: AiAccess = {
  keyState: "active",
  keySource: "personal",
  maskedKey: null,
  tier: "unknown",
  limitedMode: false,
  aiAvailable: true,
};

const missingKeyAccess: AiAccess = {
  keyState: "missing",
  keySource: "none",
  maskedKey: null,
  tier: null,
  limitedMode: true,
  aiAvailable: false,
};

function coachEvaluation(overrides: Partial<AnswerCoachEvaluation> = {}): AnswerCoachEvaluation {
  const drill = aiDrills[0];
  return {
    id: "coach-drill-1",
    source: "interview_drill",
    profileKey: "ai-engineer",
    profileVersion: 2,
    sourceItemId: drill.id,
    competencyKey: drill.competencyKey,
    competencyDisplayName: drill.competencyName,
    question: drill.prompt,
    targetLevel: "ai_assessed",
    judgedLevel: "mid",
    answer: "Saved evaluation answer",
    answerId: "11111111-1111-1111-1111-111111111111",
    evaluatedAt: "2026-12-22T01:00:00.000Z",
    updatedAt: "2026-12-22T01:00:00.000Z",
    feedback: {
      dimensions: [
        {
          key: "technical_accuracy",
          displayName: "Technical Accuracy",
          score: 8,
          assessed: true,
          evidence: "Evidence.",
        },
      ],
      strengths: ["Clear."],
      weaknesses: ["Improve."],
      improvedAnswer: "Better answer.",
    },
    ...overrides,
  };
}

function coachPostCalls() {
  return apiFetchMock.mock.calls.filter(
    ([path, init]) =>
      typeof path === "string" &&
      path.startsWith(coachPostPrefix) &&
      (init as RequestInit | undefined)?.method === "POST",
  );
}

function requestBody(call: unknown[]) {
  return JSON.parse(((call[1] as RequestInit).body as string) ?? "{}") as Record<string, unknown>;
}

function renderDeckWithAccess(aiAccess: AiAccess, initialProfileKey = "ai-engineer") {
  return render(
    <AiAccessProvider initialAiAccess={aiAccess}>
      <DrillDeck
        profiles={profiles}
        initialProfileKey={initialProfileKey}
        initialPrepBank={prepBankFor(initialProfileKey)}
      />
    </AiAccessProvider>,
  );
}

function sessionStorageKeys() {
  return Object.keys(window.sessionStorage).sort();
}

function drillAnswerTextarea() {
  return screen.getByLabelText("Write your answer (optional)") as HTMLTextAreaElement;
}

function drillCoachPanel(helperId: string) {
  const helper = document.getElementById(helperId);
  const panel = helper?.closest('section[aria-label="AI answer coach"]') as HTMLElement | null;
  if (!panel) throw new Error(`AI answer coach panel not found for ${helperId}`);
  return panel;
}

async function waitForCoachReady() {
  await waitFor(() => expect(screen.queryByText("Loading saved AI feedback.")).toBeNull());
}

function solidButtons() {
  return [...document.querySelectorAll("button")].filter(
    (button) => button.classList.contains("bg-primary") && !button.closest("[hidden]"),
  );
}

/** Sends the open report form and returns what was named. */
async function sendReport(button: HTMLElement) {
  fireEvent.click(button);
  fireEvent.click(screen.getByRole("button", { name: "Send report" }));
  await screen.findByText("Report sent.");
  const [, init] = apiFetchMock.mock.calls.find(([path]) => path === "/api/v1/content-reports")!;
  const { contentType, contentId } = JSON.parse(String(init?.body));
  return { contentType, contentId };
}

describe("DrillDeck", () => {
  it("R23 reports the revealed drill by profile and drill id", async () => {
    overrideApiFetch((path) =>
      path === "/api/v1/content-reports" ? Promise.resolve(undefined) : undefined,
    );
    await renderReadyDeck("full-stack-product-engineer");
    fireEvent.click(
      screen.getByRole("button", { name: /Accessible name and keyboard focus for an icon button/ }),
    );
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    const drill = interviewDrills["full-stack-product-engineer"].find((item) =>
      item.title.startsWith("Accessible name and keyboard focus"),
    )!;

    expect(await sendReport(screen.getByRole("button", { name: "Report a problem" }))).toEqual({
      contentType: "interview_drill",
      contentId: `full-stack-product-engineer:${drill.id}`,
    });
  }, 30_000);

  it("shows backtick spans in the prompt and key points as inline code", async () => {
    await renderReadyDeck("full-stack-product-engineer");
    expect(screen.getByText("setTimeout").tagName).toBe("CODE");

    fireEvent.click(
      screen.getByRole("button", { name: /Accessible name and keyboard focus for an icon button/ }),
    );
    expect(screen.queryByRole("button", { name: "Report a problem" })).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    expect(screen.getByRole("button", { name: "Report a problem" })).toBeTruthy();
    const keyPoints = screen.getByRole("region", { name: "Key points" });
    expect(within(keyPoints).getByText("aria-label").tagName).toBe("CODE");
    expect(keyPoints.textContent).not.toContain("`");
  });

  it("shows every Career Profile, the current deck and a reveal-first practice loop", async () => {
    await renderReadyDeck("ai-engineer");

    const picker = screen.getByLabelText("Career Profile") as HTMLSelectElement;
    expect(screen.queryByRole("navigation", { name: "Career Profile" })).toBeNull();
    expect(picker.tagName).toBe("SELECT");
    expect(picker.className).toContain("field-input");
    expect(picker.className).toContain("min-h-11");
    expect([...picker.options].map((option) => [option.value, option.textContent])).toEqual(
      profiles.map((profile) => [profile.key, profile.displayName]),
    );
    expect(picker.value).toBe("ai-engineer");
    expect(screen.getAllByLabelText("Career Profile")).toHaveLength(1);
    expect(screen.getByText(`0 of ${aiDrills.length} drilled`)).toBeTruthy();
    const drillListHeading = screen.getByRole("heading", {
      level: 2,
      name: "Drills for AI Engineer",
    });
    expect(drillListHeading.className).toContain("sr-only");
    expect(screen.getByRole("heading", { level: 2, name: aiDrills[0].title })).toBeTruthy();

    expect(screen.queryByText(aiDrills[0].keyPoints[0])).toBeNull();
    const reveal = screen.getByRole("button", { name: "Reveal key points" });
    expect(reveal.className).toContain("h-11");
    expect(solidButtons()).toHaveLength(1);
    fireEvent.click(reveal);

    expect(screen.getByRole("heading", { level: 3, name: "Key points" })).toBeTruthy();
    expect(screen.getByText(aiDrills[0].keyPoints[0])).toBeTruthy();
    expect(screen.getByRole("heading", { level: 3, name: "Model answer outline" })).toBeTruthy();
    expect(screen.getByRole("region", { name: "Model answer outline" }).textContent).toContain(
      "Summary.",
    );
    expect(screen.getByRole("region", { name: "Sources" }).textContent).toContain(
      aiDrills[0].sources[0].title,
    );
    expect(screen.getByRole("heading", { level: 3, name: "Follow-up probe" })).toBeTruthy();
    expect(screen.getByText(aiDrills[0].followUp!)).toBeTruthy();

    const ratingGroup = screen.getByRole("group", { name: "How did that answer compare?" });
    const solidRadio = within(ratingGroup).getByRole("radio", { name: "Solid" }) as HTMLInputElement;
    expect(solidRadio.checked).toBe(false);
    expect(solidRadio.closest("label")?.className).toContain("min-h-11");
    fireEvent.click(solidRadio);

    expect(solidRadio.checked).toBe(true);
    expect(screen.getByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();
    expect(screen.getByRole("region", { name: "Coaching feedback" }).textContent).toContain(
      "Move to the next drill",
    );
    await waitFor(() =>
      expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain("Saved rating: Solid."),
    );
    expect(solidButtons()).toHaveLength(1);
    expect(solidButtons()[0].textContent).toContain("Next drill");

    fireEvent.click(screen.getByRole("button", { name: /Next drill/ }));
    expect(screen.getByRole("heading", { level: 2, name: aiDrills[1].title })).toBeTruthy();
    await waitFor(() =>
      expect(document.activeElement).toBe(
        screen.getByRole("heading", { level: 2, name: aiDrills[1].title }),
      ),
    );
    expect(screen.queryByText(aiDrills[1].keyPoints[0])).toBeNull();
    expect(screen.getByRole("button", { name: "Reveal key points" })).toBeTruthy();
    expect(screen.getByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();
  });

  it("keeps focus on the drill list button when opening a drill from the desktop list", async () => {
    mockWideLayout(true);
    await renderReadyDeck("ai-engineer");
    expect(screen.queryByText(new RegExp(`Question 1 of ${aiDrills.length}:`))).toBeNull();
    const drillLists = screen.getAllByRole("complementary", { name: "Drill list" });
    expect(drillLists).toHaveLength(1);
    const buttons = within(drillLists[0]).getAllByRole("button");
    buttons[1].focus();
    fireEvent.click(buttons[1]);
    expect(buttons[1].getAttribute("aria-pressed")).toBe("true");
    expect(screen.getByRole("heading", { level: 2, name: aiDrills[1].title })).toBeTruthy();
    expect(document.activeElement).toBe(buttons[1]);
  });

  it("puts the drill list in a closed phone disclosure and focuses the picked drill heading", async () => {
    mockWideLayout(false);
    const scrollIntoView = vi.fn();
    Object.defineProperty(HTMLElement.prototype, "scrollIntoView", {
      configurable: true,
      writable: true,
      value: scrollIntoView,
    });
    await renderReadyDeck("ai-engineer");

    const summary = screen
      .getByText(new RegExp(`^Question 1 of ${aiDrills.length}: ${aiDrills[0].title}$`))
      .closest("summary");
    if (!summary) throw new Error("Missing drill list disclosure summary");
    const disclosure = summary.closest("details");
    expect(disclosure?.open).toBe(false);
    expect(summary.querySelector("svg")).toBeTruthy();
    expect(screen.getAllByRole("complementary", { name: "Drill list" })).toHaveLength(1);

    fireEvent.click(summary);
    expect(disclosure?.open).toBe(true);
    expect(screen.getByText("Choose another question")).toBeTruthy();

    const drillList = screen.getByRole("complementary", { name: "Drill list" });
    const nextButton = within(drillList).getAllByRole("button")[1];
    fireEvent.click(nextButton);
    expect(disclosure?.open).toBe(false);
    expect(summary.textContent).toContain(`Question 2 of ${aiDrills.length}: ${aiDrills[1].title}`);
    const title = screen.getByRole("heading", { level: 2, name: aiDrills[1].title });
    expect(document.activeElement).toBe(title);
    expect(scrollIntoView).toHaveBeenCalledWith({ block: "start" });
  });

  it("shows the stored rating as last time and saves it again when chosen", async () => {
    progressRows = [progressRow("ai-engineer", aiDrills[0].id, "strong")];

    await renderReadyDeck("ai-engineer");
    openListedDrill(0);

    expect(screen.getByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();
    expect(screen.getByText("Rated: Strong", { selector: "span" })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    const strong = screen.getByRole("radio", { name: "Strong" }) as HTMLInputElement;
    expect(strong.checked).toBe(false);
    expect(screen.getByText("Last time: Strong")).toBeTruthy();
    expect(screen.queryByRole("region", { name: "Coaching feedback" })).toBeNull();
    expect(screen.queryByRole("button", { name: /Next/ })).toBeNull();

    fireEvent.click(strong);

    await screen.findByRole("button", { name: "Next drill" });
    expect(saveCalls()).toHaveLength(1);
    expect(strong.checked).toBe(true);
    expect(screen.queryByText("Last time: Strong")).toBeNull();
    expect(screen.getByRole("region", { name: "Coaching feedback" }).textContent).toContain(
      "spaced review",
    );
  });

  it("says when the drill returns and moves on to the next weak drill of the same competency", async () => {
    const [current, ...others] = aiDrills;
    const otherWeak = others.find((drill) => drill.competencyKey !== current.competencyKey)!;
    progressRows = [progressRow("ai-engineer", otherWeak.id, "needs-practice")];
    overrideApiFetch((path, init) =>
      init?.method === "PUT"
        ? Promise.resolve({
            ...progressRow("ai-engineer", current.id, "solid"),
            nextReviewAt: "2099-03-05T00:00:00.000Z",
          })
        : undefined,
    );
    await renderReadyDeck("ai-engineer");
    openListedDrill(0);
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    const solid = screen.getByRole("radio", { name: "Solid" });

    fireEvent.pointerDown(solid);
    fireEvent.click(solid);

    const next = await screen.findByRole("button", { name: "Next weak drill" });
    expect(screen.getByText(/^Saved\./).textContent).toBe(
      "Saved. Back in Today's review on Mar 5, 2099.",
    );
    await waitFor(() => expect(document.activeElement).toBe(next));
    fireEvent.click(next);
    expect(screen.getByRole("heading", { level: 2, name: otherWeak.title })).toBeTruthy();
  });

  it("saves one rating when arrow keys pass over others, once Enter confirms it", async () => {
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    const [first, second, third] = screen.getAllByRole("radio") as HTMLInputElement[];

    fireEvent.keyDown(first, { key: "ArrowDown" });
    fireEvent.click(second);
    fireEvent.keyDown(second, { key: "ArrowDown" });
    fireEvent.click(third);

    expect(third.checked).toBe(true);
    expect(saveCalls()).toHaveLength(0);
    expect(screen.getByText("Press Enter or Space to save this rating.")).toBeTruthy();

    fireEvent.keyDown(third, { key: "Enter" });
    await waitFor(() => expect(saveCalls()).toHaveLength(1));
    expect(third.checked).toBe(true);
    expect(screen.queryByText("Press Enter or Space to save this rating.")).toBeNull();
  });

  it.each([
    ["clicked", (radio: HTMLInputElement) => fireEvent.click(radio)],
    ["confirmed with Space", (radio: HTMLInputElement) => fireEvent.keyDown(radio, { key: " " })],
    ["left with Tab", (radio: HTMLInputElement) => fireEvent.keyDown(radio, { key: "Tab" })],
  ])("saves an arrowed rating once when it is %s", async (_name, confirm) => {
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    const [first, second] = screen.getAllByRole("radio") as HTMLInputElement[];

    fireEvent.keyDown(first, { key: "ArrowDown" });
    fireEvent.click(second);
    confirm(second);

    await waitFor(() => expect(saveCalls()).toHaveLength(1));
    expect(screen.queryByText("Press Enter or Space to save this rating.")).toBeNull();
  });

  it("ignores an arrow pick while a rating is being saved", async () => {
    const save = deferred<never>();
    overrideApiFetch((_path, init) => (init?.method === "PUT" ? save.promise : undefined));
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    const [first, second] = screen.getAllByRole("radio") as HTMLInputElement[];

    fireEvent.click(first);
    fireEvent.keyDown(first, { key: "ArrowDown" });
    fireEvent.click(second);

    expect(first.checked).toBe(true);
    expect(screen.queryByText("Press Enter or Space to save this rating.")).toBeNull();
    expect(saveCalls()).toHaveLength(1);
  });

  it("leaves focus on the radios after a keyboard rating and links a due drill to Today's review", async () => {
    overrideApiFetch((path, init) =>
      init?.method === "PUT"
        ? Promise.resolve({
            ...progressRow("ai-engineer", aiDrills[0].id, "needs-practice"),
            nextReviewAt: "2026-01-01T00:00:00.000Z",
          })
        : undefined,
    );
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    const needsPractice = screen.getByRole("radio", { name: "Needs practice" });
    needsPractice.focus();

    fireEvent.keyDown(needsPractice, { key: " " });
    fireEvent.click(needsPractice);

    const link = await screen.findByRole("link", { name: "Today's review" });
    expect(link.getAttribute("href")).toBe("/review");
    expect(document.activeElement).toBe(needsPractice);
  });

  it("warns before losing a typed draft, but not when switching practice views", async () => {
    render(<UnsavedChangesGuard />);
    await renderReadyDeck("ai-engineer");
    const unload = () => {
      const event = new Event("beforeunload", { cancelable: true });
      window.dispatchEvent(event);
      return event.defaultPrevented;
    };
    expect(unload()).toBe(false);

    fireEvent.change(drillAnswerTextarea(), { target: { value: "Not saved yet" } });
    expect(unload()).toBe(true);
    await act(async () => {
      fireEvent.click(
        within(screen.getByRole("navigation", { name: "Practice type" })).getByRole("link", {
          name: "Prep Bank",
        }),
      );
    });

    expect(screen.queryByRole("dialog")).toBeNull();
    expect(window.location.search).toContain("view=prep-bank");
  });

  it("keeps typed answers in both views across a profile switch and reopens them", async () => {
    render(<UnsavedChangesGuard />);
    await renderReadyDeck("ai-engineer");
    const unload = () => {
      const event = new Event("beforeunload", { cancelable: true });
      window.dispatchEvent(event);
      return event.defaultPrevented;
    };
    // Not the drill or question a fresh visit opens.
    fireEvent.click(
      within(screen.getByRole("complementary", { name: "Drill list", hidden: true })).getAllByRole(
        "button",
        { hidden: true },
      )[1],
    );
    fireEvent.change(drillAnswerTextarea(), { target: { value: "Drill answer" } });

    fireEvent.click(
      within(screen.getByRole("navigation", { name: "Practice type" })).getByRole("link", {
        name: "Prep Bank",
      }),
    );
    const prepList = () => screen.getByRole("complementary", { name: "Prep question list" });
    const prepAnswer = () =>
      screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement;
    fireEvent.click(within(prepList()).getAllByRole("button")[1]);
    fireEvent.change(prepAnswer(), { target: { value: "Prep answer" } });

    chooseProfile("data-engineer");
    await screen.findByText("Sample prep question for data-engineer?");
    await waitForPanelReady();
    expect(prepAnswer().value).toBe("");
    // The other profile's answer still blocks leaving.
    expect(unload()).toBe(true);

    chooseProfile("ai-engineer");
    await waitForPanelReady();
    await waitFor(() => expect(prepAnswer().value).toBe("Prep answer"));
    expect(drillAnswerTextarea().value).toBe("Drill answer");
  });

  it("says the typed answer is not saved after a rating stores only the rating", async () => {
    overrideApiFetch((path, init) =>
      init?.method === "PUT"
        ? Promise.resolve(progressRow("ai-engineer", aiDrills[0].id, "solid"))
        : undefined,
    );
    await renderReadyDeck("ai-engineer");
    fireEvent.change(drillAnswerTextarea(), { target: { value: "Typed, not saved" } });
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Solid" }));

    expect((await screen.findByText(/^Rating saved\./)).textContent).toContain(
      "Changes to your answer aren't saved yet: use Save draft to keep them.",
    );
  });

  it("opens a glossary term in the prompt before reveal", async () => {
    const word = aiDrills[0].prompt.match(/[A-Za-z]{6,}/)![0];
    render(
      <GlossaryProvider
        entries={[
          {
            id: "term-1",
            term: word,
            aliases: [],
            definition: "A looked-up definition.",
            example: null,
            relatedTermIds: [],
            relatedCompetencies: [],
            relatedQuestions: [],
          } as never,
        ]}
      >
        <DrillDeck profiles={profiles} initialProfileKey="ai-engineer" />
      </GlossaryProvider>,
    );

    fireEvent.click(screen.getByRole("button", { name: word }));

    expect(await screen.findByText("A looked-up definition.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Reveal key points" })).toBeTruthy();
  });

  it("replays a drill by hiding the key points without losing the saved rating", async () => {
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Needs practice" }));
    await waitFor(() =>
      expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain("Saved rating:"),
    );

    fireEvent.click(screen.getByRole("button", { name: "Replay drill" }));

    expect(screen.queryByText(aiDrills[0].keyPoints[0])).toBeNull();
    expect(screen.getByRole("button", { name: "Reveal key points" })).toBeTruthy();
    expect(screen.getByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain("Key points hidden.");
  });

  it("switches profiles, keeps per-profile progress and resets only after confirmation", async () => {
    const { unmount } = await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Solid" }));
    expect(screen.getByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();
    await waitFor(() =>
      expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain("Saved rating: Solid."),
    );

    chooseProfile("engineering-manager");

    expect(screen.getByRole("heading", { level: 2, name: "Drills for Engineering Manager" })).toBeTruthy();
    await waitForPanelReady();
    expect(screen.getByText(`0 of ${managerDrills.length} drilled`)).toBeTruthy();
    expect(screen.getByRole("heading", { level: 2, name: managerDrills[0].title })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Strong" }));
    expect(screen.getByText(`1 of ${managerDrills.length} drilled`)).toBeTruthy();
    await waitFor(() =>
      expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain("Saved rating: Strong."),
    );

    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));
    const confirmGroup = screen.getByRole("group", { name: "Confirm reset progress" });
    expect(confirmGroup.textContent).toContain("Reset 1 saved rating for Engineering Manager?");
    fireEvent.click(within(confirmGroup).getByRole("button", { name: "Keep progress" }));
    expect(screen.getByText(`1 of ${managerDrills.length} drilled`)).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));
    fireEvent.click(
      within(screen.getByRole("group", { name: "Confirm reset progress" })).getByRole("button", {
        name: "Reset progress",
      }),
    );
    await waitFor(() => expect(screen.getByText(`0 of ${managerDrills.length} drilled`)).toBeTruthy());
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain(
      "Reset 1 saved rating for Engineering Manager.",
    );
    expect(resetCalls().map(([path]) => path)).toContain(
      "/api/v1/interview-drill-progress/engineering-manager",
    );
    expect(progressRows.some((row) => row.profileKey === "engineering-manager")).toBe(false);
    expect(progressRows.some((row) => row.profileKey === "ai-engineer")).toBe(true);

    chooseProfile("ai-engineer");
    await waitForPanelReady();
    expect(screen.getByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain("Switched to AI Engineer drills.");
    unmount();
  });

  it("keeps profile, select and drill buttons at 44px with one labelled profile select", async () => {
    await renderReadyDeck("engineering-manager");

    expect(screen.getByText(`0 of ${managerDrills.length} drilled`)).toBeTruthy();
    const picker = screen.getByLabelText("Career Profile") as HTMLSelectElement;
    expect(picker.tagName).toBe("SELECT");
    expect(picker.className).toContain("min-h-11");
    const list = within(screen.getByRole("complementary", { name: "Drill list" })).getByRole("list");
    for (const item of within(list).getAllByRole("button")) {
      expect(item.className).toContain("min-h-11");
    }
  });

  it("shows an empty state when a profile has no authored drills", async () => {
    render(
      <DrillDeck
        profiles={[
          { key: "unknown-profile", displayName: "Unknown Profile" },
          { key: "ai-engineer", displayName: "AI Engineer" },
        ]}
        initialProfileKey="unknown-profile"
      />,
    );

    expect(
      screen.getByText(
        "No Interview Drills are published for Unknown Profile yet. Switch to another Career Profile above.",
      ),
    ).toBeTruthy();
    chooseProfile("ai-engineer");
    await waitFor(() =>
      expect(screen.getByRole("heading", { level: 2, name: aiDrills[0].title })).toBeTruthy(),
    );
  });

  it("renders the prep bank for the active profile and fetches it when switching profiles", async () => {
    await renderReadyDeck("ai-engineer", null, "prep-bank");

    expect(
      screen.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeTruthy();
    expect(screen.getByText("Sample prep question for ai-engineer?")).toBeTruthy();
    expect(prepCalls()).toHaveLength(0);

    chooseProfile("data-engineer");

    expect(
      await screen.findByRole("heading", {
        level: 2,
        name: "Interview Prep Bank for Data Engineer",
      }),
    ).toBeTruthy();
    expect(screen.getByText("Sample prep question for data-engineer?")).toBeTruthy();
    await waitForPanelReady();
    expect(prepCalls().map(([path]) => path)).toContain("/api/v1/interview-prep/data-engineer");
  });

  it("applies a prep bank deep link once for the starting profile", async () => {
    renderDeck(
      "ai-engineer",
      null,
      prepBankFor("ai-engineer"),
      "sample.competency",
      "ai-engineer:sample.competency:mid:1",
      "prep-bank",
    );
    await waitForPanelReady();

    expect(prepLevelSelect().value).toBe("all");
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe(
      "sample.competency",
    );
    expect((screen.getByLabelText("Status") as HTMLSelectElement).value).toBe("all");
    expect(screen.getByRole("button", { name: "Bookmarked only" }).getAttribute("aria-pressed")).toBe(
      "false",
    );
    expect(
      screen.getByRole("heading", {
        level: 3,
        name: "Sample mid prep question for ai-engineer?",
      }),
    ).toBeTruthy();
    expect(screen.queryByRole("region", { name: "Model answer" })).toBeNull();
  });

  it("applies a pending prefill when the initial bank is null and arrives from the client", async () => {
    renderDeck(
      "ai-engineer",
      null,
      null,
      "other.competency",
      "ai-engineer:other.competency:senior:1",
      "prep-bank",
    );

    expect(
      await screen.findByRole("heading", {
        level: 3,
        name: "Other competency question for ai-engineer?",
      }),
    ).toBeTruthy();
    await waitForPanelReady();
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe(
      "other.competency",
    );
  });

  it("resets the prep bank deep link after switching profiles and back", async () => {
    renderDeck(
      "ai-engineer",
      null,
      prepBankFor("ai-engineer"),
      "other.competency",
      "ai-engineer:other.competency:senior:1",
      "prep-bank",
    );
    await waitForPanelReady();
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe(
      "other.competency",
    );

    chooseProfile("data-engineer");
    expect(
      await screen.findByRole("heading", {
        level: 2,
        name: "Interview Prep Bank for Data Engineer",
      }),
    ).toBeTruthy();
    await waitForPanelReady();
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe("all");

    chooseProfile("ai-engineer");
    expect(
      await screen.findByRole("heading", {
        level: 2,
        name: "Interview Prep Bank for AI Engineer",
      }),
    ).toBeTruthy();
    await waitForPanelReady();
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe("all");
    expect(
      screen.getByRole("heading", { level: 3, name: "Sample prep question for ai-engineer?" }),
    ).toBeTruthy();
  });

  it("returns the prep level filter to all levels after a profile switch", async () => {
    const withArchitect = prepBankFor("ai-engineer");
    withArchitect.items.push({
      ...withArchitect.items[0],
      id: "ai-engineer:sample.competency:architect:1",
      level: "architect",
      question: "Sample architect prep question?",
    });
    renderDeck("ai-engineer", null, withArchitect, null, null, "prep-bank");
    await waitForPanelReady();
    const level = prepLevelSelect;
    fireEvent.change(level(), { target: { value: "architect" } });
    expect(level().value).toBe("architect");

    chooseProfile("data-engineer");
    await screen.findByRole("heading", {
      level: 2,
      name: "Interview Prep Bank for Data Engineer",
    });
    await waitForPanelReady();
    expect(level().value).toBe("all");
    expect([...level().options].map((option) => option.value)).not.toContain("architect");
  });

  it("shows loading while fetching a profile prep bank, caches it and skips refetching cache hits", async () => {
    const resolveData = deferred<PrepBank>();
    overrideApiFetch((path) => {
      if (path === "/api/v1/interview-prep/data-engineer") return resolveData.promise;
      return undefined;
    });
    await renderReadyDeck("ai-engineer", null, "prep-bank");

    chooseProfile("data-engineer");
    expect(await screen.findByText("Loading prep questions...")).toBeTruthy();
    expect(screen.queryByText("Sample prep question for ai-engineer?")).toBeNull();

    await act(async () => {
      resolveData.resolve(prepBankFor("data-engineer"));
    });
    expect(await screen.findByText("Sample prep question for data-engineer?")).toBeTruthy();
    await waitForPanelReady();
    expect(prepCalls()).toHaveLength(1);

    chooseProfile("ai-engineer");
    expect(
      await screen.findByRole("heading", {
        level: 2,
        name: "Interview Prep Bank for AI Engineer",
      }),
    ).toBeTruthy();
    await waitForPanelReady();
    expect(prepCalls()).toHaveLength(1);
  });

  it("shows an error and recovers when retrying a failed prep bank fetch", async () => {
    let calls = 0;
    overrideApiFetch((path) => {
      if (path === "/api/v1/interview-prep/data-engineer") {
        calls += 1;
        return calls === 1
          ? Promise.reject(new Error("offline"))
          : Promise.resolve(prepBankFor("data-engineer"));
      }
      return undefined;
    });
    await renderReadyDeck("ai-engineer", null, "prep-bank");

    chooseProfile("data-engineer");
    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toBe("Couldn't load the prep bank. Try again.");

    fireEvent.click(screen.getByRole("button", { name: "Retry prep bank" }));
    expect(await screen.findByText("Sample prep question for data-engineer?")).toBeTruthy();
    await waitForPanelReady();
    expect(calls).toBe(2);
  });

  it("ignores a stale prep bank response after switching profiles quickly", async () => {
    const resolveData = deferred<PrepBank>();
    const resolveSecurity = deferred<PrepBank>();
    overrideApiFetch((path) => {
      if (path === "/api/v1/interview-prep/data-engineer") return resolveData.promise;
      if (path === "/api/v1/interview-prep/security-engineer") return resolveSecurity.promise;
      return undefined;
    });
    await renderReadyDeck("ai-engineer", null, "prep-bank");

    chooseProfile("data-engineer");
    expect(await screen.findByText("Loading prep questions...")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/interview-prep/data-engineer");
    chooseProfile("security-engineer");
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/interview-prep/security-engineer");

    await act(async () => {
      resolveSecurity.resolve(prepBankFor("security-engineer"));
    });
    expect(await screen.findByText("Sample prep question for security-engineer?")).toBeTruthy();
    await waitForPanelReady();

    await act(async () => {
      resolveData.resolve(prepBankFor("data-engineer"));
    });
    expect(screen.getByText("Sample prep question for security-engineer?")).toBeTruthy();
    expect(screen.queryByText("Sample prep question for data-engineer?")).toBeNull();
    expect(
      screen.queryByRole("heading", { level: 2, name: "Interview Prep Bank for Data Engineer" }),
    ).toBeNull();
  });

  it("shows loading copy, disabled ratings, omitted list statuses and no reset while progress loads", async () => {
    const load = deferred<ProgressRow[]>();
    overrideApiFetch((path, init) => {
      if (path === progressPath && (init?.method ?? "GET") === "GET") return load.promise;
      return undefined;
    });

    renderDeck("ai-engineer");

    const loadingLine = screen.getByText("Loading saved drill progress.");
    expect(loadingLine.textContent).toBe("Loading saved drill progress.");
    expect(screen.queryByText(`0 of ${aiDrills.length} drilled`)).toBeNull();
    expect(screen.queryByText(/Rated:|Up next|Not started/)).toBeNull();
    expect(screen.queryByRole("button", { name: /Reset progress/ })).toBeNull();
    expect(
      screen.queryByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeNull();
    fireEvent.click(screen.getByRole("link", { name: "Prep Bank" }));
    expect(
      screen.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeTruthy();
    expect(screen.getByText("Sample prep question for ai-engineer?")).toBeTruthy();
    fireEvent.click(screen.getByRole("link", { name: "Practice drills" }));

    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    expect(screen.getByRole("heading", { level: 3, name: "Key points" })).toBeTruthy();
    const solidRadio = screen.getByRole("radio", { name: "Solid" }) as HTMLInputElement;
    expect(solidRadio.disabled).toBe(true);

    await act(async () => {
      load.resolve([]);
    });
    expect(await screen.findByText(`0 of ${aiDrills.length} drilled`)).toBeTruthy();
    expect(screen.getByText("Up next")).toBeTruthy();
    expect(screen.getAllByText("Not started")).toHaveLength(aiDrills.length - 1);
    expect((screen.getByRole("radio", { name: "Solid" }) as HTMLInputElement).disabled).toBe(false);
  });

  it("shows load error copy, keeps ratings disabled and retries the progress request", async () => {
    let fail = true;
    overrideApiFetch((path, init) => {
      if (path === progressPath && (init?.method ?? "GET") === "GET" && fail) {
        fail = false;
        return Promise.reject(new Error("offline"));
      }
      return undefined;
    });

    renderDeck("ai-engineer");

    const errorLine = await screen.findByText("Saved drill progress unavailable.");
    expect(errorLine.textContent).toBe("Saved drill progress unavailable.");
    expect(screen.queryByText(/^\d+ of \d+ drilled$/)).toBeNull();
    expect(screen.queryByText(/Rated:|Up next|Not started/)).toBeNull();
    expect(screen.getByRole("alert").textContent).toBe(
      "Couldn't load saved drill progress. Try again.",
    );
    const retry = screen.getByRole("button", { name: "Retry progress" });
    expect(retry.className).toContain("min-h-11");
    expect(screen.queryByRole("button", { name: /Reset progress/ })).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    expect((screen.getByRole("radio", { name: "Strong" }) as HTMLInputElement).disabled).toBe(true);

    fireEvent.click(retry);

    expect(await screen.findByText(`0 of ${aiDrills.length} drilled`)).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
    expect((screen.getByRole("radio", { name: "Strong" }) as HTMLInputElement).disabled).toBe(false);
  });

  it("ignores a progress response that arrives after unmount", async () => {
    const load = deferred<ProgressRow[]>();
    overrideApiFetch((path, init) => {
      if (path === progressPath && (init?.method ?? "GET") === "GET") return load.promise;
      return undefined;
    });

    const view = renderDeck("ai-engineer");
    await waitFor(() => expect(apiFetchMock.mock.calls.length).toBeGreaterThan(0));
    view.unmount();
    await act(async () => {
      load.resolve([progressRow("ai-engineer", aiDrills[0].id, "solid")]);
    });

    const progressGets = apiFetchMock.mock.calls.filter(([path]) => path === progressPath);
    expect(progressGets).toHaveLength(1);
  });

  it("saves a rating optimistically, marks the drill busy while saving and announces success", async () => {
    const save = deferred<ProgressRow>();
    overrideApiFetch((path, init) => {
      if (init?.method === "PUT") return save.promise;
      return undefined;
    });
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    const ratingGroup = screen.getByRole("group", { name: "How did that answer compare?" });
    const strongRadio = within(ratingGroup).getByRole("radio", { name: "Strong" }) as HTMLInputElement;

    strongRadio.focus();
    fireEvent.click(strongRadio);

    expect(strongRadio.checked).toBe(true);
    expect(screen.getByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();
    expect(ratingGroup.getAttribute("aria-busy")).toBe("true");
    // Browsers move focus to <body> when a focused control becomes disabled, so saving
    // marks the radios aria-disabled and keeps them focusable.
    expect(strongRadio.disabled).toBe(false);
    expect((ratingGroup as HTMLFieldSetElement).disabled).toBe(false);
    expect(strongRadio.getAttribute("aria-disabled")).toBe("true");
    expect(document.activeElement).toBe(strongRadio);
    expect((screen.getByRole("button", { name: /Reset progress/ }) as HTMLButtonElement).disabled).toBe(
      true,
    );
    const putCall = saveCalls()[0];
    expect(putCall?.[0]).toBe(`/api/v1/interview-drill-progress/ai-engineer/${aiDrills[0].id}`);
    expect(putCall?.[1]).toEqual({
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ rating: "strong" }),
    });

    await act(async () => {
      save.resolve({
        profileKey: "ai-engineer",
        drillId: aiDrills[0].id,
        competencyKey: "ai.retrieval-search",
        rating: "strong",
        updatedAt: "2026-12-21T10:00:00.000Z",
      });
    });

    await waitFor(() => expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain("Saved rating: Strong."));
    expect(screen.getByRole("region", { name: "Coaching feedback" }).textContent).toContain(
      "spaced review",
    );
    expect((screen.getByRole("radio", { name: "Strong" }) as HTMLInputElement).disabled).toBe(false);
    expect(screen.getByRole("radio", { name: "Strong" }).getAttribute("aria-disabled")).toBeNull();
    expect(document.activeElement).toBe(screen.getByRole("radio", { name: "Strong" }));
    expect(screen.getByRole("group", { name: "How did that answer compare?" }).getAttribute("aria-busy")).toBeNull();
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("rolls back a failed first rating, shows an alert and clears it on the next attempt", async () => {
    const failedSave = deferred<ProgressRow>();
    let rejectOnce = true;
    overrideApiFetch((path, init) => {
      if (init?.method === "PUT") {
        if (rejectOnce) {
          rejectOnce = false;
          return failedSave.promise;
        }
        return undefined;
      }
      return undefined;
    });
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    const ratingGroup = screen.getByRole("group", { name: "How did that answer compare?" });
    const solidRadio = within(ratingGroup).getByRole("radio", { name: "Solid" }) as HTMLInputElement;
    const strongRadio = within(ratingGroup).getByRole("radio", { name: "Strong" }) as HTMLInputElement;

    fireEvent.click(solidRadio);
    expect(solidRadio.checked).toBe(true);
    expect(screen.getByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();

    await act(async () => {
      failedSave.reject(new Error("offline"));
    });

    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toBe("Couldn't save your rating. Try again.");
    expect(solidRadio.checked).toBe(false);
    expect(screen.getByText(`0 of ${aiDrills.length} drilled`)).toBeTruthy();
    expect(screen.queryByRole("region", { name: "Coaching feedback" })).toBeNull();
    expect(screen.queryByRole("button", { name: /Next drill/ })).toBeNull();
    expect(solidRadio.disabled).toBe(false);

    fireEvent.click(strongRadio);
    expect(screen.queryByRole("alert")).toBeNull();
    await waitFor(() =>
      expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain("Saved rating: Strong."),
    );
  });

  it("restores the previous rating on save failure and clears saveError when reset is opened or cancelled", async () => {
    progressRows = [progressRow("ai-engineer", aiDrills[0].id, "solid")];
    const failedSave = deferred<ProgressRow>();
    overrideApiFetch((path, init) => {
      if (init?.method === "PUT") return failedSave.promise;
      return undefined;
    });
    await renderReadyDeck("ai-engineer");
    openListedDrill(0);
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    const ratingGroup = screen.getByRole("group", { name: "How did that answer compare?" });
    const solidRadio = within(ratingGroup).getByRole("radio", { name: "Solid" }) as HTMLInputElement;
    const strongRadio = within(ratingGroup).getByRole("radio", { name: "Strong" }) as HTMLInputElement;
    expect(solidRadio.checked).toBe(false);
    expect(screen.getByText("Last time: Solid")).toBeTruthy();

    fireEvent.click(strongRadio);
    expect(strongRadio.checked).toBe(true);
    await act(async () => {
      failedSave.reject(new Error("offline"));
    });

    expect((await screen.findByRole("alert")).textContent).toBe(
      "Couldn't save your rating. Try again.",
    );
    expect(screen.getByText("Last time: Solid")).toBeTruthy();
    expect(solidRadio.checked).toBe(false);
    expect(strongRadio.checked).toBe(false);
    expect(screen.queryByText(/^Saved\./)).toBeNull();
    expect(screen.getByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));
    expect(screen.getByRole("group", { name: "Confirm reset progress" })).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
    fireEvent.click(
      within(screen.getByRole("group", { name: "Confirm reset progress" })).getByRole("button", {
        name: "Keep progress",
      }),
    );
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.getByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();
  });

  it("clears saveError when switching profiles", async () => {
    const failedSave = deferred<ProgressRow>();
    overrideApiFetch((path, init) => {
      if (init?.method === "PUT") return failedSave.promise;
      return undefined;
    });
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Solid" }));
    await act(async () => {
      failedSave.reject(new Error("offline"));
    });
    expect(await screen.findByRole("alert")).toBeTruthy();

    chooseProfile("engineering-manager");

    expect(await screen.findByText(`0 of ${managerDrills.length} drilled`)).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("waits for the reset DELETE, ignores cancel while pending and clears only the active profile", async () => {
    progressRows = [
      progressRow("ai-engineer", aiDrills[0].id, "solid"),
      progressRow("engineering-manager", managerDrills[0].id, "strong"),
    ];
    const reset = deferred<undefined>();
    overrideApiFetch((path, init) => {
      if (init?.method === "DELETE") return reset.promise;
      return undefined;
    });
    await renderReadyDeck("ai-engineer");
    expect(screen.getByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));

    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));
    let confirmGroup = screen.getByRole("group", { name: "Confirm reset progress" });
    expect(confirmGroup.textContent).toContain("Reset 1 saved rating for AI Engineer?");
    fireEvent.click(within(confirmGroup).getByRole("button", { name: "Reset progress" }));

    await waitFor(() => expect(resetCalls()).toHaveLength(1));
    expect(resetCalls()[0][0]).toBe("/api/v1/interview-drill-progress/ai-engineer");
    expect(screen.getByRole("group", { name: "Confirm reset progress" })).toBeTruthy();
    confirmGroup = screen.getByRole("group", { name: "Confirm reset progress" });
    expect(
      (within(confirmGroup).getByRole("button", { name: "Keep progress" }) as HTMLButtonElement)
        .disabled,
    ).toBe(true);
    expect(
      (within(confirmGroup).getByRole("button", { name: "Reset progress" }) as HTMLButtonElement)
        .disabled,
    ).toBe(true);
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).disabled).toBe(true);

    fireEvent.keyDown(confirmGroup, { key: "Escape" });
    fireEvent.click(within(confirmGroup).getByRole("button", { name: "Keep progress" }));
    fireEvent.click(screen.getByRole("radio", { name: "Strong" }));

    expect(screen.getByRole("group", { name: "Confirm reset progress" })).toBeTruthy();
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).not.toContain("Reset cancelled");
    expect(resetCalls()).toHaveLength(1);
    expect(saveCalls()).toHaveLength(0);
    expect(screen.getByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();

    await act(async () => {
      reset.resolve(undefined);
    });

    await waitFor(() => expect(screen.getByText(`0 of ${aiDrills.length} drilled`)).toBeTruthy());
    expect(screen.queryByRole("group", { name: "Confirm reset progress" })).toBeNull();
    expect(screen.getByRole("heading", { level: 2, name: aiDrills[0].title })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Reveal key points" })).toBeTruthy();
    await waitFor(() =>
      expect(document.activeElement?.textContent).toContain(`0 of ${aiDrills.length} drilled`),
    );
    expect((document.activeElement as HTMLElement).tabIndex).toBe(-1);
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain(
      "Reset 1 saved rating for AI Engineer.",
    );

    chooseProfile("engineering-manager");
    expect(await screen.findByText(`1 of ${managerDrills.length} drilled`)).toBeTruthy();
  });

  it("keeps rows and confirm open on reset failure, restores focus and clears resetError on retry", async () => {
    progressRows = [progressRow("ai-engineer", aiDrills[0].id, "solid")];
    let attempts = 0;
    overrideApiFetch((path, init) => {
      if (init?.method === "DELETE") {
        attempts += 1;
        return attempts === 1 ? Promise.reject(new Error("offline")) : Promise.resolve(undefined);
      }
      return undefined;
    });
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));
    const confirmGroup = screen.getByRole("group", { name: "Confirm reset progress" });
    const confirmButton = within(confirmGroup).getByRole("button", {
      name: "Reset progress",
    }) as HTMLButtonElement;

    fireEvent.click(confirmButton);

    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toBe("Couldn't reset progress. Try again.");
    expect(screen.getByRole("group", { name: "Confirm reset progress" })).toBeTruthy();
    expect(screen.getByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();
    expect((within(confirmGroup).getByRole("button", { name: "Keep progress" }) as HTMLButtonElement).disabled).toBe(false);
    expect(confirmButton.disabled).toBe(false);
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).disabled).toBe(false);
    expect((screen.getByRole("radio", { name: "Solid" }) as HTMLInputElement).disabled).toBe(true);
    fireEvent.click(screen.getByRole("radio", { name: "Strong" }));
    expect(saveCalls()).toHaveLength(0);
    await waitFor(() => expect(document.activeElement).toBe(confirmButton));
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).not.toContain("Reset 1 saved rating for AI Engineer.");

    fireEvent.click(confirmButton);
    expect(screen.queryByRole("alert")).toBeNull();
    await waitFor(() => expect(screen.getByText(`0 of ${aiDrills.length} drilled`)).toBeTruthy());
    expect(screen.queryByRole("alert")).toBeNull();
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain(
      "Reset 1 saved rating for AI Engineer.",
    );
  });

  it("clears resetError on cancel and profile switch", async () => {
    progressRows = [progressRow("ai-engineer", aiDrills[0].id, "solid")];
    overrideApiFetch((path, init) => {
      if (init?.method === "DELETE") return Promise.reject(new Error("offline"));
      return undefined;
    });
    await renderReadyDeck("ai-engineer");

    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));
    fireEvent.click(
      within(screen.getByRole("group", { name: "Confirm reset progress" })).getByRole("button", {
        name: "Reset progress",
      }),
    );
    expect((await screen.findByRole("alert")).textContent).toBe(
      "Couldn't reset progress. Try again.",
    );

    fireEvent.click(
      within(screen.getByRole("group", { name: "Confirm reset progress" })).getByRole("button", {
        name: "Keep progress",
      }),
    );
    expect(screen.queryByRole("alert")).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));
    fireEvent.click(
      within(screen.getByRole("group", { name: "Confirm reset progress" })).getByRole("button", {
        name: "Reset progress",
      }),
    );
    expect((await screen.findByRole("alert")).textContent).toBe(
      "Couldn't reset progress. Try again.",
    );

    chooseProfile("engineering-manager");
    expect(await screen.findByText(`0 of ${managerDrills.length} drilled`)).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.queryByRole("group", { name: "Confirm reset progress" })).toBeNull();
  });

  it("ignores drill and next-drill clicks while a reset DELETE is pending and keeps failure focus", async () => {
    progressRows = [progressRow("ai-engineer", aiDrills[0].id, "solid")];
    const reset = deferred<undefined>();
    overrideApiFetch((path, init) => {
      if (init?.method === "DELETE") return reset.promise;
      return undefined;
    });
    await renderReadyDeck("ai-engineer");
    openListedDrill(0);
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Solid" }));
    await screen.findByRole("button", { name: /Next drill/ });
    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));
    const confirmGroup = screen.getByRole("group", { name: "Confirm reset progress" });
    const confirmButton = within(confirmGroup).getByRole("button", {
      name: "Reset progress",
    }) as HTMLButtonElement;

    fireEvent.click(confirmButton);
    await waitFor(() => expect(resetCalls()).toHaveLength(1));

    const drillList = screen.getByRole("complementary", { name: "Drill list" });
    fireEvent.click(within(drillList).getAllByRole("button")[1]);
    fireEvent.click(screen.getByRole("button", { name: /Next drill/ }));

    expect(screen.getByRole("group", { name: "Confirm reset progress" })).toBeTruthy();
    expect(screen.getByRole("heading", { level: 2, name: aiDrills[0].title })).toBeTruthy();
    expect(screen.queryByRole("heading", { level: 2, name: aiDrills[1].title })).toBeNull();
    expect(screen.getByRole("heading", { level: 3, name: "Key points" })).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Reveal key points" })).toBeNull();
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).not.toContain("Opened drill:");
    expect(resetCalls()).toHaveLength(1);
    expect(saveCalls()).toHaveLength(1);

    await act(async () => {
      reset.reject(new Error("offline"));
    });

    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toBe("Couldn't reset progress. Try again.");
    expect(screen.getByRole("group", { name: "Confirm reset progress" })).toBeTruthy();
    await waitFor(() => expect(document.activeElement).toBe(confirmButton));
    expect(screen.getByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();
  });

  it("merges a late save success after a profile switch without announcing it", async () => {
    const save = deferred<ProgressRow>();
    overrideApiFetch((path, init) => {
      if (init?.method === "PUT") return save.promise;
      return undefined;
    });
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Strong" }));
    expect(screen.getByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();

    chooseProfile("engineering-manager");
    expect(await screen.findByText(`0 of ${managerDrills.length} drilled`)).toBeTruthy();
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain(
      "Switched to Engineering Manager drills.",
    );

    await act(async () => {
      save.resolve({
        profileKey: "ai-engineer",
        drillId: aiDrills[0].id,
        competencyKey: "ai.retrieval-search",
        rating: "strong",
        updatedAt: "2026-12-21T10:00:00.000Z",
      });
    });

    expect(screen.getByRole("heading", { level: 2, name: "Drills for Engineering Manager" })).toBeTruthy();
    expect(screen.getByText(`0 of ${managerDrills.length} drilled`)).toBeTruthy();
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).not.toContain("Saved rating");

    chooseProfile("ai-engineer");
    expect(await screen.findByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();
    expect(screen.getByText("Rated: Strong", { selector: "span" })).toBeTruthy();
  });

  it("restores state silently when a save fails after a profile switch", async () => {
    const save = deferred<ProgressRow>();
    overrideApiFetch((path, init) => {
      if (init?.method === "PUT") return save.promise;
      return undefined;
    });
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Solid" }));

    chooseProfile("engineering-manager");
    expect(await screen.findByText(`0 of ${managerDrills.length} drilled`)).toBeTruthy();

    await act(async () => {
      save.reject(new Error("offline"));
    });

    expect(screen.getByRole("heading", { level: 2, name: "Drills for Engineering Manager" })).toBeTruthy();
    expect(screen.getByText(`0 of ${managerDrills.length} drilled`)).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).not.toContain("Couldn't save");

    chooseProfile("ai-engineer");
    expect(await screen.findByText(`0 of ${aiDrills.length} drilled`)).toBeTruthy();
    expect(screen.queryByText(/Rated:/)).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    expect((screen.getByRole("radio", { name: "Solid" }) as HTMLInputElement).checked).toBe(false);
  });

  it("moves focus and announces when the reset confirmation opens, cancels, closes with Escape and resets", async () => {
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Solid" }));
    await waitFor(() =>
      expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain("Saved rating: Solid."),
    );

    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));

    const confirmGroup = screen.getByRole("group", { name: "Confirm reset progress" });
    const keepProgress = screen.getByRole("button", { name: "Keep progress" });
    expect(document.activeElement).toBe(keepProgress);
    expect(
      within(confirmGroup)
        .getAllByRole("button")
        .map((button) => button.textContent),
    ).toEqual(["Keep progress", "Reset progress"]);
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain(
      "Reset 1 saved rating for AI Engineer? Choose Keep progress to cancel or Reset progress to confirm.",
    );

    fireEvent.click(keepProgress);

    expect(screen.queryByRole("group", { name: "Confirm reset progress" })).toBeNull();
    expect(document.activeElement).toBe(screen.getByRole("button", { name: /Reset progress/ }));
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain("Reset cancelled. Saved progress kept.");
    expect(screen.getByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));
    fireEvent.keyDown(screen.getByRole("group", { name: "Confirm reset progress" }), {
      key: "Escape",
    });
    expect(screen.queryByRole("group", { name: "Confirm reset progress" })).toBeNull();
    expect(document.activeElement).toBe(screen.getByRole("button", { name: /Reset progress/ }));

    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));
    fireEvent.click(
      within(screen.getByRole("group", { name: "Confirm reset progress" })).getByRole("button", {
        name: "Reset progress",
      }),
    );

    await waitFor(() => expect(screen.getByText(`0 of ${aiDrills.length} drilled`)).toBeTruthy());
    await waitFor(() =>
      expect(document.activeElement?.textContent).toContain(`0 of ${aiDrills.length} drilled`),
    );
    expect((document.activeElement as HTMLElement).tabIndex).toBe(-1);
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain(
      "Reset 1 saved rating for AI Engineer.",
    );
  });

  it("starts on the requested drill for the starting profile", async () => {
    const requested = aiDrills.find((drill) => drill.id === "ai-eval-release-decision")!;

    await renderReadyDeck("ai-engineer", "ai-eval-release-decision");

    expect(screen.getByRole("heading", { level: 2, name: requested.title })).toBeTruthy();
    expect(screen.queryByRole("heading", { level: 2, name: aiDrills[0].title })).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    expect(screen.getByText(requested.keyPoints[0])).toBeTruthy();
  });

  it("falls back to the first drill for an unknown requested drill", async () => {
    await renderReadyDeck("ai-engineer", "unknown-drill");

    expect(screen.getByRole("heading", { level: 2, name: aiDrills[0].title })).toBeTruthy();
  });

  it("orders the prompt, answer draft, reveal, revealed content and rating, then the answer coach and moves focus on reveal and replay", async () => {
    await renderReadyDeck("ai-engineer");
    await waitForCoachReady();
    const drill = aiDrills[0];
    const helperId = `drill-answer-coach-helper-ai-engineer-${drill.id}`;

    const draftSection = screen.getByRole("region", { name: "Answer draft" });
    expect(
      within(draftSection).getByRole("heading", { level: 3, name: "Write your answer (optional)" }),
    ).toBeTruthy();
    const textarea = drillAnswerTextarea();
    expect(textarea.id).toBe(`drill-answer-ai-engineer-${drill.id}`);
    expect(textarea.getAttribute("maxlength")).toBe("2000");
    expect(textarea.className).toContain("field-textarea");
    expect(textarea.className).not.toContain("field-input");
    expect(
      within(draftSection).getByText(
        "Saved to your account so you can compare it with the model answer.",
      ),
    ).toBeTruthy();
    expect(document.getElementById(helperId)?.textContent).toBe(
      "Write your answer to get AI feedback.",
    );
    const panel = drillCoachPanel(helperId);
    const button = within(panel).getByRole("button", {
      name: "Get AI feedback",
    }) as HTMLButtonElement;
    expect(button.getAttribute("aria-describedby")).toBe(helperId);
    expect(button.disabled).toBe(true);
    expect(
      within(panel).getByRole("heading", { level: 4, name: "AI answer coach" }),
    ).toBeTruthy();
    const promptParagraph = screen.getByText(drill.prompt);
    expect(promptParagraph.tagName).toBe("P");
    expect(screen.queryByRole("heading", { name: drill.prompt })).toBeNull();
    const reveal = screen.getByRole("button", { name: "Reveal key points" });
    expect(
      promptParagraph.compareDocumentPosition(draftSection) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      draftSection.compareDocumentPosition(reveal) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      reveal.compareDocumentPosition(panel) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();

    fireEvent.change(textarea, { target: { value: "My drill answer" } });
    expect(textarea.value).toBe("My drill answer");
    expect(document.getElementById(helperId)?.textContent).toBe(
      "Requesting feedback saves your answer and feedback to your account. Your rating stays the same.",
    );
    expect(
      (within(panel).getByRole("button", { name: "Get AI feedback" }) as HTMLButtonElement)
        .disabled,
    ).toBe(false);

    fireEvent.click(reveal);
    expect(screen.getByText(drill.keyPoints[0])).toBeTruthy();
    const keyPointsHeading = screen.getByRole("heading", { level: 3, name: "Key points" });
    expect(keyPointsHeading.getAttribute("tabindex")).toBe("-1");
    expect(document.activeElement).toBe(keyPointsHeading);
    const ratingGroup = screen.getByRole("group", { name: "How did that answer compare?" });
    expect(
      draftSection.compareDocumentPosition(keyPointsHeading) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      keyPointsHeading.compareDocumentPosition(ratingGroup) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      ratingGroup.compareDocumentPosition(panel) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(drillAnswerTextarea().value).toBe("My drill answer");
    expect(drillAnswerTextarea().id).toBe(`drill-answer-ai-engineer-${drill.id}`);
    fireEvent.click(screen.getByRole("button", { name: "Replay drill" }));
    expect(drillAnswerTextarea().value).toBe("My drill answer");
    expect(document.activeElement).toBe(screen.getByRole("button", { name: "Reveal key points" }));
    expect(coachPostCalls()).toHaveLength(0);

    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Solid" }));
    await waitFor(() => expect(saveCalls().length).toBeGreaterThan(0));
    expect(coachPostCalls()).toHaveLength(0);
  });

  it("restores the textarea from a saved evaluation without overwriting typing and keeps drafts per drill", async () => {
    overrideApiFetch((path) => {
      if (path === coachPath) {
        return Promise.resolve([
          coachEvaluation({ sourceItemId: aiDrills[0].id, answer: "Saved evaluation answer" }),
          coachEvaluation({
            sourceItemId: aiDrills[1].id,
            answer: "Second saved answer",
            id: "coach-2",
          }),
          coachEvaluation({ sourceItemId: "stale-drill-id", answer: "Stale answer", id: "stale" }),
        ]);
      }
      return undefined;
    });
    await renderReadyDeck("ai-engineer");
    await waitForCoachReady();

    expect(drillAnswerTextarea().value).toBe("Saved evaluation answer");
    expect(screen.queryByText("Stale answer")).toBeNull();

    fireEvent.change(drillAnswerTextarea(), { target: { value: "Local typing" } });
    const drillList = screen.getByRole("complementary", { name: "Drill list" });
    fireEvent.click(within(drillList).getAllByRole("button")[1]);
    expect(drillAnswerTextarea().value).toBe("Second saved answer");
    fireEvent.click(within(drillList).getAllByRole("button")[0]);
    expect(drillAnswerTextarea().value).toBe("Local typing");

    fireEvent.change(drillAnswerTextarea(), { target: { value: "" } });
    fireEvent.click(within(drillList).getAllByRole("button")[1]);
    expect(drillAnswerTextarea().value).toBe("Second saved answer");
    fireEvent.click(within(drillList).getAllByRole("button")[0]);
    expect(drillAnswerTextarea().value).toBe("");
    expect(screen.getByRole("button", { name: "Get new feedback" })).toBeTruthy();
    expect(coachPostCalls()).toHaveLength(0);
  });

  it("requests feedback with the drill prompt, reuses an answer id after failure and rotates after success or answer change", async () => {
    const drill = aiDrills[0];
    const secondPost = deferred<unknown>();
    let postCount = 0;
    apiFetchMock.mockImplementation(async (path: string, init?: RequestInit) => {
      if (path === coachPath) return [];
      if (path === progressPath) return [];
      if (path === draftsPath) return [];
      if (path === "/api/v1/prep-bank-progress") return [];
      if (path.startsWith("/api/v1/interview-prep/")) {
        return prepBankFor(decodeURIComponent(path.split("/").pop() ?? ""));
      }
      if (path.startsWith(coachPostPrefix) && init?.method === "POST") {
        postCount += 1;
        const posted = JSON.parse(String(init.body)) as {
          answerId: string;
          answer: string;
          question: string;
        };
        if (postCount === 1) {
          throw new ApiError(502, "The AI provider returned an error.", "AI_PROVIDER_ERROR");
        }
        if (postCount === 2) return secondPost.promise;
        if (postCount === 3) {
          throw new ApiError(502, "The AI provider returned an error.", "AI_PROVIDER_ERROR");
        }
        const segments = path.split("/");
        const requestedDrillId = decodeURIComponent(segments[segments.length - 2] ?? "");
        return coachEvaluation({
          sourceItemId: requestedDrillId,
          question: posted.question,
          answer: posted.answer,
          answerId: posted.answerId,
          id: `coach-${postCount}`,
        });
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    await renderReadyDeck("ai-engineer");
    await waitForCoachReady();
    const drillButton = (name = "Get AI feedback", drillId = drill.id) =>
      within(drillCoachPanel(`drill-answer-coach-helper-ai-engineer-${drillId}`)).getByRole(
        "button",
        { name },
      ) as HTMLButtonElement;

    fireEvent.change(drillAnswerTextarea(), { target: { value: "First draft" } });
    fireEvent.click(drillButton());
    expect((await screen.findByRole("alert")).textContent).toBe(
      "The AI provider returned an error.",
    );
    expect(drillAnswerTextarea().value).toBe("First draft");
    expect(saveCalls()).toHaveLength(0);
    const firstCall = coachPostCalls()[0];
    expect(firstCall?.[0]).toBe(
      `/api/v1/answer-coach/interview-drills/ai-engineer/${drill.id}/evaluations`,
    );
    const firstBody = requestBody(firstCall);
    expect(Object.keys(firstBody).sort()).toEqual(["answer", "answerId", "question"]);
    expect(firstBody.answer).toBe("First draft");
    expect(firstBody.question).toBe(drill.prompt);
    const firstAnswerId = String(firstBody.answerId);
    expect(firstAnswerId).toMatch(
      /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/,
    );

    fireEvent.click(drillButton());
    expect(requestBody(coachPostCalls()[1]).answerId).toBe(firstAnswerId);
    const pending = drillButton("Getting feedback…");
    expect(pending.getAttribute("aria-busy")).toBe("true");
    expect((pending as HTMLButtonElement).disabled).toBe(true);
    expect(saveCalls()).toHaveLength(0);

    await act(async () => {
      secondPost.resolve(
        coachEvaluation({
          sourceItemId: drill.id,
          answer: "First draft",
          answerId: firstAnswerId,
        }),
      );
    });
    expect(await screen.findByLabelText("AI answer feedback")).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
    expect(drillButton("Get new feedback")).toBeTruthy();
    expect(
      within(screen.getByRole("region", { name: "Career Profile and drill progress" }))
        .getByRole("status").textContent,
    ).toBe("AI feedback ready.");
    expect(saveCalls()).toHaveLength(0);

    fireEvent.change(drillAnswerTextarea(), { target: { value: "Second draft" } });
    fireEvent.click(drillButton("Get new feedback"));
    expect((await screen.findByRole("alert")).textContent).toBe(
      "The AI provider returned an error.",
    );
    const thirdBody = requestBody(coachPostCalls()[2]);
    const thirdAnswerId = String(thirdBody.answerId);
    expect(thirdAnswerId).not.toBe(firstAnswerId);
    expect(thirdBody.answer).toBe("Second draft");

    fireEvent.click(drillButton("Get new feedback"));
    await waitFor(() => expect(coachPostCalls()).toHaveLength(4));
    expect(requestBody(coachPostCalls()[3]).answerId).toBe(thirdAnswerId);
    await waitFor(() => expect(screen.queryByRole("alert")).toBeNull());
    expect(screen.getByLabelText("AI answer feedback")).toBeTruthy();

    const drillList = screen.getByRole("complementary", { name: "Drill list" });
    fireEvent.click(within(drillList).getAllByRole("button")[1]);
    fireEvent.change(drillAnswerTextarea(), { target: { value: "Second draft" } });
    fireEvent.click(drillButton("Get AI feedback", aiDrills[1].id));
    await waitFor(() => expect(coachPostCalls()).toHaveLength(5));
    const fifthBody = requestBody(coachPostCalls()[4]);
    expect(fifthBody.answerId).not.toBe(thirdAnswerId);
    expect(fifthBody.question).toBe(aiDrills[1].prompt);
    expect(fifthBody.answer).toBe("Second draft");
  });

  it("shows pending state only for the active key and ignores a stale response's announcement", async () => {
    const drill = aiDrills[0];
    const pending = deferred<unknown>();
    let requestedAnswerId = "";
    apiFetchMock.mockImplementation(async (path: string, init?: RequestInit) => {
      if (path === coachPath) return [];
      if (path === progressPath) return [];
      if (path === draftsPath) return [];
      if (path === "/api/v1/prep-bank-progress") return [];
      if (path.startsWith("/api/v1/interview-prep/")) {
        return prepBankFor(decodeURIComponent(path.split("/").pop() ?? ""));
      }
      if (path.startsWith(coachPostPrefix) && init?.method === "POST") {
        requestedAnswerId = (JSON.parse(String(init.body)) as { answerId: string }).answerId;
        return pending.promise;
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    await renderReadyDeck("ai-engineer");
    await waitForCoachReady();
    fireEvent.change(drillAnswerTextarea(), { target: { value: "Draft on first drill" } });
    fireEvent.click(
      within(drillCoachPanel(`drill-answer-coach-helper-ai-engineer-${drill.id}`)).getByRole(
        "button",
        { name: "Get AI feedback" },
      ),
    );
    expect(screen.getByRole("button", { name: "Getting feedback…" })).toBeTruthy();

    chooseProfile("engineering-manager");
    await waitFor(() =>
      expect(
        screen.getByRole("heading", { level: 2, name: /Drills for Engineering Manager/ }),
      ).toBeTruthy(),
    );
    const managerHelperId = `drill-answer-coach-helper-engineering-manager-${managerDrills[0].id}`;
    const managerButton = within(drillCoachPanel(managerHelperId)).getByRole("button", {
      name: "Get AI feedback",
    }) as HTMLButtonElement;
    expect(managerButton.getAttribute("aria-busy")).toBe("false");
    expect(managerButton.disabled).toBe(true);

    await act(async () => {
      pending.resolve(
        coachEvaluation({
          sourceItemId: drill.id,
          answer: "Draft on first drill",
          answerId: requestedAnswerId,
        }),
      );
    });
    expect(
      within(screen.getByRole("region", { name: "Career Profile and drill progress" }))
        .getByRole("status").textContent,
    ).toBe("Switched to Engineering Manager drills.");
    expect(screen.queryByRole("alert")).toBeNull();

    chooseProfile("ai-engineer");
    const firstHelperId = `drill-answer-coach-helper-ai-engineer-${drill.id}`;
    expect(
      await within(drillCoachPanel(firstHelperId)).findByLabelText("AI answer feedback"),
    ).toBeTruthy();
  });

  it("shows scoped failures, preserves state and refreshes AI access on key errors", async () => {
    const drill = aiDrills[0];
    const failures: unknown[] = [
      new ApiError(404, "Career Profile not found.", "CAREER_PROFILE_NOT_FOUND"),
      new ApiError(400, "One or more validation errors occurred.", undefined, {
        drillId: ["Choose an interview drill."],
      }),
      new ApiError(
        502,
        "The AI provider returned output that could not be used.",
        "AI_OUTPUT_INVALID",
      ),
      new Error("offline"),
      new ApiError(
        409,
        "Your Gemini API key was rejected by Google. Replace it in Settings.",
        "GEMINI_KEY_INVALID",
      ),
      new ApiError(403, "AI consent is required.", "CONSENT_REQUIRED"),
    ];
    let failureIndex = 0;
    apiFetchMock.mockImplementation(async (path: string, init?: RequestInit) => {
      if (path === coachPath) return [];
      if (path === progressPath) return [];
      if (path === draftsPath) return [];
      if (path === "/api/v1/prep-bank-progress") return [];
      if (path.startsWith("/api/v1/interview-prep/")) {
        return prepBankFor(decodeURIComponent(path.split("/").pop() ?? ""));
      }
      if (path.startsWith(coachPostPrefix) && init?.method === "POST") {
        const failure = failures[failureIndex] ?? new Error("offline");
        failureIndex += 1;
        throw failure;
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    renderDeckWithAccess(activeAiAccess);
    await screen.findByText(/^\d+ of \d+ drilled$/);
    await waitForPanelReady();
    await waitForCoachReady();
    const helperId = `drill-answer-coach-helper-ai-engineer-${drill.id}`;
    fireEvent.change(drillAnswerTextarea(), { target: { value: "Drill draft" } });
    const expected = [
      "This Interview Drill is no longer available for AI feedback. Your answer draft and rating are unchanged.",
      "This Interview Drill is no longer available for AI feedback. Your answer draft and rating are unchanged.",
      "The AI provider returned output that could not be used.",
      "Couldn't get AI feedback. Try again.",
      "Your Gemini API key was rejected by Google. Replace it in Settings.",
      "AI consent is required.",
    ];
    for (const message of expected) {
      fireEvent.click(
        within(drillCoachPanel(helperId)).getByRole("button", { name: "Get AI feedback" }),
      );
      expect((await screen.findByRole("alert")).textContent).toBe(message);
      expect(drillAnswerTextarea().value).toBe("Drill draft");
      expect(saveCalls()).toHaveLength(0);
    }

    expect(invalidateBootstrapMock).toHaveBeenCalledTimes(2);
    expect(getBootstrapMock).toHaveBeenCalledTimes(2);

    const drillList = screen.getByRole("complementary", { name: "Drill list" });
    fireEvent.click(within(drillList).getAllByRole("button")[1]);
    expect(screen.queryByRole("alert")).toBeNull();
    fireEvent.change(drillAnswerTextarea(), { target: { value: "Second drill draft" } });
    fireEvent.click(
      within(drillCoachPanel(`drill-answer-coach-helper-ai-engineer-${aiDrills[1].id}`))
        .getByRole("button", { name: "Get AI feedback" }),
    );
    expect((await screen.findByRole("alert")).textContent).toBe(
      "Couldn't get AI feedback. Try again.",
    );
    chooseProfile("engineering-manager");
    await waitFor(() =>
      expect(
        screen.getByRole("heading", { level: 2, name: /Drills for Engineering Manager/ }),
      ).toBeTruthy(),
    );
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("preserves newer typing on success and keeps evaluations and local drafts across a profile reset", async () => {
    const drill = aiDrills[0];
    const pending = deferred<unknown>();
    let postedAnswerId = "";
    apiFetchMock.mockImplementation(async (path: string, init?: RequestInit) => {
      if (path === coachPath) return [];
      if (path.startsWith(`${progressPath}/`) && init?.method === "DELETE") return undefined;
      if (path === progressPath) return [progressRow("ai-engineer", drill.id, "solid")];
      if (path === draftsPath) return [];
      if (path === "/api/v1/prep-bank-progress") return [];
      if (path.startsWith(coachPostPrefix) && init?.method === "POST") {
        postedAnswerId = (JSON.parse(String(init.body)) as { answerId: string }).answerId;
        return pending.promise;
      }
      throw new Error(`unexpected apiFetch: ${path}`);
    });
    await renderReadyDeck("ai-engineer");
    openListedDrill(0);
    await waitForCoachReady();
    fireEvent.change(drillAnswerTextarea(), { target: { value: "Submitted answer" } });
    fireEvent.click(
      within(drillCoachPanel(`drill-answer-coach-helper-ai-engineer-${drill.id}`)).getByRole(
        "button",
        { name: "Get AI feedback" },
      ),
    );
    fireEvent.change(drillAnswerTextarea(), { target: { value: "Newer typing" } });

    await act(async () => {
      pending.resolve(
        coachEvaluation({
          sourceItemId: drill.id,
          answer: "Submitted answer",
          answerId: postedAnswerId,
        }),
      );
    });
    expect(drillAnswerTextarea().value).toBe("Newer typing");
    expect(await screen.findByLabelText("AI answer feedback")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Reset progress" }));
    fireEvent.click(
      within(screen.getByRole("group", { name: "Confirm reset progress" })).getByRole("button", {
        name: "Reset progress",
      }),
    );
    await waitFor(() => expect(screen.getByText(`0 of ${aiDrills.length} drilled`)).toBeTruthy());
    expect(drillAnswerTextarea().value).toBe("Newer typing");
    expect(screen.getByLabelText("AI answer feedback")).toBeTruthy();
  });

  it("shows the compact limited-mode notice in the drill answer coach panel without a request button", async () => {
    renderDeckWithAccess(missingKeyAccess);
    await screen.findByText(/^\d+ of \d+ drilled$/);
    await waitForPanelReady();
    await waitForCoachReady();
    const panel = screen.getByRole("region", { name: "AI answer coach" });
    const notice = within(panel).getByRole("status");
    expect(notice.textContent).toContain("AI features need your own Gemini API key.");
    expect(
      within(panel).getByRole("link", { name: "Add Gemini API key" }).getAttribute("href"),
    ).toBe("/settings#gemini-key");
    expect(within(panel).queryByRole("button", { name: "Get AI feedback" })).toBeNull();
    expect(within(panel).queryByText(/Uses your Gemini API key and monthly AI budget/)).toBeNull();
    fireEvent.change(drillAnswerTextarea(), { target: { value: "Draft" } });
    expect(within(panel).queryByRole("button", { name: "Get AI feedback" })).toBeNull();
    expect(coachPostCalls()).toHaveLength(0);
  });

  it("switches practice views with links that keep the selected profile and preserves unsaved drafts in both tools", async () => {
    await renderReadyDeck("ai-engineer");
    const nav = screen.getByRole("navigation", { name: "Practice type" });
    const drillsLink = within(nav).getByRole("link", { name: "Practice drills" });
    const prepLink = within(nav).getByRole("link", { name: "Prep Bank" });
    expect(drillsLink.getAttribute("href")).toBe("/drills?view=drills&profile=ai-engineer");
    expect(prepLink.getAttribute("href")).toBe("/drills?view=prep-bank&profile=ai-engineer");
    expect(drillsLink.getAttribute("aria-current")).toBe("page");
    expect(prepLink.getAttribute("aria-current")).toBeNull();

    const drillDraft = drillAnswerTextarea();
    fireEvent.change(drillDraft, { target: { value: "Drill draft survives" } });
    expect(
      screen.queryByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeNull();

    fireEvent.click(prepLink);
    expect(window.location.pathname + window.location.search).toBe(
      "/drills?view=prep-bank&profile=ai-engineer",
    );
    expect(prepLink.getAttribute("aria-current")).toBe("page");
    expect(drillsLink.getAttribute("aria-current")).toBeNull();
    expect(
      screen.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Reveal key points" })).toBeNull();
    expect(screen.queryByText(`0 of ${aiDrills.length} drilled`)).toBeNull();
    expect(screen.queryByRole("button", { name: /Reset progress/ })).toBeNull();
    const prepDraft = screen.getByLabelText(
      "Write your answer first (optional)",
    ) as HTMLTextAreaElement;
    fireEvent.change(prepDraft, { target: { value: "Prep draft survives" } });

    fireEvent.click(drillsLink);
    expect(window.location.pathname + window.location.search).toBe(
      "/drills?view=drills&profile=ai-engineer",
    );
    expect(drillAnswerTextarea().value).toBe("Drill draft survives");
    expect(screen.queryByRole("heading", { level: 2, name: /Interview Prep Bank/ })).toBeNull();
    expect(screen.getByText(`0 of ${aiDrills.length} drilled`)).toBeTruthy();

    fireEvent.click(prepLink);
    expect(
      (
        screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement
      ).value,
    ).toBe("Prep draft survives");

    chooseProfile("engineering-manager");
    expect(drillsLink.getAttribute("href")).toBe(
      "/drills?view=drills&profile=engineering-manager",
    );
    expect(prepLink.getAttribute("href")).toBe(
      "/drills?view=prep-bank&profile=engineering-manager",
    );

    await act(async () => {
      window.history.replaceState(null, "", "/drills?view=drills&profile=ai-engineer");
    });
    expect(screen.getByRole("button", { name: "Reveal key points" })).toBeTruthy();
  });

  it("opens the Prep Bank for a #prep-bank hash link without a view query", async () => {
    window.history.replaceState(null, "", "/drills#prep-bank");
    renderDeck("ai-engineer");
    expect(
      await screen.findByRole("heading", {
        level: 2,
        name: "Interview Prep Bank for AI Engineer",
      }),
    ).toBeTruthy();
    expect(screen.getByRole("region", { name: "Interview Prep Bank" }).id).toBe("prep-bank");
    expect(screen.queryByText(`0 of ${aiDrills.length} drilled`)).toBeNull();
  });

  it("follows in-app navigation back to /drills and closes Prep Bank with unchanged props", async () => {
    window.history.replaceState(null, "", "/drills?profile=ai-engineer");
    renderDeck("ai-engineer");
    await screen.findByText(/^\d+ of \d+ drilled$/);
    await waitForPanelReady();
    const nav = screen.getByRole("navigation", { name: "Practice type" });
    const drillsLink = within(nav).getByRole("link", { name: "Practice drills" });
    const prepLink = within(nav).getByRole("link", { name: "Prep Bank" });

    fireEvent.click(prepLink);
    expect(
      screen.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeTruthy();
    expect(prepLink.getAttribute("aria-current")).toBe("page");

    await navigateTo("/drills");

    expect(screen.getByRole("button", { name: "Reveal key points" })).toBeTruthy();
    expect(
      screen.queryByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeNull();
    expect(drillsLink.getAttribute("aria-current")).toBe("page");
    expect(window.location.pathname + window.location.search).toBe("/drills");
  });

  it("keeps a Prep Bank draft through a skip-link hash change", async () => {
    window.history.replaceState(
      null,
      "",
      "/drills?view=prep-bank&competency=sample.competency",
    );
    renderDeck(
      "ai-engineer",
      null,
      prepBankFor("ai-engineer"),
      "sample.competency",
      null,
      "prep-bank",
    );
    await waitForPanelReady();
    const draft = screen.getByLabelText(
      "Write your answer first (optional)",
    ) as HTMLTextAreaElement;
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe(
      "sample.competency",
    );
    fireEvent.change(draft, { target: { value: "unsaved prep text" } });

    await act(async () => {
      window.history.replaceState(
        null,
        "",
        "/drills?view=prep-bank&competency=sample.competency#main-content",
      );
      window.dispatchEvent(new Event("popstate"));
      window.dispatchEvent(new Event("hashchange"));
    });

    expect(
      (screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement).value,
    ).toBe("unsaved prep text");
    expect(screen.getByLabelText("Write your answer first (optional)")).toBe(draft);
  });

  it("keeps a chosen profile through a skip-link hash change", async () => {
    window.history.replaceState(null, "", "/drills?view=drills&profile=engineering-manager");
    renderDeck("engineering-manager");
    await screen.findByText(`0 of ${managerDrills.length} drilled`);
    await waitForPanelReady();
    chooseProfile("ai-engineer");
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe(
      "ai-engineer",
    );

    await act(async () => {
      window.history.replaceState(null, "", `/drills${window.location.search}#main-content`);
      window.dispatchEvent(new Event("popstate"));
      window.dispatchEvent(new Event("hashchange"));
    });

    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe(
      "ai-engineer",
    );
    expect(screen.getByRole("heading", { level: 2, name: "Drills for AI Engineer" })).toBeTruthy();
  });

  it("keeps a chosen profile on Back after switching to Prep Bank", async () => {
    window.history.replaceState(null, "", "/drills?view=drills&profile=engineering-manager");
    renderDeck("engineering-manager");
    await screen.findByText(`0 of ${managerDrills.length} drilled`);
    await waitForPanelReady();
    chooseProfile("ai-engineer");
    fireEvent.click(screen.getByRole("link", { name: "Prep Bank" }));
    expect(
      screen.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeTruthy();

    await act(async () => {
      window.history.back();
    });
    await waitFor(() =>
      expect(new URLSearchParams(window.location.search).get("view")).toBe("drills"),
    );
    await act(async () => {
      navigationMock.sync();
    });

    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe(
      "ai-engineer",
    );
    expect(new URLSearchParams(window.location.search).get("profile")).toBe("ai-engineer");
    expect(screen.getByRole("button", { name: "Reveal key points" })).toBeTruthy();
  });

  it("applies a global-search Prep Bank question target on the same profile without new props", async () => {
    window.history.replaceState(null, "", "/drills?view=prep-bank&profile=ai-engineer");
    renderDeck("ai-engineer", null, prepBankFor("ai-engineer"), null, null, "prep-bank");
    await waitForPanelReady();
    expect(
      screen.getByRole("heading", { level: 3, name: "Sample prep question for ai-engineer?" }),
    ).toBeTruthy();
    const draft = () =>
      screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement;
    fireEvent.change(draft(), { target: { value: "First draft" } });

    await navigateTo(
      "/drills?profile=ai-engineer&competency=sample.competency&question=ai-engineer%3Asample.competency%3Amid%3A1#prep-bank",
    );

    expect(
      await screen.findByRole("heading", {
        level: 3,
        name: "Sample mid prep question for ai-engineer?",
      }),
    ).toBeTruthy();
    await waitFor(() => expect(draft().value).toBe(""));
    fireEvent.change(draft(), { target: { value: "Second draft" } });

    await navigateTo("/drills?view=prep-bank&profile=ai-engineer");
    fireEvent.click(
      screen.getByRole("button", { name: /^1\. Sample prep question for ai-engineer/ }),
    );
    expect(
      await screen.findByRole("heading", {
        level: 3,
        name: "Sample prep question for ai-engineer?",
      }),
    ).toBeTruthy();
    expect(draft().value).toBe("First draft");
    fireEvent.click(
      screen.getByRole("button", { name: /^2\. Sample mid prep question for ai-engineer/ }),
    );
    expect(
      await screen.findByRole("heading", {
        level: 3,
        name: "Sample mid prep question for ai-engineer?",
      }),
    ).toBeTruthy();
    expect(draft().value).toBe("Second draft");
  });

  it("reopens the same global-search Prep Bank question after moving to another view", async () => {
    const targetUrl =
      "/drills?profile=ai-engineer&competency=sample.competency&question=ai-engineer%3Asample.competency%3Amid%3A1#prep-bank";
    window.history.replaceState(null, "", "/drills?view=prep-bank&profile=ai-engineer");
    renderDeck("ai-engineer", null, prepBankFor("ai-engineer"), null, null, "prep-bank");
    await waitForPanelReady();

    await navigateTo(targetUrl);
    expect(
      await screen.findByRole("heading", {
        level: 3,
        name: "Sample mid prep question for ai-engineer?",
      }),
    ).toBeTruthy();
    fireEvent.click(
      screen.getByRole("button", { name: /^1\. Sample prep question for ai-engineer/ }),
    );
    expect(
      screen.getByRole("heading", { level: 3, name: "Sample prep question for ai-engineer?" }),
    ).toBeTruthy();

    fireEvent.click(screen.getByRole("link", { name: "Practice drills" }));
    expect(await screen.findByRole("button", { name: "Reveal key points" })).toBeTruthy();
    await navigateTo(targetUrl);

    expect(
      await screen.findByRole("heading", {
        level: 3,
        name: "Sample mid prep question for ai-engineer?",
      }),
    ).toBeTruthy();
  });

  it("keeps a Prep Bank draft when Back restores a deep link", async () => {
    window.history.replaceState(
      null,
      "",
      "/drills?view=prep-bank&profile=ai-engineer&competency=sample.competency",
    );
    renderDeck(
      "ai-engineer",
      null,
      prepBankFor("ai-engineer"),
      "sample.competency",
      null,
      "prep-bank",
    );
    await waitForPanelReady();
    const draft = screen.getByLabelText(
      "Write your answer first (optional)",
    ) as HTMLTextAreaElement;
    expect(draft.id).toBe("prep-bank-draft-ai-engineer:sample:junior:1");
    fireEvent.change(draft, { target: { value: "unsaved B" } });

    fireEvent.click(screen.getByRole("link", { name: "Practice drills" }));
    expect(await screen.findByRole("button", { name: "Reveal key points" })).toBeTruthy();
    await act(async () => {
      window.history.back();
    });
    await waitFor(() =>
      expect(new URLSearchParams(window.location.search).get("view")).toBe("prep-bank"),
    );
    await act(async () => {
      navigationMock.sync();
    });

    expect(
      await screen.findByRole("heading", {
        level: 2,
        name: "Interview Prep Bank for AI Engineer",
      }),
    ).toBeTruthy();
    await waitFor(() =>
      expect(
        (screen.getByLabelText("Write your answer first (optional)") as HTMLTextAreaElement)
          .value,
      ).toBe("unsaved B"),
    );
    expect(screen.getByLabelText("Write your answer first (optional)")).toBe(draft);
  });

  it("applies a global-search Prep Bank question target without new props", async () => {
    window.history.replaceState(
      null,
      "",
      "/drills?view=prep-bank&profile=engineering-manager",
    );
    renderDeck(
      "engineering-manager",
      null,
      prepBankFor("engineering-manager"),
      null,
      null,
      "prep-bank",
    );
    await waitForPanelReady();
    expect(
      screen.getByRole("heading", {
        level: 2,
        name: "Interview Prep Bank for Engineering Manager",
      }),
    ).toBeTruthy();

    await navigateTo(
      "/drills?profile=ai-engineer&competency=sample.competency&question=ai-engineer%3Asample.competency%3Amid%3A1#prep-bank",
    );

    expect(
      await screen.findByRole("heading", {
        level: 2,
        name: "Interview Prep Bank for AI Engineer",
      }),
    ).toBeTruthy();
    expect(
      await screen.findByRole("heading", {
        level: 3,
        name: "Sample mid prep question for ai-engineer?",
      }),
    ).toBeTruthy();
    await waitForPanelReady();
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe(
      "ai-engineer",
    );
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe(
      "sample.competency",
    );
  });

  it("applies a global-search drill target without new props", async () => {
    window.history.replaceState(null, "", "/drills?view=prep-bank&profile=ai-engineer");
    renderDeck("ai-engineer", null, prepBankFor("ai-engineer"), null, null, "prep-bank");
    await waitForPanelReady();
    const requested = aiDrills[2];

    await navigateTo(`/drills?profile=ai-engineer&drill=${encodeURIComponent(requested.id)}`);

    expect(screen.getByRole("heading", { level: 2, name: requested.title })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Reveal key points" })).toBeTruthy();
    expect(
      screen.queryByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeNull();
  });

  it("keeps the chosen profile, first unrated drill and URL through router.refresh with the same parameters", async () => {
    progressRows = [progressRow("ai-engineer", aiDrills[0].id, "solid")];
    window.history.replaceState(null, "", "/drills?view=drills&profile=engineering-manager");
    const view = renderDeck("engineering-manager");
    await screen.findByText(`0 of ${managerDrills.length} drilled`);
    await waitForPanelReady();

    chooseProfile("ai-engineer");

    expect(window.location.search).toBe("?view=drills&profile=ai-engineer");
    expect(await screen.findByText(`1 of ${aiDrills.length} drilled`)).toBeTruthy();
    const firstUnrated = aiDrills[1];
    expect(screen.getByRole("heading", { level: 2, name: firstUnrated.title })).toBeTruthy();
    fireEvent.change(drillAnswerTextarea(), { target: { value: "Keep during refresh" } });

    const refreshed = propsFromLocation("engineering-manager");
    expect(refreshed.initialProfileKey).toBe("ai-engineer");
    view.rerender(
      <DrillDeck
        profiles={[...profiles]}
        initialProfileKey={refreshed.initialProfileKey}
        initialPrepBank={refreshed.initialPrepBank}
        initialView={refreshed.initialView}
        initialDrillId={refreshed.initialDrillId}
        initialCompetencyKey={refreshed.initialCompetencyKey}
        initialQuestionId={refreshed.initialQuestionId}
      />,
    );

    expect(window.location.search).toBe("?view=drills&profile=ai-engineer");
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe(
      "ai-engineer",
    );
    expect(screen.getByRole("heading", { level: 2, name: firstUnrated.title })).toBeTruthy();
    expect(drillAnswerTextarea().value).toBe("Keep during refresh");
  });
  it("shows the profile's code-sample language open and the other in a closed disclosure", async () => {
    await renderReadyDeck("dotnet-backend-engineer", "dotnet-async-threadpool");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    const outline = screen.getByRole("region", { name: "Model answer outline" });
    const disclosures = Array.from(outline.querySelectorAll("details"));
    expect(disclosures.length).toBeGreaterThan(0);
    for (const disclosure of disclosures) {
      expect(disclosure.open).toBe(false);
      expect(disclosure.querySelector("summary")?.textContent).toBe("Python version");
    }
    const csharp = outline.querySelector("[data-code-block='csharp']") as HTMLElement;
    expect(csharp.closest("details")).toBeNull();
  });

  it("turns revealed key points into a checklist that suggests, but never saves, a rating", async () => {
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    const keyPoints = screen.getByRole("region", { name: "Key points" });
    const boxes = within(keyPoints).getAllByRole("checkbox");
    expect(boxes).toHaveLength(aiDrills[0].keyPoints.length);
    const ratingGroup = screen.getByRole("group", { name: "How did that answer compare?" });
    expect(within(ratingGroup).queryByText("Suggested")).toBeNull();

    fireEvent.click(boxes[0]);
    const needsMore = within(ratingGroup).getByRole("radio", { name: "Needs practice" });
    expect(within(keyPoints).getByRole("status").textContent).toContain(
      "Suggested rating: Needs practice.",
    );
    expect(needsMore.getAttribute("aria-describedby")).toContain("-suggested");
    expect(within(ratingGroup).getByText("Suggested")).toBeTruthy();

    for (const box of boxes.slice(1)) fireEvent.click(box);
    expect(within(keyPoints).getByRole("status").textContent).toContain("Suggested rating: Strong.");
    const strong = within(ratingGroup).getByRole("radio", { name: "Strong" }) as HTMLInputElement;
    expect(strong.getAttribute("aria-describedby")).toContain("-suggested");
    expect(strong.checked).toBe(false);
    expect(saveCalls()).toHaveLength(0);

    fireEvent.click(within(ratingGroup).getByRole("radio", { name: "Solid" }));
    await waitFor(() => expect(saveCalls()).toHaveLength(1));
    expect(requestBody(saveCalls()[0])).toEqual({ rating: "solid" });
  });

  it("clears checklist ticks when the drill is replayed", async () => {
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(within(screen.getByRole("region", { name: "Key points" })).getAllByRole("checkbox")[0]);
    fireEvent.click(screen.getByRole("button", { name: /Replay drill/ }));
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    const boxes = within(screen.getByRole("region", { name: "Key points" })).getAllByRole("checkbox");
    expect(boxes.every((box) => !(box as HTMLInputElement).checked)).toBe(true);
  });

  it("ignores another rating while a save is pending", async () => {
    const save = deferred<ProgressRow>();
    overrideApiFetch((path, init) => (init?.method === "PUT" ? save.promise : undefined));
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    const ratingGroup = screen.getByRole("group", { name: "How did that answer compare?" });
    fireEvent.click(within(ratingGroup).getByRole("radio", { name: "Strong" }));
    fireEvent.click(within(ratingGroup).getByRole("radio", { name: "Solid" }));
    expect(saveCalls()).toHaveLength(1);
    expect((within(ratingGroup).getByRole("radio", { name: "Strong" }) as HTMLInputElement).checked).toBe(true);
    await act(async () => {
      save.resolve(progressRow("ai-engineer", aiDrills[0].id, "strong"));
    });
  });

  it("offers a skip link on wide layouts that moves focus to the current drill", async () => {
    mockWideLayout(true);
    await renderReadyDeck("ai-engineer");
    const skip = screen.getByRole("link", { name: "Skip to current drill" });
    const list = screen.getByRole("complementary", { name: "Drill list" });
    expect(skip.compareDocumentPosition(list) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    fireEvent.click(skip);
    expect(document.activeElement).toBe(
      screen.getByRole("heading", { level: 2, name: aiDrills[0].title }),
    );
    expect(window.location.hash).toBe("");
  });

  it("tops the wide drill list column with the level filter and keeps Save draft beside its note", async () => {
    mockWideLayout(true);
    await renderReadyDeck("ai-engineer");
    const level = screen.getByLabelText("Level", { selector: "#drills-level" });
    const list = screen.getByRole("complementary", { name: "Drill list" });
    const card = screen.getByRole("heading", { level: 2, name: aiDrills[0].title });
    // Filter and list share one column, so the drill card starts level with the filter.
    expect(level.parentElement?.parentElement?.parentElement).toBe(list.parentElement);
    expect(level.compareDocumentPosition(list) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(list.parentElement?.contains(card)).toBe(false);
    const draftSection = screen.getByRole("region", { name: "Answer draft" });
    const save = within(draftSection).getByRole("button", { name: "Save draft" });
    expect(save.parentElement).toBe(
      within(draftSection).getByText(
        "Saved to your account so you can compare it with the model answer.",
      ).parentElement,
    );
  });

  it("keeps the level filter above the drill list disclosure below xl", async () => {
    mockWideLayout(false);
    await renderReadyDeck("ai-engineer");
    const level = screen.getByLabelText("Level", { selector: "#drills-level" });
    const disclosure = screen
      .getByRole("complementary", { name: "Drill list", hidden: true })
      .closest("details") as HTMLElement;
    expect(disclosure).toBeTruthy();
    expect(disclosure.contains(level)).toBe(false);
    expect(level.compareDocumentPosition(disclosure) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("omits the skip link when the drill list is a closed phone disclosure", async () => {
    mockWideLayout(false);
    await renderReadyDeck("ai-engineer");
    expect(screen.queryByRole("link", { name: "Skip to current drill" })).toBeNull();
  });

  it("saves a drill draft to the account, keeps focus on Save draft and restores it after a remount", async () => {
    const drill = aiDrills[0];
    const view = render(
      <DrillDeck
        profiles={profiles}
        initialProfileKey="ai-engineer"
        initialPrepBank={prepBankFor("ai-engineer")}
        accountKey="acct1"
      />,
    );
    await screen.findByText(/^\d+ of \d+ drilled$/);
    const draftSection = screen.getByRole("region", { name: "Answer draft" });
    expect(
      within(draftSection).getByText("Saved to your account so you can compare it with the model answer."),
    ).toBeTruthy();
    const save = within(draftSection).getByRole("button", { name: "Save draft" });
    await waitFor(() => expect(save.getAttribute("aria-disabled")).toBe("true"));

    fireEvent.change(drillAnswerTextarea(), { target: { value: "  Block on .Result starves the pool.  " } });
    expect(save.getAttribute("aria-disabled")).not.toBe("true");
    save.focus();
    fireEvent.click(save);

    await waitFor(() => expect(screen.getByRole("status").textContent).toBe("Draft answer saved."));
    const put = apiFetchMock.mock.calls.find(
      ([path, init]) =>
        path === `${progressPath}/ai-engineer/${drill.id}/draft` &&
        (init as RequestInit | undefined)?.method === "PUT",
    );
    expect(JSON.parse(String((put?.[1] as RequestInit).body))).toEqual({
      answerDraft: "  Block on .Result starves the pool.  ",
    });
    expect(save.getAttribute("aria-disabled")).toBe("true");
    expect(document.activeElement).toBe(save);
    expect(sessionStorageKeys()).toEqual([]);
    view.unmount();

    renderDeck("ai-engineer");
    await waitFor(() =>
      expect(drillAnswerTextarea().value).toBe("Block on .Result starves the pool."),
    );
  });

  it("clears the account draft when the box is emptied and saved, without bringing back older text", async () => {
    const drill = aiDrills[0];
    draftRows = [
      { profileKey: "ai-engineer", drillId: drill.id, answerDraft: "Old draft", updatedAt: "2026-12-23T10:00:00.000Z" },
    ];
    renderDeck("ai-engineer");
    await waitFor(() => expect(drillAnswerTextarea().value).toBe("Old draft"));

    fireEvent.change(drillAnswerTextarea(), { target: { value: "" } });
    fireEvent.click(screen.getByRole("button", { name: "Save draft" }));

    await waitFor(() => expect(screen.getByRole("status").textContent).toBe("Draft answer cleared."));
    expect(draftRows).toEqual([]);
    expect(drillAnswerTextarea().value).toBe("");
  });

  it("shows an alert when saving a draft fails and keeps the text", async () => {
    overrideApiFetch((path, init) =>
      path.endsWith("/draft") && init?.method === "PUT"
        ? Promise.reject(new Error("offline"))
        : undefined,
    );
    renderDeck("ai-engineer");
    await screen.findByText(/^\d+ of \d+ drilled$/);
    const save = screen.getByRole("button", { name: "Save draft" });
    await waitFor(() => expect(save.getAttribute("aria-disabled")).toBe("true"));
    fireEvent.change(drillAnswerTextarea(), { target: { value: "Unsaved idea" } });
    fireEvent.click(save);

    expect((await screen.findByRole("alert")).textContent).toBe("Couldn't save your draft. Try again.");
    expect(drillAnswerTextarea().value).toBe("Unsaved idea");
    expect(save.getAttribute("aria-disabled")).not.toBe("true");
  });

  it("offers a retry when saved drafts fail to load and keeps focus in the answer box", async () => {
    let failDrafts = true;
    overrideApiFetch((path) =>
      path === draftsPath && failDrafts ? Promise.reject(new Error("offline")) : undefined,
    );
    renderDeck("ai-engineer");
    expect((await screen.findByRole("alert")).textContent).toBe(
      "Couldn't load your saved drafts. Try again.",
    );
    expect(screen.getByRole("button", { name: "Save draft" }).getAttribute("aria-disabled")).toBe("true");

    failDrafts = false;
    draftRows = [
      { profileKey: "ai-engineer", drillId: aiDrills[0].id, answerDraft: "Recovered", updatedAt: "2026-12-23T10:00:00.000Z" },
    ];
    fireEvent.click(screen.getByRole("button", { name: "Retry drafts" }));
    expect(document.activeElement).toBe(drillAnswerTextarea());
    await waitFor(() => expect(drillAnswerTextarea().value).toBe("Recovered"));
    expect(screen.queryByRole("button", { name: "Retry drafts" })).toBeNull();
  });

  it("moves a draft that an earlier version kept in this tab to the account once", async () => {
    const drill = aiDrills[0];
    window.sessionStorage.setItem(
      `unsaved-draft:drill-answer:acct1:ai-engineer:${drill.id}`,
      JSON.stringify("Draft from the tab"),
    );
    window.sessionStorage.setItem(
      `unsaved-draft:drill-answer:acct2:ai-engineer:${drill.id}`,
      JSON.stringify("Another account's draft"),
    );
    render(
      <DrillDeck
        profiles={profiles}
        initialProfileKey="ai-engineer"
        initialPrepBank={prepBankFor("ai-engineer")}
        accountKey="acct1"
      />,
    );

    await waitFor(() => expect(drillAnswerTextarea().value).toBe("Draft from the tab"));
    expect(draftRows).toEqual([
      expect.objectContaining({ profileKey: "ai-engineer", drillId: drill.id, answerDraft: "Draft from the tab" }),
    ]);
    await waitFor(() => expect(sessionStorageKeys()).toEqual([`unsaved-draft:drill-answer:acct2:ai-engineer:${drill.id}`]));
    expect(screen.getByRole("button", { name: "Save draft" }).getAttribute("aria-disabled")).toBe("true");
  });

  it("keeps the account draft and drops the tab copy when both exist", async () => {
    const drill = aiDrills[0];
    draftRows = [
      { profileKey: "ai-engineer", drillId: drill.id, answerDraft: "Account draft", updatedAt: "2026-12-23T10:00:00.000Z" },
    ];
    window.sessionStorage.setItem(
      `unsaved-draft:drill-answer:acct1:ai-engineer:${drill.id}`,
      JSON.stringify("Tab draft"),
    );
    render(
      <DrillDeck
        profiles={profiles}
        initialProfileKey="ai-engineer"
        initialPrepBank={prepBankFor("ai-engineer")}
        accountKey="acct1"
      />,
    );

    await waitFor(() => expect(drillAnswerTextarea().value).toBe("Account draft"));
    await waitFor(() => expect(sessionStorageKeys()).toEqual([]));
    expect(
      apiFetchMock.mock.calls.some(([path]) => typeof path === "string" && path.endsWith("/draft")),
    ).toBe(false);
  });

  describe("levels", () => {
    const juniorAiDrills = aiDrills.filter((drill) => levelsForDrill(drill.id).includes("junior"));
    const seniorOnlyAiDrill = aiDrills.find(
      (drill) => !levelsForDrill(drill.id).includes("junior"),
    )!;

    function renderLevelDeck(options: {
      defaultLevel?: string | null;
      accountKey?: string | null;
      initialDrillId?: string | null;
    }) {
      return render(
        <DrillDeck
          profiles={profiles}
          initialProfileKey="ai-engineer"
          initialPrepBank={prepBankFor("ai-engineer")}
          initialDrillId={options.initialDrillId ?? null}
          defaultLevel={options.defaultLevel ?? null}
          accountKey={options.accountKey ?? null}
        />,
      );
    }

    function levelsText(drillId: string) {
      return levelsForDrill(drillId)
        .map((level) => learningLevels.find((entry) => entry.value === level)?.label)
        .join(", ");
    }

    function drillLevelSelect() {
      return screen.getByLabelText("Level", { selector: "#drills-level" }) as HTMLSelectElement;
    }

    function listedTitles() {
      const list = screen.getByRole("complementary", { name: "Drill list" });
      return within(list)
        .getAllByRole("button")
        .map((button) => button.textContent ?? "");
    }

    it("opens at the target level with a count line, level labels and Show all levels", async () => {
      renderLevelDeck({ defaultLevel: "junior" });
      await screen.findByText(/^\d+ of \d+ drilled$/);

      expect(juniorAiDrills.length).toBeGreaterThan(0);
      expect(juniorAiDrills.length).toBeLessThan(aiDrills.length);
      expect(drillLevelSelect().value).toBe("junior");
      expect(
        screen.getByText(
          `Showing ${juniorAiDrills.length} of ${aiDrills.length} drills, starting at your target level: Junior.`,
        ),
      ).toBeTruthy();
      const titles = listedTitles();
      expect(titles).toHaveLength(juniorAiDrills.length);
      expect(titles[0]).toContain(`1. ${juniorAiDrills[0].title}`);
      expect(titles[0]).toContain(`Levels: ${levelsText(juniorAiDrills[0].id)}`);
      expect(screen.getByRole("heading", { level: 2, name: juniorAiDrills[0].title })).toBeTruthy();
      // The drilled count still covers every drill for the profile.
      expect(screen.getByText(`0 of ${aiDrills.length} drilled`)).toBeTruthy();

      const showAll = screen.getByRole("button", { name: "Show all levels" });
      fireEvent.click(showAll);
      expect(drillLevelSelect().value).toBe("all");
      expect(listedTitles()).toHaveLength(aiDrills.length);
      expect(screen.getByText(`Showing ${aiDrills.length} of ${aiDrills.length} drills.`)).toBeTruthy();
      expect(screen.queryByRole("button", { name: "Show all levels" })).toBeNull();
      expect(document.activeElement).toBe(drillLevelSelect());
      expect(screen.getByRole("status").textContent).toBe(`Showing all ${aiDrills.length} drills.`);
    });

    it("lists every drill when no default level is set and hides levels with no drills", async () => {
      renderLevelDeck({ defaultLevel: null });
      await screen.findByText(/^\d+ of \d+ drilled$/);
      expect(drillLevelSelect().value).toBe("all");
      expect(listedTitles()).toHaveLength(aiDrills.length);
      expect(screen.queryByRole("button", { name: "Show all levels" })).toBeNull();
      const options = [...drillLevelSelect().options].map((option) => option.textContent);
      expect(options[0]).toBe(`All levels (${aiDrills.length})`);
      expect(options).toContain(`Junior (${juniorAiDrills.length})`);
    });

    it("moves to a drill of the chosen level and remembers the choice for the account in this tab", async () => {
      const view = renderLevelDeck({ defaultLevel: "junior", accountKey: "acct1" });
      await screen.findByText(/^\d+ of \d+ drilled$/);
      const architectDrills = aiDrills.filter((drill) =>
        levelsForDrill(drill.id).includes("architect"),
      );
      fireEvent.change(drillLevelSelect(), { target: { value: "architect" } });
      expect(listedTitles()).toHaveLength(architectDrills.length);
      expect(screen.getByRole("heading", { level: 2, name: architectDrills[0].title })).toBeTruthy();
      expect(
        screen.getByText(
          `Showing ${architectDrills.length} of ${aiDrills.length} drills at Architect level.`,
          { selector: "p:not([role='status'])" },
        ),
      ).toBeTruthy();
      view.unmount();

      renderLevelDeck({ defaultLevel: "junior", accountKey: "acct1" });
      await waitFor(() => expect(drillLevelSelect().value).toBe("architect"));
      cleanup();

      renderLevelDeck({ defaultLevel: "junior", accountKey: "acct2" });
      await screen.findByText(/^\d+ of \d+ drilled$/);
      expect(drillLevelSelect().value).toBe("junior");
    });

    it("opens a deep-linked drill outside the target level with all levels listed", async () => {
      renderLevelDeck({ defaultLevel: "junior", initialDrillId: seniorOnlyAiDrill.id });
      await screen.findByText(/^\d+ of \d+ drilled$/);
      expect(screen.getByRole("heading", { level: 2, name: seniorOnlyAiDrill.title })).toBeTruthy();
      expect(drillLevelSelect().value).toBe("all");
      expect(screen.queryByRole("button", { name: "Show all levels" })).toBeNull();
    });

    it("keeps the target level for a deep-linked drill that suits it", async () => {
      renderLevelDeck({ defaultLevel: "junior", initialDrillId: juniorAiDrills[1].id });
      await screen.findByText(/^\d+ of \d+ drilled$/);
      expect(screen.getByRole("heading", { level: 2, name: juniorAiDrills[1].title })).toBeTruthy();
      expect(drillLevelSelect().value).toBe("junior");
    });

    it("opens a drill from a later link even when it is outside the level shown", async () => {
      window.history.replaceState(null, "", "/drills?view=drills&profile=ai-engineer");
      renderLevelDeck({ defaultLevel: "junior" });
      await screen.findByText(/^\d+ of \d+ drilled$/);
      expect(drillLevelSelect().value).toBe("junior");

      await navigateTo(`/drills?view=drills&profile=ai-engineer&drill=${seniorOnlyAiDrill.id}`);
      expect(screen.getByRole("heading", { level: 2, name: seniorOnlyAiDrill.title })).toBeTruthy();
      expect(drillLevelSelect().value).toBe("all");
    });

    it("says when the target level has no drill for the competency, and filters nothing", async () => {
      const gap = aiDrills.find(
        (drill) =>
          !aiDrills.some(
            (other) =>
              other.competencyKey === drill.competencyKey &&
              levelsForDrill(other.id).includes("architect"),
          ),
      )!;
      renderLevelDeck({ defaultLevel: "architect", initialDrillId: gap.id });
      await screen.findByText(/^\d+ of \d+ drilled$/);

      expect(screen.getByRole("heading", { level: 2, name: gap.title })).toBeTruthy();
      expect(listedTitles()).toHaveLength(aiDrills.length);
      const line = screen.getByText(/^There is no Architect drill for this competency\./);
      for (const level of levelsText(gap.id).split(", ")) expect(line.textContent).toContain(level);
      expect(screen.queryByText(`Levels: ${levelsText(gap.id)}`)).toBeNull();

      cleanup();
      const architect = aiDrills.find((drill) => levelsForDrill(drill.id).includes("architect"))!;
      renderLevelDeck({ defaultLevel: "architect", initialDrillId: architect.id });
      await screen.findByText(/^\d+ of \d+ drilled$/);
      expect(screen.queryByText(/^There is no /)).toBeNull();
    });

    it("links the target-level Prep Bank question beside the notice, only when one exists", async () => {
      const gap = aiDrills.find(
        (drill) =>
          !aiDrills.some(
            (other) =>
              other.competencyKey === drill.competencyKey &&
              levelsForDrill(other.id).includes("architect"),
          ),
      )!;
      const base = prepBankFor("ai-engineer");
      const bank: PrepBank = {
        ...base,
        items: [
          ...base.items,
          {
            ...base.items[0],
            id: "arch-question",
            competencyKey: gap.competencyKey,
            level: "architect",
            question: "Architect sample question?",
          },
        ],
      };
      const deck = (initialPrepBank: PrepBank) =>
        render(
          <DrillDeck
            profiles={profiles}
            initialProfileKey="ai-engineer"
            initialPrepBank={initialPrepBank}
            initialDrillId={gap.id}
            defaultLevel="architect"
          />,
        );

      deck(base);
      await screen.findByText(/^\d+ of \d+ drilled$/);
      expect(screen.queryByRole("link", { name: "Architect question" })).toBeNull();
      cleanup();

      deck(bank);
      await screen.findByText(/^\d+ of \d+ drilled$/);
      await act(async () => {
        fireEvent.click(screen.getByRole("link", { name: "Architect question" }));
      });

      expect(window.location.search).toContain("question=arch-question");
      expect(
        await screen.findByRole("heading", { level: 3, name: "Architect sample question?" }),
      ).toBeTruthy();
      expect(document.activeElement).toBe(
        screen.getByRole("region", { name: "Interview Prep Bank" }),
      );
    });

    it("skips from above the prompt to the answer box", async () => {
      renderLevelDeck({});
      await screen.findByText(/^\d+ of \d+ drilled$/);
      const drills = screen.getByRole("heading", { level: 2, name: aiDrills[0].title });
      fireEvent.click(
        within(drills.closest<HTMLElement>('[data-slot="card"]')!).getByRole("link", {
          name: "Skip to answer",
        }),
      );
      expect(document.activeElement).toBe(screen.getByLabelText("Write your answer (optional)"));
    });

    it("shows the current drill's levels beside its rubric focus", async () => {
      renderLevelDeck({ defaultLevel: null, initialDrillId: seniorOnlyAiDrill.id });
      await screen.findByText(/^\d+ of \d+ drilled$/);
      expect(screen.getByText(`Levels: ${levelsText(seniorOnlyAiDrill.id)}`)).toBeTruthy();
    });
  });
});

describe("DrillDeck drill task order", () => {
  it("puts Reset progress below the answer box and drill task", async () => {
    overrideApiFetch((path) =>
      path === progressPath
        ? Promise.resolve([progressRow("ai-engineer", aiDrills[0].id, "solid")])
        : undefined,
    );
    await renderReadyDeck("ai-engineer");
    const reset = await screen.findByRole("button", { name: "Reset progress" });
    expect(
      screen.getByRole("button", { name: "Reveal key points" }).compareDocumentPosition(reset) &
        Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
  });
});

describe("DrillDeck Next time note", () => {
  it("shows the unticked points with the saved line after Needs practice only", async () => {
    let rating = "needs-practice";
    overrideApiFetch((path, init) =>
      init?.method === "PUT"
        ? Promise.resolve(progressRow("ai-engineer", aiDrills[0].id, rating as "needs-practice"))
        : undefined,
    );
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    const boxes = within(screen.getByRole("region", { name: "Key points" })).getAllByRole("checkbox");
    fireEvent.click(boxes[0]);
    expect(screen.queryByText(/Next time/)).toBeNull();

    fireEvent.click(screen.getByRole("radio", { name: "Needs practice" }));

    const lead = await screen.findByText("Next time, add:");
    const note = lead.parentElement!;
    expect(note.previousElementSibling?.textContent).toMatch(/^Saved\./);
    expect(within(note).getAllByRole("listitem")).toHaveLength(aiDrills[0].keyPoints.length - 1);
    expect(screen.getByText(/^Saved rating: /).textContent).toContain("Next time, add: ");
    // The note replaces the "Next step" card; Replay drill stays.
    expect(screen.queryByRole("region", { name: "Coaching feedback" })).toBeNull();
    expect(screen.getByRole("button", { name: "Replay drill" })).toBeTruthy();

    rating = "solid";
    fireEvent.click(screen.getByRole("radio", { name: "Solid" }));
    await screen.findByText(/^Saved rating: Solid/);
    expect(screen.queryByText("Next time, add:")).toBeNull();
    expect(screen.getByRole("region", { name: "Coaching feedback" })).toBeTruthy();
    expect(screen.getByText(/^Saved rating: Solid/).textContent).not.toContain("Next time");
  });
});

describe("DrillDeck start drill (R34, R36)", () => {
  const heading = (title: string) => screen.queryByRole("heading", { level: 2, name: title });
  const ai = (index: number, rating: string) =>
    progressRow("ai-engineer", aiDrills[index].id, rating);

  function holdProgress() {
    const held = deferred<ProgressRow[]>();
    overrideApiFetch((path) => (path === progressPath ? held.promise : undefined));
    return held;
  }

  it("opens the first weak drill, then the first unrated one", async () => {
    progressRows = [ai(0, "solid"), ai(3, "needs-practice")];
    await renderReadyDeck();
    expect(heading(aiDrills[3].title)).toBeTruthy();
    cleanup();

    progressRows = [ai(0, "solid")];
    await renderReadyDeck();
    expect(heading(aiDrills[1].title)).toBeTruthy();
  });

  it("applies once: a rating does not move the learner", async () => {
    progressRows = [ai(3, "needs-practice")];
    await renderReadyDeck();
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: /Solid/ }));
    await waitFor(() => expect(saveCalls()).toHaveLength(1));
    expect(heading(aiDrills[3].title)).toBeTruthy();
  });

  it("keeps the drill the URL names", async () => {
    progressRows = [ai(3, "needs-practice")];
    await renderReadyDeck("ai-engineer", aiDrills[2].id);
    expect(heading(aiDrills[2].title)).toBeTruthy();
  });

  it("does not move a learner who typed, revealed or picked while ratings load", async () => {
    const acts: [number, () => void][] = [
      [0, () => fireEvent.change(drillAnswerTextarea(), { target: { value: "Mine" } })],
      [0, () => fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }))],
      [1, () => fireEvent.click(screen.getByRole("button", { name: new RegExp(`^2\\. `) }))],
    ];
    for (const [index, engage] of acts) {
      const held = holdProgress();
      renderDeck();
      engage();
      await act(async () => held.resolve([ai(3, "needs-practice")]));
      await screen.findByText(/^\d+ of \d+ drilled$/);
      expect(heading(aiDrills[index].title)).toBeTruthy();
      cleanup();
    }
  });

  it("starts the rule again after a profile change while ratings load", async () => {
    const held = holdProgress();
    renderDeck();
    fireEvent.change(drillAnswerTextarea(), { target: { value: "Mine" } });
    chooseProfile("engineering-manager");
    await act(async () =>
      held.resolve([progressRow("engineering-manager", managerDrills[2].id, "needs-practice")]),
    );
    await waitFor(() => expect(heading(managerDrills[2].title)).toBeTruthy());

    // The unsaved answer wins when the learner comes back.
    chooseProfile("ai-engineer");
    expect(heading(aiDrills[0].title)).toBeTruthy();
    expect(drillAnswerTextarea().value).toBe("Mine");
  });

  it("applies the rule to a profile opened by a link", async () => {
    progressRows = [progressRow("engineering-manager", managerDrills[2].id, "needs-practice")];
    await renderReadyDeck();
    await navigateTo("/drills?profile=engineering-manager");
    expect(heading(managerDrills[2].title)).toBeTruthy();
  });

  it("opens the first drill when ratings fail to load", async () => {
    const held = holdProgress();
    renderDeck();
    await act(async () => held.reject(new Error("offline")));
    expect(heading(aiDrills[0].title)).toBeTruthy();
  });

  it("applies after a level change that hides the open drill, and only then", async () => {
    const at = (level: "junior" | "architect") =>
      aiDrills.filter((drill) => levelsForDrill(drill.id).includes(level));
    const weak = at("architect").filter((drill) => !at("junior").includes(drill)).at(-1)!;
    const open = at("junior").find((drill) => !at("architect").includes(drill))!;
    progressRows = [
      progressRow("ai-engineer", weak.id, "needs-practice"),
    ];
    await renderReadyDeck("ai-engineer", open.id);
    const level = screen.getByLabelText("Level", { selector: "#drills-level" });
    fireEvent.change(level, { target: { value: "junior" } });
    expect(heading(open.title)).toBeTruthy();
    fireEvent.change(level, { target: { value: "architect" } });
    expect(heading(weak.title)).toBeTruthy();
  });
});
