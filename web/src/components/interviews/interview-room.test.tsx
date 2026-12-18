// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type {
  CompleteInterviewResponse,
  InterviewDetail,
  InterviewEnvelope,
  InterviewReportView,
  InterviewStatus,
  TranscriptView,
  TurnView,
} from "@/lib/interviews/types";

import { InterviewRoom } from "./interview-room";

const push = vi.fn();

vi.mock("next/navigation", () => ({ useRouter: () => ({ push, refresh: vi.fn() }) }));
vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  invalidateBootstrap: vi.fn(),
  getBootstrap: vi.fn(async () => ({ consentVersion: "2026-12-10" })),
}));

vi.mock("@/components/interviews/voice/voice-room", () => ({
  VoiceRoom: () => <div>Voice room</div>,
}));

vi.mock("@monaco-editor/react", () => ({
  loader: { config: () => undefined },
  default: function MockEditor({
    value = "",
    options,
    onChange,
    language,
    path,
  }: {
    value?: string;
    options?: { ariaLabel?: string };
    onChange?: (value: string | undefined, event: unknown) => void;
    language?: string;
    path?: string;
  }) {
    return (
      <textarea
        aria-label={options?.ariaLabel}
        data-language={language}
        data-path={path}
        value={value}
        onChange={(event) => onChange?.(event.target.value, {})}
      />
    );
  },
}));

const apiFetchMock = vi.mocked(apiFetch);
const invalidateBootstrapMock = vi.mocked(invalidateBootstrap);

const interviewPath = "/api/v1/interviews/interview-1";

function detail(status: InterviewStatus, overrides: Partial<InterviewDetail> = {}): InterviewDetail {
  return {
    id: "interview-1",
    status,
    pausedReason: null,
    careerProfileKey: "dotnet-backend-engineer",
    profileVersionNumber: 1,
    rubricVersion: "r1",
    targetLevel: "senior",
    startingLevel: "senior",
    targetRoleTitle: "",
    mode: "interview",
    channel: "text",
    durationLimitMinutes: 30,
    activeSeconds: 60,
    coverage: [],
    reservationPhp: 12.5,
    createdAt: "2026-12-12T00:00:00Z",
    startedAt: "2026-12-12T00:01:00Z",
    endedAt: null,
    abandonedAt: null,
    expiredAt: null,
    lastSeenAt: "2026-12-12T00:02:00Z",
    jobDescriptionVersionId: null,
    jobDescriptionId: null,
    jobDescriptionName: null,
    jobDescriptionVersionNumber: null,
    resumeVersionId: null,
    resumeId: null,
    resumeName: null,
    resumeVersionNumber: null,
    resumeExpiresAt: null,
    ...overrides,
  };
}

function turn(overrides: Partial<TurnView> = {}): TurnView {
  return {
    id: "turn-1",
    sequence: 1,
    question: "Walk me through a recent design decision.",
    answer: null,
    answerId: null,
    competencyKey: "system-design",
    isFollowUp: false,
    questionType: "system_design",
    createdAt: "2026-12-12T00:01:00Z",
    answeredAt: null,
    ...overrides,
  };
}

function envelope(
  status: InterviewStatus,
  latestTurn: TurnView | null = null,
  overrides: Partial<InterviewDetail> = {},
): InterviewEnvelope {
  return {
    interview: detail(status, overrides),
    latestTurn,
    ended: status === "ended" || status === "abandoned",
  };
}

function completeResponse(
  reportStatus: CompleteInterviewResponse["reportStatus"] = "pending",
): CompleteInterviewResponse {
  return {
    interview: detail("ended", { endedAt: "2026-12-12T00:30:00Z" }),
    latestTurn: turn({ answer: "I chose Postgres." }),
    ended: true,
    reportStatus,
  };
}

function transcriptOf(status: InterviewStatus, turns: TurnView[], overrides: Partial<InterviewDetail> = {}): TranscriptView {
  return { interview: detail(status, overrides), turns };
}

function reportView(overrides: Partial<InterviewReportView> = {}): InterviewReportView {
  return {
    id: "report-1",
    interviewId: "interview-1",
    version: 1,
    status: "completed",
    assessedLevel: "senior",
    coveragePartial: false,
    report: {
      overall: 7.4,
      assessedLevel: "senior",
      dimensions: [
        {
          key: "system-design",
          displayName: "System design",
          score: 8,
          assessed: true,
          weight: 0.25,
          evidence: "Chose a shared database and justified the trade-off.",
        },
      ],
      strengths: ["Explains trade-offs clearly"],
      weaknesses: ["Rarely mentions monitoring"],
      improvedAnswers: [{ turnId: "turn-1", example: "Mention the read replica lag." }],
      recommendedPractice: "Practice failure-mode walkthroughs.",
      coverage: { coveredCompetencies: ["system-design"], missedCompetencies: [] },
    },
    evaluations: [],
    comparable: [],
    createdAt: "2026-12-12T00:30:00Z",
    updatedAt: "2026-12-12T00:30:05Z",
    ...overrides,
  };
}

