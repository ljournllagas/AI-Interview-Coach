// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { InterviewDetail } from "@/lib/interviews/types";

import { takeArrival } from "@/lib/arrival";

import { InterviewReview } from "./interview-review";

const refresh = vi.fn();
const push = vi.fn();

vi.mock("next/navigation", () => ({ useRouter: () => ({ push, refresh }) }));

vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  invalidateBootstrap: vi.fn(),
  getBootstrap: vi.fn(async () => ({ consentVersion: "2026-12-10" })),
}));

const apiFetchMock = vi.mocked(apiFetch);

const interview: InterviewDetail = {
  id: "interview-1",
  status: "ready",
  pausedReason: null,
  careerProfileKey: "dotnet-backend-engineer",
  profileVersionNumber: 1,
  rubricVersion: "r1",
  targetLevel: "mid",
  startingLevel: "mid",
  targetRoleTitle: "Engineer",
  mode: "interview",
  channel: "voice",
  durationLimitMinutes: 30,
  activeSeconds: 0,
  coverage: [],
  reservationPhp: 22.88,
  createdAt: "2026-12-13T00:00:00Z",
  startedAt: null,
  endedAt: null,
  abandonedAt: null,
  expiredAt: null,
  lastSeenAt: null,
  jobDescriptionVersionId: null,
  jobDescriptionId: null,
  jobDescriptionName: null,
  jobDescriptionVersionNumber: null,
  resumeVersionId: null,
  resumeId: null,
  resumeName: null,
  resumeVersionNumber: null,
  resumeExpiresAt: null,
};

const budget = { capPhp: 1000, spentPhp: 0, reservedPhp: 22.88, remainingPhp: 977.12, warning: false };

beforeEach(() => {
  apiFetchMock.mockReset();
  refresh.mockReset();
  // jsdom has no scrollTo.
  window.scrollTo = vi.fn();
  push.mockReset();
});

afterEach(cleanup);

