// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { takeArrival } from "@/lib/arrival";
import { BANNED_WORDS } from "@/lib/certificates/texts";
import type { CertificateListView, CertificateView, CodingTrackView } from "@/lib/certificates/types";
import type { KnowledgeCheckStatusView } from "@/lib/knowledge-check/types";

import CertificatesPage from "./page";

const push = vi.fn();
vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/certificates" }),
}));
vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  useRouter: () => ({ push, refresh: vi.fn() }),
}));
vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const serverMock = vi.mocked(serverApiJson);
const apiFetchMock = vi.mocked(apiFetch);

const profiles = [
  { key: "data-engineer", displayName: "Data Engineer", description: "", currentVersion: 1 },
  { key: "engineering-manager", displayName: "Engineering Manager", description: "", currentVersion: 1 },
];

function track(overrides: Partial<CodingTrackView> = {}): CodingTrackView {
  return {
    careerProfileKey: "data-engineer",
    trackName: "Data Engineer",
    state: "none",
    total: 8,
    passedKeys: [],
    ownPassed: 0,
    ownNeeded: 6,
    openedBeforePass: [],
    nextChallengeKey: "first-challenge",
    ...overrides,
  };
}

const certificate: CertificateView = {
  id: "c1",
  kind: "coding_track",
  careerProfileKey: "data-engineer",
  holderName: "Ada",
  code: "ABCD-EFGH-JKLM-NPQR",
  issuedAt: "2026-12-30T20:00:00Z",
  facts: {
    trackName: "Data Engineer",
    languages: ["python"],
    total: 8,
    ownPassed: 7,
    firstPassAt: "2026-12-01T00:00:00Z",
    lastPassAt: "2026-12-30T00:00:00Z",
  },
};

function list(overrides: Partial<CertificateListView> = {}): CertificateListView {
  return { enabled: true, certificates: [], track: track(), closedByDataDeletion: [], ...overrides };
}

const check: KnowledgeCheckStatusView = {
  offered: true,
  state: "not_started",
  openAttempt: null,
  lastAttempt: null,
  nextAttemptAt: null,
};

/** A value of null makes that request fail. */
function serve(
  certificates: CertificateListView | null,
  status: KnowledgeCheckStatusView | null = check,
  primary = "data-engineer",
  active = profiles,
) {
  serverMock.mockImplementation(async (path: string) => {
    if (path === "/api/v1/career-profiles") return active as never;
    if (path === "/api/v1/bootstrap") {
      return { primaryCareerProfileKey: primary, selectedCareerProfileKeys: [] } as never;
    }
    const value = path.startsWith("/api/v1/certificates") ? certificates : status;
    if (value === null) throw new ApiError(500, "Boom");
    return value as never;
  });
}

const show = async (profile?: string) =>
  render(await CertificatesPage({ searchParams: Promise.resolve({ profile }) }));

const text = () => document.body.textContent ?? "";
const requested = () => serverMock.mock.calls.map(([path]) => path);
const heading = (name: string) => screen.queryByRole("heading", { name });

beforeEach(() => {
  serverMock.mockReset();
  apiFetchMock.mockReset();
  push.mockReset();
});

afterEach(cleanup);