const noReport = () => {
  throw new ApiError(404, "Report not found.", "REPORT_NOT_FOUND");
};

type Handler = (init?: RequestInit) => unknown;

function mockApi(routes: Record<string, Handler>) {
  apiFetchMock.mockImplementation((async (path: string, init?: RequestInit) => {
    const key = `${(init?.method ?? "GET").toUpperCase()} ${path}`;
    const handler = routes[key];
    if (!handler) throw new Error(`unexpected call: ${key}`);

    return handler(init);
  }) as never);
}

function requestBodies(path: string) {
  return apiFetchMock.mock.calls
    .filter(([called]) => called === path)
    .map(([, init]) => JSON.parse(String(init?.body)) as { answerId: string; text?: string });
}

function renderRoom(transcript: TranscriptView, codeLanguage?: "csharp" | "python") {
  return render(<InterviewRoom transcript={transcript} codeLanguage={codeLanguage} />);
}

beforeEach(() => {
  apiFetchMock.mockReset();
  invalidateBootstrapMock.mockReset();
  push.mockReset();
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
});

describe("InterviewRoom", () => {
  it("submits_an_answer_disables_the_form_while_busy_and_renders_the_next_question", async () => {
    let resolveAnswer!: (value: InterviewEnvelope) => void;
    const nextTurn = turn({ id: "turn-2", sequence: 2, question: "What would you change about it?" });

    mockApi({
      [`GET ${interviewPath}/transcript`]: () =>
        transcriptOf("active", [
          turn({ answer: "I chose Postgres.", answerId: "answer-1", answeredAt: "2026-12-12T00:03:00Z" }),
          nextTurn,
        ]),
      [`POST ${interviewPath}/answers`]: () =>
        new Promise<InterviewEnvelope>((resolve) => {
          resolveAnswer = resolve;
        }),
    });

    renderRoom(transcriptOf("active", [turn()]));
    fireEvent.change(screen.getByLabelText("Your answer"), {
      target: { value: "I chose Postgres." },
    });
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    expect((screen.getByLabelText("Your answer") as HTMLTextAreaElement).disabled).toBe(true);
    expect(screen.getByRole("button", { name: "Sending…" }).hasAttribute("disabled")).toBe(true);

    await act(async () => {
      resolveAnswer(envelope("active", nextTurn));
    });

    expect(await screen.findByText(nextTurn.question)).toBeTruthy();
    expect((screen.getByLabelText("Your answer") as HTMLTextAreaElement).value).toBe("");
    expect(invalidateBootstrapMock).toHaveBeenCalled();

    const [body] = requestBodies(`${interviewPath}/answers`);
    expect(body).toEqual({ answerId: expect.any(String), text: "I chose Postgres." });
  });

  it("a_provider_failure_keeps_the_text_and_retry_reposts_the_same_answer_id", async () => {
    const nextTurn = turn({ id: "turn-2", sequence: 2, question: "What would you change about it?" });
    const savedTurn = turn({
      answer: "I chose Postgres.",
      answerId: "answer-1",
      answeredAt: "2026-12-12T00:03:00Z",
    });
    let attempts = 0;

    mockApi({
      [`GET ${interviewPath}/transcript`]: () => transcriptOf("active", [savedTurn, ...(attempts > 1 ? [nextTurn] : [])]),
      [`POST ${interviewPath}/answers`]: () => {
        attempts += 1;
        if (attempts === 1) {
          throw new ApiError(502, "The AI provider couldn't be reached.", "AI_PROVIDER_ERROR");
        }

        return envelope("active", nextTurn);
      },
    });

    renderRoom(transcriptOf("active", [turn()]));
    fireEvent.change(screen.getByLabelText("Your answer"), {
      target: { value: "I chose Postgres." },
    });
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    expect(
      await screen.findByText("The AI provider couldn't be reached."),
    ).toBeTruthy();
    expect((screen.getByLabelText("Your answer") as HTMLTextAreaElement).value).toBe(
      "I chose Postgres.",
    );
    expect((screen.getByLabelText("Your answer") as HTMLTextAreaElement).disabled).toBe(true);
    expect(
      (screen.getByRole("button", { name: "Send answer" }) as HTMLButtonElement).disabled,
    ).toBe(true);
    expect(
      apiFetchMock.mock.calls.some(([path]) => path === `${interviewPath}/transcript`),
    ).toBe(true);

    fireEvent.click(screen.getByRole("button", { name: "Retry" }));

    expect(await screen.findByText(nextTurn.question)).toBeTruthy();

    const bodies = requestBodies(`${interviewPath}/answers`);
    expect(bodies).toHaveLength(2);
    expect(bodies[1]).toEqual({ answerId: bodies[0].answerId });
  });

  it("continue_replays_the_newest_answer_and_reloads", async () => {
    const nextTurn = turn({ id: "turn-2", sequence: 2, question: "What would you change about it?" });
    const savedTurn = turn({
      answer: "I chose Postgres.",
      answerId: "answer-1",
      answeredAt: "2026-12-12T00:03:00Z",
    });

    mockApi({
      [`POST ${interviewPath}/answers`]: () => envelope("active", nextTurn),
      [`GET ${interviewPath}/transcript`]: () => transcriptOf("active", [savedTurn, nextTurn]),
    });

    renderRoom(transcriptOf("active", [savedTurn]));
    expect(screen.queryByLabelText("Your answer")).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Continue" }));

    expect(await screen.findByText(nextTurn.question)).toBeTruthy();
    expect(requestBodies(`${interviewPath}/answers`)).toEqual([{ answerId: "answer-1" }]);
    expect(invalidateBootstrapMock).toHaveBeenCalled();
  });

  it("continue_is_hidden_when_the_interview_is_paused_or_the_reservation_is_released", () => {
    const savedTurn = turn({
      answer: "I chose Postgres.",
      answerId: "answer-1",
      answeredAt: "2026-12-12T00:03:00Z",
    });

    renderRoom(transcriptOf("paused", [savedTurn]));
    expect(screen.queryByRole("button", { name: "Continue" })).toBeNull();

    cleanup();
    renderRoom(transcriptOf("active", [savedTurn], { reservationPhp: 0 }));
    expect(screen.queryByRole("button", { name: "Continue" })).toBeNull();
  });

  it("paused_and_interrupted_offer_resume_end_and_abandon_with_the_transcript", () => {
    const savedTurn = turn({ answer: "I chose Postgres.", answerId: "answer-1" });

    renderRoom(transcriptOf("paused", [savedTurn]));
    expect(screen.getByText(savedTurn.question)).toBeTruthy();
    expect(screen.getByText("This interview is paused.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Resume" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "End" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Abandon" })).toBeTruthy();
    expect(screen.queryByLabelText("Your answer")).toBeNull();

    cleanup();
    renderRoom(transcriptOf("interrupted", [savedTurn]));
    expect(screen.getByText("The interview was interrupted. Resume to continue.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Resume" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "End" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Abandon" })).toBeTruthy();
  });

  it("expired_is_a_read_only_transcript_that_can_still_be_ended_or_abandoned", () => {
    const savedTurn = turn({ answer: "I chose Postgres.", answerId: "answer-1" });

    renderRoom(transcriptOf("expired", [savedTurn]));

    expect(screen.getByText(savedTurn.question)).toBeTruthy();
    expect(screen.getByText("This interview expired.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "End" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Abandon" })).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Resume" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Pause" })).toBeNull();
    expect(screen.queryByLabelText("Your answer")).toBeNull();
  });

  it("ended_and_abandoned_are_read_only_except_delete", () => {
    const savedTurn = turn({ answer: "I chose Postgres.", answerId: "answer-1" });

    mockApi({
      [`GET ${interviewPath}/report`]: noReport,
    });

    renderRoom(transcriptOf("ended", [savedTurn]));
    expect(screen.getByText(savedTurn.question)).toBeTruthy();
    expect(screen.getByText("This interview has ended.")).toBeTruthy();
    expect(screen.getAllByRole("button").map((button) => button.textContent)).toEqual(["Delete this interview"]);

    cleanup();
    renderRoom(transcriptOf("abandoned", [savedTurn]));
    expect(screen.getByText("This interview was abandoned.")).toBeTruthy();
    expect(screen.getAllByRole("button").map((button) => button.textContent)).toEqual(["Delete this interview"]);
    // A closed session keeps no running clock and no "questions so far" tally.
    expect(screen.queryByText("left")).toBeNull();
    expect(screen.queryByText(/questions so far/)).toBeNull();
    expect(screen.getByText(/rubric r1/)).toBeTruthy();
  });

  it("shows_the_budget_paused_copy", () => {
    renderRoom(transcriptOf("paused", [turn()], { pausedReason: "budget" }));

    expect(screen.getByText("The AI budget for this interview ran out. It is paused.")).toBeTruthy();
  });

  it("warns_about_the_ninety_minute_duration_only_when_it_is_exceeded", () => {
    const savedTurn = turn({ answer: "I chose Postgres.", answerId: "answer-1" });

    renderRoom(transcriptOf("paused", [savedTurn], { durationLimitMinutes: 90 }));
    expect(screen.queryByText(/more than 90 minutes/)).toBeNull();

    cleanup();
    renderRoom(transcriptOf("paused", [savedTurn], { durationLimitMinutes: 120 }));
    expect(
      screen.getByText("This interview is scheduled for more than 90 minutes."),
    ).toBeTruthy();
  });

  it("heartbeats_every_twenty_seconds_and_a_200_body_ends_the_interview", async () => {
    vi.useFakeTimers();
    let ended = false;

    mockApi({
      [`POST ${interviewPath}/heartbeat`]: () => {
        ended = true;
        return envelope("ended", null, { endedAt: "2026-12-12T00:30:00Z" });
      },
      [`GET ${interviewPath}/transcript`]: () =>
        transcriptOf(ended ? "ended" : "active", [turn()]),
      [`GET ${interviewPath}/report`]: noReport,
    });

    renderRoom(transcriptOf("active", [turn()]));

    await act(async () => {
      await vi.advanceTimersByTimeAsync(20_000);
    });

    expect(
      apiFetchMock.mock.calls.some(
        ([path, init]) =>
          path === `${interviewPath}/heartbeat` && (init?.method ?? "GET") === "POST",
      ),
    ).toBe(true);
    expect(screen.getByText("This interview has ended.")).toBeTruthy();
    expect(screen.queryByLabelText("Your answer")).toBeNull();
    expect(invalidateBootstrapMock).toHaveBeenCalled();
  });

  it("heartbeats_immediately_when_visibility_changes", async () => {
    mockApi({
      [`POST ${interviewPath}/heartbeat`]: () => undefined,
      [`GET ${interviewPath}/transcript`]: () => transcriptOf("active", [turn()]),
    });

    renderRoom(transcriptOf("active", [turn()]));

    act(() => {
      document.dispatchEvent(new Event("visibilitychange"));
    });

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        `${interviewPath}/heartbeat`,
        expect.objectContaining({ method: "POST" }),
      ),
    );
  });

  it("pause_resume_and_complete_refresh_the_bootstrap", async () => {
    mockApi({
      [`POST ${interviewPath}/pause`]: () => envelope("paused", turn()),
      [`POST ${interviewPath}/resume`]: () => envelope("active", turn()),
      [`POST ${interviewPath}/complete`]: () =>
        envelope("ended", turn({ answer: "I chose Postgres." })),
      [`GET ${interviewPath}/report`]: noReport,
    });

    renderRoom(transcriptOf("active", [turn()]));

    fireEvent.click(screen.getByRole("button", { name: "Pause" }));
    await screen.findByText("This interview is paused.");
    expect(invalidateBootstrapMock).toHaveBeenCalledTimes(1);

    fireEvent.click(screen.getByRole("button", { name: "Resume" }));
    await screen.findByRole("button", { name: "Pause" });
    expect(invalidateBootstrapMock).toHaveBeenCalledTimes(2);

    fireEvent.click(screen.getByRole("button", { name: "End" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "End interview" }));

    await screen.findByText("This interview has ended.");
    expect(invalidateBootstrapMock).toHaveBeenCalledTimes(3);
  });

  it("a_complete_409_already_closed_is_success_without_an_error", async () => {
    mockApi({
      [`POST ${interviewPath}/complete`]: () => {
        throw new ApiError(409, "This interview is already closed.", "INTERVIEW_INVALID_STATE");
      },
      [`GET ${interviewPath}/transcript`]: () => transcriptOf("ended", [turn()]),
      [`GET ${interviewPath}/report`]: noReport,
    });

    renderRoom(transcriptOf("active", [turn()]));
    fireEvent.click(screen.getByRole("button", { name: "End" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "End interview" }));

    await screen.findByText("This interview has ended.");
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("abandon_refreshes_the_bootstrap", async () => {
    mockApi({
      [`POST ${interviewPath}/abandon`]: () => envelope("abandoned", turn()),
    });

    renderRoom(transcriptOf("paused", [turn()]));
    fireEvent.click(screen.getByRole("button", { name: "Abandon" }));

    await screen.findByText("This interview was abandoned.");
    expect(invalidateBootstrapMock).toHaveBeenCalled();
  });

  it("a_409_refreshes_the_transcript", async () => {
    mockApi({
      [`POST ${interviewPath}/answers`]: () => {
        throw new ApiError(409, "This interview isn't active.", "INTERVIEW_INVALID_STATE");
      },
      [`GET ${interviewPath}/transcript`]: () => transcriptOf("paused", [turn()]),
    });

    renderRoom(transcriptOf("active", [turn()]));
    fireEvent.change(screen.getByLabelText("Your answer"), { target: { value: "An answer" } });
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    expect(await screen.findByText("This interview isn't active.")).toBeTruthy();
    await screen.findByText("This interview is paused.");
    expect(screen.getByRole("button", { name: "Resume" })).toBeTruthy();
    expect(
      apiFetchMock.mock.calls.some(([path]) => path === `${interviewPath}/transcript`),
    ).toBe(true);
  });

  it("polls_the_transcript_every_five_seconds_and_applies_the_new_status", async () => {
    vi.useFakeTimers();
    let polls = 0;

    mockApi({
      [`GET ${interviewPath}/transcript`]: () => {
        polls += 1;
        return transcriptOf("ended", [turn({ answer: "I chose Postgres." })]);
      },
      [`GET ${interviewPath}/report`]: noReport,
    });

    renderRoom(transcriptOf("active", [turn()]));

    await act(async () => {
      await vi.advanceTimersByTimeAsync(5_000);
    });

    expect(polls).toBe(1);
    expect(screen.getByText("This interview has ended.")).toBeTruthy();
  });

  it("a_poll_that_started_before_an_answer_does_not_overwrite_the_newer_turn", async () => {
    vi.useFakeTimers();
    const nextTurn = turn({ id: "turn-2", sequence: 2, question: "What would you change about it?" });
    const answered = turn({
      answer: "I chose Postgres.",
      answerId: "answer-1",
      answeredAt: "2026-12-12T00:03:00Z",
    });
    let polls = 0;
    let resolveStalePoll!: (value: TranscriptView) => void;

    mockApi({
      [`GET ${interviewPath}/transcript`]: () => {
        polls += 1;
        return polls === 1
          ? new Promise<TranscriptView>((resolve) => {
              resolveStalePoll = resolve;
            })
          : transcriptOf("active", [answered, nextTurn]);
      },
      [`POST ${interviewPath}/answers`]: () => envelope("active", nextTurn),
    });

    renderRoom(transcriptOf("active", [turn()]));

    await act(async () => {
      await vi.advanceTimersByTimeAsync(5_000);
    });
    expect(polls).toBe(1);

    await act(async () => {
      fireEvent.change(screen.getByLabelText("Your answer"), {
        target: { value: "I chose Postgres." },
      });
      fireEvent.click(screen.getByRole("button", { name: "Send answer" }));
    });
    expect(screen.getByText(nextTurn.question)).toBeTruthy();

    await act(async () => {
      resolveStalePoll(transcriptOf("active", [answered]));
    });

    expect(screen.getByText(nextTurn.question)).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Continue" })).toBeNull();
  });

  it("stops_polling_while_the_tab_is_hidden", async () => {
    vi.useFakeTimers();
    let polls = 0;

    mockApi({
      [`GET ${interviewPath}/transcript`]: () => {
        polls += 1;
        return transcriptOf("active", [turn()]);
      },
    });

    Object.defineProperty(document, "visibilityState", {
      configurable: true,
      get: () => "hidden",
    });

    try {
      renderRoom(transcriptOf("active", [turn()]));

      await act(async () => {
        await vi.advanceTimersByTimeAsync(10_000);
      });
      expect(polls).toBe(0);

      Object.defineProperty(document, "visibilityState", {
        configurable: true,
        get: () => "visible",
      });
      act(() => {
        document.dispatchEvent(new Event("visibilitychange"));
      });

      await act(async () => {
        await vi.advanceTimersByTimeAsync(5_000);
      });
      expect(polls).toBe(1);
    } finally {
      Reflect.deleteProperty(document, "visibilityState");
    }
  });

  it("asks_for_confirmation_before_ending", async () => {
    mockApi({
      [`POST ${interviewPath}/complete`]: () => envelope("ended", turn()),
      [`GET ${interviewPath}/report`]: noReport,
    });

    renderRoom(transcriptOf("active", [turn()]));
    fireEvent.click(screen.getByRole("button", { name: "End" }));

    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText("End this interview?")).toBeTruthy();
    expect(
      apiFetchMock.mock.calls.some(([path]) => path === `${interviewPath}/complete`),
    ).toBe(false);

    fireEvent.click(within(dialog).getByRole("button", { name: "End interview" }));

    await screen.findByText("This interview has ended.");
    expect(
      apiFetchMock.mock.calls.some(([path]) => path === `${interviewPath}/complete`),
    ).toBe(true);
  });

  it("returns_focus_to_the_answer_button_when_consent_is_dismissed_with_escape", async () => {
    mockApi({
      [`POST ${interviewPath}/answers`]: () => {
        throw new ApiError(403, "AI consent is required.", "CONSENT_REQUIRED");
      },
      [`GET ${interviewPath}/transcript`]: () => transcriptOf("active", [turn()]),
    });

    renderRoom(transcriptOf("active", [turn()]));
    fireEvent.change(screen.getByLabelText("Your answer"), { target: { value: "An answer" } });
    const send = screen.getByRole("button", { name: "Send answer" });
    send.focus();
    fireEvent.click(send);

    const dialog = await screen.findByRole("dialog");
    await waitFor(() => expect(dialog.contains(document.activeElement)).toBe(true));
    expect((send as HTMLButtonElement).disabled).toBe(false);

    fireEvent.keyDown(document.activeElement as HTMLElement, { key: "Escape" });

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    await waitFor(() =>
      expect(document.activeElement).toBe(screen.getByRole("button", { name: "Retry" })),
    );
  });

  it("returns_focus_to_the_answer_button_when_consent_is_cancelled", async () => {
    mockApi({
      [`POST ${interviewPath}/answers`]: () => {
        throw new ApiError(403, "AI consent is required.", "CONSENT_REQUIRED");
      },
      [`GET ${interviewPath}/transcript`]: () => transcriptOf("active", [turn()]),
    });

    renderRoom(transcriptOf("active", [turn()]));
    fireEvent.change(screen.getByLabelText("Your answer"), { target: { value: "An answer" } });
    const send = screen.getByRole("button", { name: "Send answer" });
    send.focus();
    fireEvent.click(send);

    const dialog = await screen.findByRole("dialog");
    await waitFor(() => expect(dialog.contains(document.activeElement)).toBe(true));

    fireEvent.click(within(dialog).getByRole("button", { name: "Cancel" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    await waitFor(() =>
      expect(document.activeElement).toBe(screen.getByRole("button", { name: "Retry" })),
    );
  });

  it("consent_retry_reposts_the_same_answer_id", async () => {
    const nextTurn = turn({ id: "turn-2", sequence: 2, question: "What would you change about it?" });
    let attempts = 0;

    mockApi({
      [`POST ${interviewPath}/answers`]: () => {
        attempts += 1;
        if (attempts === 1) {
          throw new ApiError(403, "AI consent is required.", "CONSENT_REQUIRED");
        }

        return envelope("active", nextTurn);
      },
      [`POST /api/v1/settings/consent`]: () => ({}),
      [`GET ${interviewPath}/transcript`]: () => transcriptOf("active", [nextTurn]),
    });

    renderRoom(transcriptOf("active", [turn()]));
    fireEvent.change(screen.getByLabelText("Your answer"), { target: { value: "An answer" } });
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Accept" }));

    expect(await screen.findByText(nextTurn.question)).toBeTruthy();

    const bodies = requestBodies(`${interviewPath}/answers`);
    expect(bodies).toHaveLength(2);
    expect(bodies[1].answerId).toBe(bodies[0].answerId);
  });

  it("the_ended_room_renders_the_report", async () => {
    mockApi({
      [`GET ${interviewPath}/report`]: () => reportView(),
    });

    renderRoom(
      transcriptOf("ended", [
        turn({ answer: "I chose Postgres.", answerId: "answer-1" }),
      ]),
    );

    expect(await screen.findByText("Overall score: 7.4")).toBeTruthy();
    expect(screen.getByText("Explains trade-offs clearly")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith(`${interviewPath}/report`);
  });

  it("forwards_profile_name_and_competency_guidance_to_the_study_prompt", async () => {
    mockApi({
      [`GET ${interviewPath}/report`]: () => reportView(),
    });

    const { container } = render(
      <InterviewRoom
        transcript={transcriptOf(
          "ended",
          [turn({ answer: "I chose Postgres.", answerId: "answer-1" })],
          {
            coverage: [
              {
                competencyKey: "system-design",
                displayName: "System design",
                weight: 0.25,
                minutes: 10,
              },
            ],
          },
        )}
        profileName="AI Engineer"
        competencyGuidance={[
          {
            competencyKey: "system-design",
            description: "Design description.",
            levelExpectations: { senior: "Senior design expectation." },
          },
        ]}
      />,
    );

    await screen.findByText("Overall score: 7.4");
    const preview = container.querySelector<HTMLPreElement>("#report-study pre");
    expect(preview?.textContent).toContain("- Career Profile: AI Engineer");
    expect(preview?.textContent).toContain("Expected at Senior: Senior design expectation.");
    expect(preview?.textContent).toContain("- System design: 25%");
  });

  it("shows_no_report_copy_when_the_report_row_is_missing", async () => {
    mockApi({
      [`GET ${interviewPath}/report`]: noReport,
    });

    renderRoom(transcriptOf("ended", [turn({ answer: "I chose Postgres.", answerId: "answer-1" })]));

    expect(await screen.findByText("No report is available.")).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("marks_an_unanswered_question_in_the_ended_transcript", () => {
    mockApi({ [`GET ${interviewPath}/report`]: noReport });

    renderRoom(
      transcriptOf("ended", [
        turn({ id: "t1", sequence: 1, answer: "I chose a queue." }),
        turn({ id: "t2", sequence: 2, question: "How would you cache it?", answer: null }),
      ]),
    );

    expect(
      screen.getByText("Unanswered — the session ended before this question was answered."),
    ).toBeTruthy();
  });

  it("shows_no_scores_or_report_while_the_interview_is_active", () => {
    renderRoom(
      transcriptOf("active", [turn({ answer: "I chose Postgres.", answerId: "answer-1" })]),
    );

    expect(screen.queryByText(/Overall score/)).toBeNull();
    expect(
      apiFetchMock.mock.calls.some(([path]) => path === `${interviewPath}/report`),
    ).toBe(false);
  });

  it("complete_fetches_the_report_after_ending", async () => {
    mockApi({
      [`POST ${interviewPath}/complete`]: () => completeResponse("pending"),
      [`GET ${interviewPath}/report`]: () =>
        reportView({ status: "pending", report: null, evaluations: [] }),
    });

    renderRoom(transcriptOf("active", [turn({ answer: "I chose Postgres.", answerId: "answer-1" })]));
    fireEvent.click(screen.getByRole("button", { name: "End" }));

    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "End interview" }));

    expect(await screen.findByText("Generating the report.")).toBeTruthy();
    expect(
      apiFetchMock.mock.calls.some(([path]) => path === `${interviewPath}/report`),
    ).toBe(true);
  });

  it("a_failed_report_retries_and_refreshes", async () => {
    mockApi({
      [`GET ${interviewPath}/report`]: () => reportView({ status: "failed", report: null, evaluations: [] }),
      [`POST ${interviewPath}/report/retry`]: () => reportView(),
    });

    renderRoom(transcriptOf("ended", [turn({ answer: "I chose Postgres.", answerId: "answer-1" })]));

    expect(await screen.findByText("The report couldn't be generated.")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Retry" }));

    expect(await screen.findByText("Overall score: 7.4")).toBeTruthy();
    expect(
      apiFetchMock.mock.calls.some(
        ([path, init]) =>
          path === `${interviewPath}/report/retry` && (init?.method ?? "GET") === "POST",
      ),
    ).toBe(true);
  });

  it("delete_is_offered_only_on_a_closed_interview", () => {
    mockApi({
      [`GET ${interviewPath}/report`]: noReport,
    });

    renderRoom(transcriptOf("active", [turn()]));
    expect(screen.queryByRole("button", { name: "Delete this interview" })).toBeNull();

    cleanup();
    renderRoom(transcriptOf("ended", [turn({ answer: "I chose Postgres.", answerId: "answer-1" })]));
    expect(screen.getByRole("button", { name: "Delete this interview" })).toBeTruthy();
  });

  it("deleting_an_interview_waits_for_cancel_and_then_deletes_and_returns_to_history", async () => {
    mockApi({
      [`DELETE ${interviewPath}`]: () => undefined,
      [`GET ${interviewPath}/report`]: noReport,
    });

    renderRoom(transcriptOf("ended", [turn({ answer: "I chose Postgres.", answerId: "answer-1" })]));

    fireEvent.click(screen.getByRole("button", { name: "Delete this interview" }));
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText("Delete this interview?")).toBeTruthy();
    fireEvent.click(within(dialog).getByRole("button", { name: "Cancel" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(apiFetchMock.mock.calls.some(([path]) => path === interviewPath)).toBe(false);
    expect(push).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Delete this interview" }));
    const confirmed = await screen.findByRole("dialog");
    fireEvent.click(within(confirmed).getByRole("button", { name: "Delete interview" }));

    await waitFor(() => expect(push).toHaveBeenCalledWith("/interviews"));
    expect(apiFetchMock).toHaveBeenCalledWith(interviewPath, { method: "DELETE" });
  });

  it("a_404_after_confirming_a_delete_is_success", async () => {
    mockApi({
      [`DELETE ${interviewPath}`]: () => {
        throw new ApiError(404, "Interview not found.", "INTERVIEW_NOT_FOUND");
      },
    });

    renderRoom(transcriptOf("abandoned", [turn()]));
    fireEvent.click(screen.getByRole("button", { name: "Delete this interview" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Delete interview" }));

    await waitFor(() => expect(push).toHaveBeenCalledWith("/interviews"));
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("a_reauth_403_shows_the_fixed_copy_and_the_signin_link", async () => {
    mockApi({
      [`DELETE ${interviewPath}`]: () => {
        throw new ApiError(403, "Sign in again to continue.", "REAUTH_REQUIRED");
      },
    });

    renderRoom(transcriptOf("abandoned", [turn()]));
    fireEvent.click(screen.getByRole("button", { name: "Delete this interview" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Delete interview" }));

    expect(await within(dialog).findByText(/Sign in again to continue\./)).toBeTruthy();
    const link = within(dialog).getByRole("link", { name: "Sign in" });
    expect(link.getAttribute("href")).toContain("/signin?returnUrl=");
    expect(push).not.toHaveBeenCalled();
  });

  it("does_not_claim_an_answer_was_saved_before_any_turn_exists", async () => {
    mockApi({ [`GET ${interviewPath}/transcript`]: () => transcriptOf("active", []) });
    renderRoom(transcriptOf("active", []));

    expect(await screen.findByText("Preparing your first question…")).toBeTruthy();
    expect(screen.queryByText("Answer recorded and saved to this interview.")).toBeNull();
  });

  it("a_voice_transcript_renders_the_voice_room_and_a_text_one_does_not", async () => {
    mockApi({});
    renderRoom(transcriptOf("active", [turn()], { channel: "voice" }));

    expect(await screen.findByText("Voice room")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Pause" })).toBeNull();

    cleanup();
    renderRoom(transcriptOf("active", [turn()], { channel: "text" }));

    expect(screen.queryByText("Voice room")).toBeNull();
  });

  it("uses_the_code_form_only_for_code_writing_turns_and_submits_the_code_text", async () => {
    const nextTurn = turn({ id: "turn-2", sequence: 2, question: "Explain edge cases." });

    mockApi({
      [`GET ${interviewPath}/transcript`]: () =>
        transcriptOf("active", [
          turn({ answer: "public static int Add(int a, int b) => a + b;" }),
          nextTurn,
        ]),
      [`POST ${interviewPath}/answers`]: () => envelope("active", nextTurn),
    });

    renderRoom(
      transcriptOf("active", [
        turn({ questionType: "codeWriting", question: "Write an Add method in C#." }),
      ]),
    );

    const editor = (await screen.findByRole("textbox", {
      name: "Your code",
    })) as HTMLTextAreaElement;
    expect(screen.queryByLabelText("Your answer")).toBeNull();
    expect(
      screen.getByText(
        "Static review only — your code is not compiled or run, and tests are not executed.",
      ),
    ).toBeTruthy();

    fireEvent.change(editor, {
      target: { value: "public static int Add(int a, int b) => a + b;" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    expect(await screen.findByText(nextTurn.question)).toBeTruthy();
    const [body] = requestBodies(`${interviewPath}/answers`);
    expect(body).toEqual({
      answerId: expect.any(String),
      text: "public static int Add(int a, int b) => a + b;",
    });
  });

  it("uses_the_python_editor_when_the_room_code_language_is_python", async () => {
    mockApi({});
    renderRoom(
      transcriptOf("active", [
        turn({ questionType: "codeWriting", question: "Write a Python function." }),
      ]),
      "python",
    );

    const editor = (await screen.findByRole("textbox", {
      name: "Your code",
    })) as HTMLTextAreaElement;
    expect(editor.getAttribute("data-language")).toBe("python");
    expect(editor.getAttribute("data-path")).toBe("answer.py");
  });

  it("keeps_the_textarea_answer_form_for_non_code_turns", () => {
    mockApi({});
    renderRoom(transcriptOf("active", [turn({ questionType: "concept" })]));

    expect(screen.getByLabelText("Your answer")).toBeTruthy();
    expect(screen.queryByRole("textbox", { name: "Your code" })).toBeNull();
  });
});
