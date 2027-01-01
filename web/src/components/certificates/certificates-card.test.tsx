// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { takeArrival } from "@/lib/arrival";
import { BANNED_WORDS } from "@/lib/certificates/texts";
import type { CertificateListView, CertificateView, CodingTrackView } from "@/lib/certificates/types";

import { CertificatesCard } from "./certificates-card";

const push = vi.fn();
vi.mock("next/navigation", () => ({ useRouter: () => ({ push, refresh: vi.fn() }) }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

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

function view(overrides: Partial<CertificateListView> = {}): CertificateListView {
  return {
    enabled: true,
    certificates: [],
    track: track(),
    closedByDataDeletion: [],
    ...overrides,
  };
}

const five = ["a", "b", "c", "d", "e"];

const states: Record<string, CertificateListView> = {
  none: view(),
  in_progress: view({ track: track({ state: "in_progress", passedKeys: five, ownPassed: 4 }) }),
  earned: view({ track: track({ state: "earned", passedKeys: five, ownPassed: 6 }) }),
  not_possible: view({ track: track({ state: "not_possible", openedBeforePass: ["a", "b", "c"] }) }),
  created: view({ certificates: [certificate], track: track({ state: "created" }) }),
  off: view({ enabled: false, certificates: [certificate], track: null }),
  no_track: view({ track: null }),
};

const card = (value: CertificateListView) =>
  render(<CertificatesCard view={value} profileName="Engineering Manager" />);

const text = () => document.body.textContent ?? "";

beforeEach(() => {
  apiFetchMock.mockReset();
  push.mockReset();
});

afterEach(cleanup);

describe("CertificatesCard", () => {
  it("offers Coding Lab when nothing is passed", () => {
    card(states.none);

    expect(text()).toContain(
      "Pass all 8 Data Engineer challenges and get a certificate. No AI key needed.",
    );
    expect(screen.getByRole("link", { name: "Open Coding Lab" }).getAttribute("href")).toBe(
      "/coding?challenge=first-challenge",
    );
  });

  it("counts passes and links the next challenge", () => {
    card(states.in_progress);

    expect(text()).toContain("5 of 8 passed, 4 on your own. You need 6 on your own.");
    expect(screen.getByRole("link", { name: "Next challenge" }).getAttribute("href")).toBe(
      "/coding?challenge=first-challenge",
    );
  });

  it("offers to create an earned certificate", () => {
    card(states.earned);

    expect(text()).toContain("You passed all 8.");
    expect(screen.getByRole("button", { name: "Create my certificate" })).toBeTruthy();
  });

  it("says why a track can no longer be earned", () => {
    card(states.not_possible);

    expect(text()).toContain(
      "You opened 3 solutions before you passed, so this track has no certificate. The challenges still count as practice. Another track is open to you.",
    );
  });

  it("lists a created certificate and shows no track part", () => {
    card(states.created);

    // 20:00 UTC on 30 December is 31 December in Manila.
    expect(text()).toContain("Certificate of practice, Data Engineer track, Dec 31, 2026");
    expect(screen.getByRole("link", { name: "Open" }).getAttribute("href")).toBe("/certificates/c1");
    expect(screen.queryByRole("link", { name: /Coding Lab|Next challenge/ })).toBeNull();
    expect(screen.queryByRole("button", { name: "Create my certificate" })).toBeNull();
  });

  it("hides the card for a profile with no coding track and no certificate (R41)", () => {
    const { container } = card(states.no_track);

    expect(container.innerHTML).toBe("");
  });

  it("keeps the card for a profile with no coding track when the learner has a certificate (R41)", () => {
    card(view({ track: null, certificates: [certificate] }));

    expect(screen.getByRole("link", { name: "Open" })).toBeTruthy();
    expect(text()).toContain("Engineering Manager has no coding track, so it has no certificate.");
  });

  it("opens How this is earned with the chevron pattern (R39)", () => {
    card(states.none);

    const summary = screen.getByText("How this is earned");
    expect(summary.classList.contains("list-none")).toBe(true);
    expect(summary.querySelector("svg")).toBeTruthy();
  });

  it("keeps the list when the feature is off", () => {
    card(states.off);

    expect(screen.getByRole("link", { name: "Open" })).toBeTruthy();
    expect(text()).not.toContain("coding track, so it has no certificate");
  });

  it("is absent when the feature is off and nothing exists", () => {
    const { container } = card(view({ enabled: false, track: null }));

    expect(container.innerHTML).toBe("");
  });

  it("has a closed part that says how it is earned", () => {
    card(states.none);

    const details = screen.getByText("How this is earned").closest("details")!;
    expect(details.open).toBe(false);
    expect(details.textContent).toContain("Hidden tests");
    expect(details.textContent).toContain("75%");
    expect(details.textContent).toContain("open a solution before you pass");
  });

  it("uses no banned word and shows no score in any state", () => {
    for (const value of Object.values(states)) {
      card(value);
      const shown = text().toLowerCase();
      for (const word of [...BANNED_WORDS, "score"]) expect(shown).not.toContain(word);
      cleanup();
    }
  });

  function open() {
    card(states.earned);
    fireEvent.click(screen.getByRole("button", { name: "Create my certificate" }));
    return screen.getByLabelText("Your name, as you want it on the certificate.") as HTMLInputElement;
  }

  const submit = () => fireEvent.click(screen.getByRole("button", { name: "Create my certificate" }));

  it("asks for a name, creates the certificate and opens it", async () => {
    apiFetchMock.mockResolvedValue(certificate as never);
    const input = open();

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
    const input = open();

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
    const input = open();

    fireEvent.change(input, { target: { value: "Ada" } });
    submit();

    expect((await screen.findByRole("alert")).textContent).toBe(
      "You have not earned this certificate yet.",
    );
    expect(input.value).toBe("Ada");
  });
});