describe("Certificates page", () => {
  it("shows the list, the profile choice and both parts of the primary profile", async () => {
    serve(list({ certificates: [certificate] }));
    await show();

    expect(heading("Certificates")).toBeTruthy();
    expect(text()).toContain("Your certificates of practice and the ways to earn them.");
    expect(screen.getAllByRole("heading", { level: 2 }).map((item) => item.textContent)).toEqual([
      "Your certificates",
      "Coding Lab",
      "Knowledge Check",
    ]);
    // 20:00 UTC on 30 December is 31 December in Manila.
    expect(text()).toContain("Certificate of practice, Data Engineer track, Dec 31, 2026");
    expect(screen.getByRole("link", { name: "Open" }).getAttribute("href")).toBe("/certificates/c1");
    expect(requested()).toContain("/api/v1/certificates?careerProfileKey=data-engineer");
    expect(requested()).toContain("/api/v1/knowledge-checks/data-engineer");
  });

  it("selects the profile of the address and links the others", async () => {
    serve(list(), check, "engineering-manager");
    await show("data-engineer");

    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    const current = within(nav).getByRole("link", { name: "Data Engineer" });
    expect(current.getAttribute("aria-current")).toBe("page");
    expect(
      within(nav).getByRole("link", { name: "Engineering Manager" }).getAttribute("href"),
    ).toBe("/certificates?profile=engineering-manager");
    expect(requested()).toContain("/api/v1/knowledge-checks/data-engineer");
  });

  it("shows no Coding Lab part for a profile with no coding track", async () => {
    serve(list({ track: null, certificates: [certificate] }), check, "engineering-manager");
    await show();

    expect(heading("Coding Lab")).toBeNull();
    expect(heading("Knowledge Check")).toBeTruthy();
    expect(text()).not.toContain("no coding track");
    expect(text()).not.toContain("No certificate is offered right now.");
  });

  it("keeps the list when Coding Lab certificates are off", async () => {
    serve(list({ enabled: false, track: null, certificates: [certificate] }));
    await show();

    expect(screen.getByRole("link", { name: "Open" })).toBeTruthy();
    expect(heading("Coding Lab")).toBeNull();
  });

  it("says that nothing is offered", async () => {
    serve(list({ enabled: false, track: null }), { ...check, offered: false });
    await show();

    expect(text()).toContain("No certificate is offered right now.");
    expect(heading("Your certificates")).toBeNull();
    expect(heading("Knowledge Check")).toBeNull();
  });

  it("keeps the Knowledge Check part when the certificates request fails", async () => {
    serve(null);
    await show();

    expect(text()).toContain("Your certificates and the Coding Lab part did not load.");
    expect(screen.getByRole("button", { name: "Try again" })).toBeTruthy();
    expect(heading("Knowledge Check")).toBeTruthy();
    expect(text()).not.toContain("No certificate is offered right now.");
  });

  it("keeps the other parts when the Knowledge Check request fails", async () => {
    // null is a request that fails: a default value would replace undefined.
    serve(list({ certificates: [certificate] }), null);
    await show();

    expect(text()).toContain("The Knowledge Check part did not load.");
    expect(heading("Your certificates")).toBeTruthy();
    expect(heading("Coding Lab")).toBeTruthy();
    expect(text()).not.toContain("No certificate is offered right now.");
  });

  it("shows only the list when no Career Profile is active", async () => {
    serve(list({ track: null, certificates: [certificate] }), check, "data-engineer", []);
    await show();

    expect(heading("Your certificates")).toBeTruthy();
    expect(heading("Knowledge Check")).toBeNull();
    expect(screen.queryByRole("navigation", { name: "Career Profile" })).toBeNull();
    expect(requested()).toEqual(["/api/v1/career-profiles", "/api/v1/certificates"]);
  });

  it("sends a signed-out visitor to sign in", async () => {
    serverMock.mockRejectedValue(new UnauthorizedError());

    await expect(show()).rejects.toThrow("redirect:/signin?returnUrl=%2Fcertificates");
  });

  it("shows the connecting state while the API starts", async () => {
    serverMock.mockRejectedValue(new NotReadyError());
    const { container } = await show();

    expect(container.textContent).not.toContain("Your certificates of practice");
  });

  it("uses no banned word", async () => {
    serve(list({ certificates: [certificate] }));
    await show();

    for (const word of [...BANNED_WORDS, "score"]) expect(text().toLowerCase()).not.toContain(word);
  });
});