describe("InterviewReview", () => {
  it("asks_for_voice_consent_before_starting_a_voice_interview", async () => {
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/settings/voice-consent") return undefined as never;
      if (path === "/api/v1/interviews/interview-1/start") {
        return { interview, latestTurn: null, ended: false } as never;
      }
      throw new Error(`unexpected path: ${path}`);
    });

    render(
      <InterviewReview
        interview={interview}
        budget={budget}
        voiceConsentState="never"
        voiceConsentVersion="2026-12-13"
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Start interview" }));

    // The voice notice appears before any start call.
    expect(screen.getByText("Voice sessions")).toBeTruthy();
    expect(
      apiFetchMock.mock.calls.some(([path]) => String(path).includes("/start")),
    ).toBe(false);

    fireEvent.click(screen.getByRole("button", { name: "Accept" }));

    await waitFor(() => expect(refresh).toHaveBeenCalled());
    // The first question sits at the top of the room, so a phone must not keep the old position.
    expect(window.scrollTo).toHaveBeenCalledWith({ top: 0 });
    expect(
      apiFetchMock.mock.calls.some(([path]) => String(path) === "/api/v1/interviews/interview-1/start"),
    ).toBe(true);
  });

  it("starts_a_voice_interview_directly_when_consent_is_current", async () => {
    apiFetchMock.mockResolvedValue({ interview, latestTurn: null, ended: false } as never);

    render(
      <InterviewReview
        interview={interview}
        budget={budget}
        voiceConsentState="current"
        voiceConsentVersion="2026-12-13"
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Start interview" }));

    await waitFor(() => expect(refresh).toHaveBeenCalled());
    expect(screen.queryByText("Voice sessions")).toBeNull();
    // R23: the room that opens now takes the focus to its first question.
    expect(takeArrival(`/interviews/${interview.id}`)).toBe(true);
  });

  it("shows_the_channel_in_the_plan_summary", () => {
    render(<InterviewReview interview={interview} budget={budget} />);

    expect(screen.getByText(/Voice · 30 minutes/)).toBeTruthy();
  });

  it("puts_the_pre_start_note_ahead_of_the_start_button", () => {
    render(<InterviewReview interview={interview} budget={budget} />);

    const note = screen.getByText("Answers are stored as text. Audio is not recorded.");
    const start = screen.getByRole("button", { name: "Start interview" });

    expect(note.compareDocumentPosition(start) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("names_the_documents_the_plan_was_built_from", () => {
    render(
      <InterviewReview
        interview={{
          ...interview,
          jobDescriptionVersionId: "jdv-2",
          jobDescriptionId: "jd-1",
          jobDescriptionName: "Senior .NET Engineer",
          jobDescriptionVersionNumber: 2,
          resumeVersionId: "rv-3",
          resumeId: "r-1",
          resumeName: "CV 2026",
          resumeVersionNumber: 3,
        }}
        budget={budget}
      />,
    );

    expect(screen.getByText(/Job description:/).textContent).toContain("Senior .NET Engineer");
    expect(screen.getByText(/Job description:/).textContent).toContain("version 2");
    expect(screen.getByText(/^Resume:/).textContent).toContain("CV 2026");
    expect(screen.getByText(/^Resume:/).textContent).toContain("version 3");
  });

  it("reopens_the_setup_with_the_current_choices", async () => {
    apiFetchMock.mockResolvedValue(undefined as never);

    render(<InterviewReview interview={interview} budget={budget} />);
    fireEvent.click(screen.getByRole("button", { name: "Edit setup" }));
    fireEvent.click(screen.getByRole("button", { name: "Discard plan and edit" }));

    await waitFor(() =>
      expect(push).toHaveBeenCalledWith(
        "/interviews/new?profile=dotnet-backend-engineer&level=mid&duration=30&mode=interview&channel=voice&role=Engineer",
      ),
    );
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/interviews/interview-1/abandon", {
      method: "POST",
    });
  });

  it("prints_the_plan_minutes_the_room_also_prints", () => {
    const coverage = [
      { competencyKey: "a", displayName: "Messaging", weight: 0.5, minutes: 6 },
      { competencyKey: "b", displayName: "Caching", weight: 0.5, minutes: 6 },
    ];

    render(
      <InterviewReview
        interview={{ ...interview, durationLimitMinutes: 15, coverage }}
        budget={budget}
      />,
    );

    const rows = screen.getAllByRole("listitem").map((row) => row.textContent ?? "");
    const percent = rows.map((row) => Number(row.match(/(\d+)%/)?.[1]));

    expect(rows[0]).toContain("6 min");
    expect(rows[0]).toContain("50%");
    expect(rows[1]).toContain("6 min");
    expect(rows[1]).toContain("50%");
    expect(percent.reduce((sum, value) => sum + value, 0)).toBe(100);
  });

  it("warns_before_edit_setup_discards_the_ready_plan", () => {
    render(<InterviewReview interview={interview} budget={budget} />);

    fireEvent.click(screen.getByRole("button", { name: "Edit setup" }));

    expect(screen.getByText(/ready plan is discarded/i)).toBeTruthy();
    expect(apiFetchMock).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Keep plan" }));
    expect(push).not.toHaveBeenCalled();
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("carries_the_chosen_documents_back_to_the_setup", async () => {
    apiFetchMock.mockResolvedValue(undefined as never);

    render(
      <InterviewReview
        interview={interview}
        budget={budget}
        jobDescriptionId="jd-1"
        resumeId="r-1"
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Edit setup" }));
    fireEvent.click(screen.getByRole("button", { name: "Discard plan and edit" }));

    await waitFor(() => expect(push).toHaveBeenCalled());
    const url = new URL(push.mock.calls[0][0] as string, "http://localhost");
    expect(url.searchParams.get("jd")).toBe("jd-1");
    expect(url.searchParams.get("resume")).toBe("r-1");
  });

  it("returns_to_setup_after_abandoning_a_ready_plan", async () => {
    apiFetchMock.mockResolvedValue({ interview, latestTurn: null, ended: false } as never);

    render(<InterviewReview interview={interview} budget={budget} voiceConsentState="current" />);
    const abandon = screen.getByRole("button", { name: "Abandon" });
    expect(abandon.className).toContain("border-danger/40");
    expect(abandon.className.split(/\s+/)).toContain("bg-surface");
    expect(abandon.className.split(/\s+/)).not.toContain("bg-danger");
    expect(screen.getByRole("button", { name: "Start interview" }).className.split(/\s+/)).toContain(
      "bg-primary",
    );
    fireEvent.click(abandon);
    const dialog = await screen.findByRole("dialog");
    const confirm = within(dialog).getByRole("button", { name: "Abandon interview" });
    expect(confirm.className.split(/\s+/)).toContain("bg-danger");
    fireEvent.click(confirm);

    await waitFor(() => expect(push).toHaveBeenCalledWith("/interviews/new?notice=abandoned"));
  });

  it("names_the_api_reason_when_starting_fails", async () => {
    apiFetchMock.mockRejectedValue(
      new ApiError(
        503,
        "The AI provider is temporarily unavailable. Try again.",
        "AI_PROVIDER_TEMPORARILY_UNAVAILABLE",
      ),
    );

    render(<InterviewReview interview={interview} budget={budget} voiceConsentState="current" />);
    fireEvent.click(screen.getByRole("button", { name: "Start interview" }));

    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toContain("The AI provider is temporarily unavailable.");
    expect(screen.getByText("The session did not start, so nothing was used.")).toBeTruthy();
    expect(screen.queryByText(/Estimated Google cost/)).toBeNull();
    expect((screen.getByRole("button", { name: "Start interview" }) as HTMLButtonElement).disabled).toBe(
      false,
    );
    expect(screen.getByRole("button", { name: "Edit setup" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Abandon" })).toBeTruthy();
  });

  it("explains_a_start_failure_that_carries_no_reason", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(500, "Request failed with status 500"));

    render(<InterviewReview interview={interview} budget={budget} voiceConsentState="current" />);
    fireEvent.click(screen.getByRole("button", { name: "Start interview" }));

    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toContain("The interview service didn't respond");
    expect(alert.textContent).not.toContain("Request failed with status");
  });

  function requireAiConsentOnce() {
    apiFetchMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/interviews/interview-1/start") {
        throw new ApiError(403, "AI consent is required.", "CONSENT_REQUIRED");
      }
      throw new Error(`unexpected path: ${path}`);
    });
  }

  async function openConsentDialog() {
    render(<InterviewReview interview={{ ...interview, channel: "text" }} budget={budget} />);

    const start = screen.getByRole("button", { name: "Start interview" });
    start.focus();
    fireEvent.click(start);

    const dialog = await screen.findByRole("dialog");
    await waitFor(() => expect(dialog.contains(document.activeElement)).toBe(true));
    // The trigger stays enabled while the notice is open, so focus can come back to it.
    expect((start as HTMLButtonElement).disabled).toBe(false);

    return { start, dialog };
  }

  it("returns_focus_to_start_when_consent_is_dismissed_with_escape", async () => {
    requireAiConsentOnce();
    const { start } = await openConsentDialog();

    fireEvent.keyDown(document.activeElement as HTMLElement, { key: "Escape" });

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(document.activeElement).toBe(start);
  });

  it("returns_focus_to_start_when_consent_is_cancelled", async () => {
    requireAiConsentOnce();
    const { start, dialog } = await openConsentDialog();

    fireEvent.click(within(dialog).getByRole("button", { name: "Cancel" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(document.activeElement).toBe(start);
  });
});

it("carries_the_design_round_format_back_to_the_setup", async () => {
  apiFetchMock.mockResolvedValue(undefined as never);

  render(<InterviewReview interview={{ ...interview, channel: "text", format: "design_round" }} budget={budget} />);
  fireEvent.click(screen.getByRole("button", { name: "Edit setup" }));
  fireEvent.click(screen.getByRole("button", { name: "Discard plan and edit" }));

  await waitFor(() => expect(push).toHaveBeenCalledWith(expect.stringContaining("&format=design_round")));
});
