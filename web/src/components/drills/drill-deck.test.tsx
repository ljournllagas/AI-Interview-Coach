// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { interviewDrills } from "@/lib/drills/interview-drills";
import type { PrepBank } from "@/lib/prep-bank/types";

import { DrillDeck } from "./drill-deck";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const progressPath = "/api/v1/interview-drill-progress";

type ProgressRow = {
  profileKey: string;
  drillId: string;
  competencyKey: string;
  rating: string;
  updatedAt: string;
};

let progressRows: ProgressRow[] = [];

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
];

const aiDrills = interviewDrills["ai-engineer"];
const managerDrills = interviewDrills["engineering-manager"];

beforeEach(() => {
  window.localStorage.clear();
  progressRows = [];
  apiFetchMock.mockReset();
  apiFetchMock.mockImplementation(async (path: string, init?: RequestInit) => {
    if (path === progressPath) {
      return progressRows;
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
  window.localStorage.clear();
});

function renderDeck(
  initialProfileKey = "ai-engineer",
  initialDrillId?: string | null,
  initialPrepBank: PrepBank | null = prepBankFor(initialProfileKey),
  initialCompetencyKey: string | null = null,
  initialQuestionId: string | null = null,
) {
  return render(
    <DrillDeck
      profiles={profiles}
      initialProfileKey={initialProfileKey}
      initialPrepBank={initialPrepBank}
      initialDrillId={initialDrillId}
      initialCompetencyKey={initialCompetencyKey}
      initialQuestionId={initialQuestionId}
    />,
  );
}

async function waitForPanelReady() {
  await screen.findByRole("group", { name: "Filter prep questions by status" });
}

async function renderReadyDeck(initialProfileKey = "ai-engineer", initialDrillId?: string | null) {
  const view = renderDeck(initialProfileKey, initialDrillId);
  await screen.findByText(/^\d+ of \d+ drilled$/);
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

function solidButtons() {
  return [...document.querySelectorAll("button")].filter((button) =>
    button.classList.contains("bg-primary"),
  );
}

describe("DrillDeck", () => {
  it("shows every Career Profile, the current deck and a reveal-first practice loop", async () => {
    await renderReadyDeck("ai-engineer");

    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    expect(within(nav).getAllByRole("button")).toHaveLength(8);
    expect(within(nav).getByRole("button", { name: /AI Engineer/ }).getAttribute("aria-pressed")).toBe(
      "true",
    );
    expect(
      within(nav)
        .getByRole("button", { name: /Engineering Manager/ })
        .getAttribute("aria-pressed"),
    ).toBe("false");
    expect(screen.getByText("0 of 3 drilled")).toBeTruthy();
    expect(screen.getByRole("heading", { level: 2, name: "Drills for AI Engineer" })).toBeTruthy();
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
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();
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
    expect(screen.queryByText(aiDrills[1].keyPoints[0])).toBeNull();
    expect(screen.getByRole("button", { name: "Reveal key points" })).toBeTruthy();
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();
  });

  it("restores saved ratings loaded from the server and keeps the rating checked", async () => {
    progressRows = [progressRow("ai-engineer", aiDrills[0].id, "strong")];

    await renderReadyDeck("ai-engineer");

    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();
    expect(screen.getByText("Rated: Strong", { selector: "span" })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    expect((screen.getByRole("radio", { name: "Strong" }) as HTMLInputElement).checked).toBe(true);
    expect(screen.getByRole("region", { name: "Coaching feedback" }).textContent).toContain(
      "spaced review",
    );
  });

  it("replays a drill by hiding the key points without losing the saved rating", async () => {
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Needs more practice" }));
    await waitFor(() =>
      expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain("Saved rating:"),
    );

    fireEvent.click(screen.getByRole("button", { name: "Replay drill" }));

    expect(screen.queryByText(aiDrills[0].keyPoints[0])).toBeNull();
    expect(screen.getByRole("button", { name: "Reveal key points" })).toBeTruthy();
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain("Key points hidden.");
  });

  it("switches profiles, keeps per-profile progress and resets only after confirmation", async () => {
    const { unmount } = await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Solid" }));
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();
    await waitFor(() =>
      expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain("Saved rating: Solid."),
    );

    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    fireEvent.click(within(nav).getByRole("button", { name: /Engineering Manager/ }));

    expect(screen.getByRole("heading", { level: 2, name: "Drills for Engineering Manager" })).toBeTruthy();
    await waitForPanelReady();
    expect(screen.getByText("0 of 4 drilled")).toBeTruthy();
    expect(screen.getByRole("heading", { level: 2, name: managerDrills[0].title })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Strong" }));
    expect(screen.getByText("1 of 4 drilled")).toBeTruthy();
    await waitFor(() =>
      expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain("Saved rating: Strong."),
    );

    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));
    const confirmGroup = screen.getByRole("group", { name: "Confirm reset progress" });
    expect(confirmGroup.textContent).toContain("Reset 1 saved rating for Engineering Manager?");
    fireEvent.click(within(confirmGroup).getByRole("button", { name: "Keep progress" }));
    expect(screen.getByText("1 of 4 drilled")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));
    fireEvent.click(
      within(screen.getByRole("group", { name: "Confirm reset progress" })).getByRole("button", {
        name: "Reset progress",
      }),
    );
    await waitFor(() => expect(screen.getByText("0 of 4 drilled")).toBeTruthy());
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain(
      "Reset 1 saved rating for Engineering Manager.",
    );
    expect(resetCalls().map(([path]) => path)).toContain(
      "/api/v1/interview-drill-progress/engineering-manager",
    );
    expect(progressRows.some((row) => row.profileKey === "engineering-manager")).toBe(false);
    expect(progressRows.some((row) => row.profileKey === "ai-engineer")).toBe(true);

    fireEvent.click(within(nav).getByRole("button", { name: /AI Engineer/ }));
    await waitForPanelReady();
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain("Switched to AI Engineer drills.");
    unmount();
  });

  it("keeps profile and drill buttons at 44px", async () => {
    await renderReadyDeck("engineering-manager");

    expect(screen.getByText("0 of 4 drilled")).toBeTruthy();
    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    for (const button of within(nav).getAllByRole("button")) {
      expect(button.className).toContain("min-h-11");
    }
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
    fireEvent.click(screen.getByRole("button", { name: /AI Engineer/ }));
    await waitFor(() =>
      expect(screen.getByRole("heading", { level: 2, name: aiDrills[0].title })).toBeTruthy(),
    );
  });

  it("renders the prep bank for the active profile and fetches it when switching profiles", async () => {
    await renderReadyDeck("ai-engineer");

    expect(
      screen.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeTruthy();
    expect(screen.getByText("Sample prep question for ai-engineer?")).toBeTruthy();
    expect(prepCalls()).toHaveLength(0);

    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    fireEvent.click(within(nav).getByRole("button", { name: /Data Engineer/ }));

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
    );
    await screen.findByText(/^\d+ of \d+ drilled$/);
    await waitForPanelReady();

    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe(
      "sample.competency",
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
    );
    await screen.findByText(/^\d+ of \d+ drilled$/);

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
    );
    await screen.findByText(/^\d+ of \d+ drilled$/);
    await waitForPanelReady();
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe(
      "other.competency",
    );

    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    fireEvent.click(within(nav).getByRole("button", { name: /Data Engineer/ }));
    expect(
      await screen.findByRole("heading", {
        level: 2,
        name: "Interview Prep Bank for Data Engineer",
      }),
    ).toBeTruthy();
    await waitForPanelReady();
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe("all");

    fireEvent.click(within(nav).getByRole("button", { name: /AI Engineer/ }));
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

  it("shows loading while fetching a profile prep bank, caches it and skips refetching cache hits", async () => {
    const resolveData = deferred<PrepBank>();
    overrideApiFetch((path) => {
      if (path === "/api/v1/interview-prep/data-engineer") return resolveData.promise;
      return undefined;
    });
    await renderReadyDeck("ai-engineer");
    const nav = screen.getByRole("navigation", { name: "Career Profile" });

    fireEvent.click(within(nav).getByRole("button", { name: /Data Engineer/ }));
    expect(await screen.findByText("Loading prep questions...")).toBeTruthy();
    expect(screen.queryByText("Sample prep question for ai-engineer?")).toBeNull();

    await act(async () => {
      resolveData.resolve(prepBankFor("data-engineer"));
    });
    expect(await screen.findByText("Sample prep question for data-engineer?")).toBeTruthy();
    await waitForPanelReady();
    expect(prepCalls()).toHaveLength(1);

    fireEvent.click(within(nav).getByRole("button", { name: /AI Engineer/ }));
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
    await renderReadyDeck("ai-engineer");
    const nav = screen.getByRole("navigation", { name: "Career Profile" });

    fireEvent.click(within(nav).getByRole("button", { name: /Data Engineer/ }));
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
    await renderReadyDeck("ai-engineer");
    const nav = screen.getByRole("navigation", { name: "Career Profile" });

    fireEvent.click(within(nav).getByRole("button", { name: /Data Engineer/ }));
    expect(await screen.findByText("Loading prep questions...")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/interview-prep/data-engineer");
    fireEvent.click(within(nav).getByRole("button", { name: /Security Engineer/ }));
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
    expect(screen.queryByText("0 of 3 drilled")).toBeNull();
    expect(screen.queryByText(/Rated:|Up next|Not started/)).toBeNull();
    expect(screen.queryByRole("button", { name: /Reset progress/ })).toBeNull();
    expect(
      screen.getByRole("heading", { level: 2, name: "Interview Prep Bank for AI Engineer" }),
    ).toBeTruthy();
    expect(screen.getByText("Sample prep question for ai-engineer?")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    expect(screen.getByRole("heading", { level: 3, name: "Key points" })).toBeTruthy();
    const solidRadio = screen.getByRole("radio", { name: "Solid" }) as HTMLInputElement;
    expect(solidRadio.disabled).toBe(true);

    await act(async () => {
      load.resolve([]);
    });
    expect(await screen.findByText("0 of 3 drilled")).toBeTruthy();
    expect(screen.getByText("Up next")).toBeTruthy();
    expect(screen.getAllByText("Not started")).toHaveLength(2);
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

    expect(await screen.findByText("0 of 3 drilled")).toBeTruthy();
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

  it("saves a rating optimistically, disables the drill while saving and announces success", async () => {
    const save = deferred<ProgressRow>();
    overrideApiFetch((path, init) => {
      if (init?.method === "PUT") return save.promise;
      return undefined;
    });
    await renderReadyDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    const ratingGroup = screen.getByRole("group", { name: "How did that answer compare?" });
    const strongRadio = within(ratingGroup).getByRole("radio", { name: "Strong" }) as HTMLInputElement;

    fireEvent.click(strongRadio);

    expect(strongRadio.checked).toBe(true);
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();
    expect(ratingGroup.getAttribute("aria-busy")).toBe("true");
    expect(strongRadio.disabled).toBe(true);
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
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();

    await act(async () => {
      failedSave.reject(new Error("offline"));
    });

    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toBe("Couldn't save your rating. Try again.");
    expect(solidRadio.checked).toBe(false);
    expect(screen.getByText("0 of 3 drilled")).toBeTruthy();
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
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    const ratingGroup = screen.getByRole("group", { name: "How did that answer compare?" });
    const solidRadio = within(ratingGroup).getByRole("radio", { name: "Solid" }) as HTMLInputElement;
    const strongRadio = within(ratingGroup).getByRole("radio", { name: "Strong" }) as HTMLInputElement;
    expect(solidRadio.checked).toBe(true);

    fireEvent.click(strongRadio);
    expect(strongRadio.checked).toBe(true);
    await act(async () => {
      failedSave.reject(new Error("offline"));
    });

    expect((await screen.findByRole("alert")).textContent).toBe(
      "Couldn't save your rating. Try again.",
    );
    expect(solidRadio.checked).toBe(true);
    expect(strongRadio.checked).toBe(false);
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));
    expect(screen.getByRole("group", { name: "Confirm reset progress" })).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
    fireEvent.click(
      within(screen.getByRole("group", { name: "Confirm reset progress" })).getByRole("button", {
        name: "Keep progress",
      }),
    );
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();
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

    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    fireEvent.click(within(nav).getByRole("button", { name: /Engineering Manager/ }));

    expect(await screen.findByText("0 of 4 drilled")).toBeTruthy();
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
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();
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
    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    for (const button of within(nav).getAllByRole("button")) {
      expect((button as HTMLButtonElement).disabled).toBe(true);
    }
    expect((screen.getByRole("radio", { name: "Strong" }) as HTMLInputElement).disabled).toBe(true);

    fireEvent.keyDown(confirmGroup, { key: "Escape" });
    fireEvent.click(within(confirmGroup).getByRole("button", { name: "Keep progress" }));
    fireEvent.click(screen.getByRole("radio", { name: "Strong" }));

    expect(screen.getByRole("group", { name: "Confirm reset progress" })).toBeTruthy();
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).not.toContain("Reset cancelled");
    expect(resetCalls()).toHaveLength(1);
    expect(saveCalls()).toHaveLength(0);
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();

    await act(async () => {
      reset.resolve(undefined);
    });

    await waitFor(() => expect(screen.getByText("0 of 3 drilled")).toBeTruthy());
    expect(screen.queryByRole("group", { name: "Confirm reset progress" })).toBeNull();
    expect(screen.getByRole("heading", { level: 2, name: aiDrills[0].title })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Reveal key points" })).toBeTruthy();
    await waitFor(() =>
      expect(document.activeElement?.textContent).toContain("0 of 3 drilled"),
    );
    expect((document.activeElement as HTMLElement).tabIndex).toBe(-1);
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).toContain(
      "Reset 1 saved rating for AI Engineer.",
    );

    fireEvent.click(within(nav).getByRole("button", { name: /Engineering Manager/ }));
    expect(await screen.findByText("1 of 4 drilled")).toBeTruthy();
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
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();
    expect((within(confirmGroup).getByRole("button", { name: "Keep progress" }) as HTMLButtonElement).disabled).toBe(false);
    expect(confirmButton.disabled).toBe(false);
    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    for (const button of within(nav).getAllByRole("button")) {
      expect((button as HTMLButtonElement).disabled).toBe(false);
    }
    expect((screen.getByRole("radio", { name: "Solid" }) as HTMLInputElement).disabled).toBe(true);
    fireEvent.click(screen.getByRole("radio", { name: "Strong" }));
    expect(saveCalls()).toHaveLength(0);
    await waitFor(() => expect(document.activeElement).toBe(confirmButton));
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).not.toContain("Reset 1 saved rating for AI Engineer.");

    fireEvent.click(confirmButton);
    expect(screen.queryByRole("alert")).toBeNull();
    await waitFor(() => expect(screen.getByText("0 of 3 drilled")).toBeTruthy());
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

    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    fireEvent.click(within(nav).getByRole("button", { name: /Engineering Manager/ }));
    expect(await screen.findByText("0 of 4 drilled")).toBeTruthy();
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
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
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
    expect(saveCalls()).toHaveLength(0);

    await act(async () => {
      reset.reject(new Error("offline"));
    });

    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toBe("Couldn't reset progress. Try again.");
    expect(screen.getByRole("group", { name: "Confirm reset progress" })).toBeTruthy();
    await waitFor(() => expect(document.activeElement).toBe(confirmButton));
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();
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
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();

    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    fireEvent.click(within(nav).getByRole("button", { name: /Engineering Manager/ }));
    expect(await screen.findByText("0 of 4 drilled")).toBeTruthy();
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
    expect(screen.getByText("0 of 4 drilled")).toBeTruthy();
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).not.toContain("Saved rating");

    fireEvent.click(within(nav).getByRole("button", { name: /AI Engineer/ }));
    expect(await screen.findByText("1 of 3 drilled")).toBeTruthy();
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

    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    fireEvent.click(within(nav).getByRole("button", { name: /Engineering Manager/ }));
    expect(await screen.findByText("0 of 4 drilled")).toBeTruthy();

    await act(async () => {
      save.reject(new Error("offline"));
    });

    expect(screen.getByRole("heading", { level: 2, name: "Drills for Engineering Manager" })).toBeTruthy();
    expect(screen.getByText("0 of 4 drilled")).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
    expect(within(screen.getByRole("region", { name: "Career Profile and drill progress" })).getByRole("status").textContent).not.toContain("Couldn't save");

    fireEvent.click(within(nav).getByRole("button", { name: /AI Engineer/ }));
    expect(await screen.findByText("0 of 3 drilled")).toBeTruthy();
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
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();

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

    await waitFor(() => expect(screen.getByText("0 of 3 drilled")).toBeTruthy());
    await waitFor(() =>
      expect(document.activeElement?.textContent).toContain("0 of 3 drilled"),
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
});