describe("Coding Lab part", () => {
  const five = ["a", "b", "c", "d", "e"];
  const withTrack = async (overrides: Partial<CodingTrackView>) => {
    serve(list({ track: track(overrides) }), { ...check, offered: false });
    await show();
  };

  it("offers Coding Lab when nothing is passed", async () => {
    await withTrack({});

    expect(text()).toContain(
      "Pass all 8 Data Engineer challenges and get a certificate. No AI key needed.",
    );
    expect(screen.getByRole("link", { name: "Open Coding Lab" }).getAttribute("href")).toBe(
      "/coding?challenge=first-challenge",
    );
  });

  it("counts passes and links the next challenge", async () => {
    await withTrack({ state: "in_progress", passedKeys: five, ownPassed: 4 });

    expect(text()).toContain("5 of 8 passed, 4 on your own. You need 6 on your own.");
    expect(screen.getByRole("link", { name: "Next challenge" }).getAttribute("href")).toBe(
      "/coding?challenge=first-challenge",
    );
  });

  it("says why a track can no longer be earned", async () => {
    await withTrack({ state: "not_possible", openedBeforePass: ["a", "b", "c"] });

    expect(text()).toContain(
      "You opened 3 solutions before you passed, so this track has no certificate. The challenges still count as practice. Another track is open to you.",
    );
  });

  it("shows no action for a created certificate", async () => {
    await withTrack({ state: "created" });

    expect(screen.queryByRole("link", { name: /Coding Lab|Next challenge/ })).toBeNull();
    expect(screen.queryByRole("button", { name: "Create my certificate" })).toBeNull();
  });

  it("has a closed part, with the chevron, that says how it is earned", async () => {
    await withTrack({});

    const summary = screen.getByText("How this is earned");
    const details = summary.closest("details")!;
    expect(summary.classList.contains("list-none")).toBe(true);
    expect(summary.querySelector("svg")).toBeTruthy();
    expect(details.open).toBe(false);
    expect(details.textContent).toContain("Hidden tests");
    expect(details.textContent).toContain("75%");
    expect(details.textContent).toContain("open a solution before you pass");
    expect(text().toLowerCase()).not.toContain("score");
  });

  async function openForm() {
    await withTrack({ state: "earned", passedKeys: five, ownPassed: 6 });
    expect(text()).toContain("You passed all 8.");
    fireEvent.click(screen.getByRole("button", { name: "Create my certificate" }));
    return screen.getByLabelText("Your name, as you want it on the certificate.") as HTMLInputElement;
  }

  const submit = () => fireEvent.click(screen.getByRole("button", { name: "Create my certificate" }));

  it("asks for a name, creates the certificate and opens it", async () => {
    apiFetchMock.mockResolvedValue(certificate as never);
    const input = await openForm();

    expect(input.value).toBe("");
    expect(text()).toContain("The app does not check this name.");
    fireEvent.change(input, { target: { value: "Ada" } });
    submit();

    await vi.waitFor(() => expect(push).toHaveBeenCalledWith("/certificates/c1"));
    expect(takeArrival("/certificates/c1")).toBe(true);
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/certificates", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        kind: "coding_track",
        careerProfileKey: "data-engineer",
        holderName: "Ada",
      }),
    });
  });

  it("keeps the name and says why when the server refuses it", async () => {
    apiFetchMock.mockRejectedValue(
      new ApiError(400, "One or more validation errors occurred.", "VALIDATION_ERROR", {
        holderName: ["Use 2 to 60 characters."],
      }),
    );
    const input = await openForm();

    fireEvent.change(input, { target: { value: "x" } });
    submit();

    expect((await screen.findByRole("alert")).textContent).toBe("Use 2 to 60 characters.");
    expect(input.value).toBe("x");
    expect(input.getAttribute("aria-invalid")).toBe("true");
    expect(push).not.toHaveBeenCalled();
  });

  it("shows the server reason when the track is not earned", async () => {
    apiFetchMock.mockRejectedValue(
      new ApiError(409, "You have not earned this certificate yet.", "CERTIFICATE_NOT_EARNED"),
    );
    const input = await openForm();

    fireEvent.change(input, { target: { value: "Ada" } });
    submit();

    expect((await screen.findByRole("alert")).textContent).toBe(
      "You have not earned this certificate yet.",
    );
    expect(input.value).toBe("Ada");
  });
});
