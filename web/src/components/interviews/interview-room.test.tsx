// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import { apiFetch, invalidateBootstrap, type AiAccess } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { CareerProfileRubricStudy } from "@/lib/career-profiles/types";
import type {
  CompleteInterviewResponse,
  InterviewDetail,
  InterviewEnvelope,
  InterviewReportView,
  InterviewStatus,
  TranscriptView,
  TurnHint,
  TurnView,
} from "@/lib/interviews/types";

import { setArrival } from "@/lib/arrival";

import { InterviewRoom } from "./interview-room";

const push = vi.fn();
const getBootstrapMock = vi.hoisted(() => vi.fn(async () => ({ consentVersion: "2026-12-10" })));

vi.mock("next/navigation", () => ({ useRouter: () => ({ push, refresh: vi.fn() }) }));
vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  invalidateBootstrap: vi.fn(),
  getBootstrap: getBootstrapMock,
}));

const mermaidParseMock = vi.hoisted(() => vi.fn(async (): Promise<boolean> => true));
vi.mock("mermaid", () => ({
  default: {
    initialize: vi.fn(),
    render: vi.fn(async () => ({ svg: '<svg xmlns="http://www.w3.org/2000/svg"><g></g></svg>' })),
    parse: mermaidParseMock,
  },
}));

const voiceRoom = vi.hoisted(() => ({
  onEnvelope: null as ((envelope: InterviewEnvelope, endedByLearner?: boolean) => void) | null,
}));

vi.mock("@/components/interviews/voice/voice-room", () => ({
  VoiceRoom: ({ onEnvelope }: { onEnvelope: NonNullable<typeof voiceRoom.onEnvelope> }) => {
    voiceRoom.onEnvelope = onEnvelope;
    return <div>Voice room</div>;
  },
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
    hints: [],
    isHinted: false,
    ...overrides,
  };
}

function hint(overrides: Partial<TurnHint> = {}): TurnHint {
  return {
    id: "hint-1",
    hintId: "request-1",
    level: 1,
    text: "Consider what happens when a retry runs twice.",
    createdAt: "2026-12-12T00:02:00Z",
    ...overrides,
  };
}

function hintRequestBodies(path: string) {
  return apiFetchMock.mock.calls
    .filter(([called]) => called === path)
    .map(([, init]) => JSON.parse(String(init?.body)) as { hintId: string });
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
  // The dialog library shares one animation-frame queue; a fake frame that never runs blocks the next test.
  if (vi.isFakeTimers()) vi.runOnlyPendingTimers();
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

  it.each([
    ["nothing is answered", [turn()], false],
    ["a question was answered", [turn({ answer: "Queues.", answeredAt: "2026-12-12T00:02:00Z" })], true],
  ] as const)("end_dialog_promises_a_report_only_when_%s", async (_name, turns, promised) => {
    renderRoom(transcriptOf("active", [...turns]));
    fireEvent.click(screen.getByRole("button", { name: "End" }));

    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).queryByText(/You still get your report\./) !== null).toBe(promised);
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

  it("passes_rubric_band_guidance_to_the_report", async () => {
    mockApi({
      [`GET ${interviewPath}/report`]: () => reportView(),
    });
    const rubric: CareerProfileRubricStudy = {
      key: "dotnet-backend-engineer",
      version: 1,
      rubricVersion: "r1",
      dimensions: [
        {
          key: "system-design",
          displayName: "System design",
          weight: 0.25,
          evidenceRequirement: "Show trade-offs.",
          anchors: [
            { band: "1-2", description: "Basic." },
            { band: "7-8", description: "Strong." },
            { band: "9-10", description: "Exceptional." },
          ],
        },
      ],
    };

    render(
      <InterviewRoom
        transcript={transcriptOf("ended", [
          turn({ answer: "I chose Postgres.", answerId: "answer-1" }),
        ])}
        rubric={rubric}
      />,
    );

    expect(await screen.findByText("Band 7-8: Strong.")).toBeTruthy();
    expect(screen.getByText("To reach band 9-10: Exceptional.")).toBeTruthy();
  });

  it("passes_current_study_hub_competency_keys_to_the_report", async () => {
    const base = reportView();
    mockApi({
      [`GET ${interviewPath}/report`]: () =>
        reportView({
          report: {
            ...base.report!,
            coverage: { coveredCompetencies: [], missedCompetencies: ["system-design"] },
          },
        }),
    });

    render(
      <InterviewRoom
        transcript={transcriptOf("ended", [
          turn({ answer: "I chose Postgres.", answerId: "answer-1" }),
        ])}
        studyHubCompetencyKeys={["system-design"]}
      />,
    );

    const link = await screen.findByRole("link", { name: "Study this gap: System design" });
    expect(link.getAttribute("href")).toBe(
      "/career-profiles/dotnet-backend-engineer/competencies/system-design",
    );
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

  const endInterview = async () => {
    fireEvent.click(screen.getByRole("button", { name: "End" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "End interview" }));
  };
  const answered = [turn({ answer: "I chose Postgres.", answerId: "answer-1" })];
  const activeText = () => document.activeElement?.textContent;

  it("R23 focuses the first question when the app opens the room, also when it arrives later", async () => {
    setArrival("/interviews/interview-1");
    mockApi({ [`GET ${interviewPath}/transcript`]: () => transcriptOf("active", [turn()]) });
    vi.useFakeTimers();
    renderRoom(transcriptOf("active", []));
    expect(document.activeElement).toBe(document.body);
    await act(async () => vi.advanceTimersByTime(5_000));
    await act(async () => undefined);
    expect(activeText()).toBe(turn().question);

    // A later visit by a link finds the variable read.
    cleanup();
    renderRoom(transcriptOf("active", [turn()]));
    expect(document.activeElement).toBe(document.body);
  });

  it("R23 leaves the focus alone for another room, a voice session and a control in use", async () => {
    setArrival("/interviews/interview-9");
    renderRoom(transcriptOf("active", [turn()]));
    expect(document.activeElement).toBe(document.body);
    cleanup();

    setArrival("/interviews/interview-1");
    renderRoom(transcriptOf("active", [turn()], { channel: "voice" }));
    expect(document.activeElement).toBe(document.body);
    cleanup();

    const other = document.body.appendChild(document.createElement("button"));
    other.focus();
    setArrival("/interviews/interview-1");
    renderRoom(transcriptOf("active", [turn()]));
    expect(document.activeElement).toBe(other);
    other.remove();
  });

  it("R23 focuses the next question after an answer, unless another control has the focus", async () => {
    const nextTurn = turn({ id: "turn-2", sequence: 2, question: "What would you change about it?" });
    let resolveAnswer!: (value: InterviewEnvelope) => void;
    mockApi({
      [`GET ${interviewPath}/transcript`]: () => transcriptOf("active", [...answered, nextTurn]),
      [`POST ${interviewPath}/answers`]: () =>
        new Promise<InterviewEnvelope>((resolve) => {
          resolveAnswer = resolve;
        }),
    });
    const other = document.body.appendChild(document.createElement("button"));
    const answer = async (focusOther: boolean) => {
      renderRoom(transcriptOf("active", [turn()]));
      fireEvent.change(screen.getByLabelText("Your answer"), { target: { value: "I chose Postgres." } });
      const button = screen.getByRole("button", { name: "Send answer" });
      button.focus();
      fireEvent.click(button);
      if (focusOther) other.focus();
      await act(async () => resolveAnswer(envelope("active", nextTurn)));
      await screen.findByText(nextTurn.question);
    };

    await answer(false);
    await waitFor(() => expect(activeText()).toBe(nextTurn.question));
    cleanup();
    await answer(true);
    expect(document.activeElement).toBe(other);
    other.remove();
  });

  it("R24 focuses the status after the learner ends, then the report heading that replaces it", async () => {
    const pending = reportView({ status: "pending", report: null, evaluations: [] });
    let current = pending;
    mockApi({
      [`POST ${interviewPath}/complete`]: () => completeResponse("pending"),
      [`GET ${interviewPath}/report`]: () => current,
    });
    renderRoom(transcriptOf("active", answered));
    await endInterview();
    await screen.findByText("Generating the report.");
    await waitFor(() => expect(activeText()).toContain("Generating the report."));

    current = reportView();
    fireEvent.click(screen.getByRole("button", { name: "Refresh now" }));
    const heading = await screen.findByRole("heading", { name: "Overall score" });
    await waitFor(() => expect(document.activeElement).toBe(heading));
  });

  it("R24 focuses the heading when a poll brings the report, and a failed load keeps a status", async () => {
    let loads = 0;
    mockApi({
      [`POST ${interviewPath}/complete`]: () => completeResponse("pending"),
      [`GET ${interviewPath}/report`]: () => {
        loads += 1;
        if (loads === 1) throw new ApiError(500, "down", "SERVER_ERROR");
        return loads === 2
          ? reportView({ status: "pending", report: null, evaluations: [] })
          : reportView();
      },
    });
    renderRoom(transcriptOf("active", answered));
    await endInterview();
    await screen.findByRole("button", { name: "Try again" });
    await waitFor(() => expect(activeText()).toContain("Try again"));
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    await screen.findByText("Generating the report.");
    expect(activeText()).toContain("Generating the report.");
    const heading = await screen.findByRole("heading", { name: "Overall score" }, { timeout: 8_000 });
    expect(document.activeElement).toBe(heading);
  }, 12_000);

  it.each([true, false])("R24 focuses the report of a voice session only after the learner's end (%s)", async (endedByLearner) => {
    mockApi({ [`GET ${interviewPath}/report`]: () => reportView() });
    renderRoom(transcriptOf("active", answered, { channel: "voice" }));
    act(() => voiceRoom.onEnvelope!(completeResponse("completed"), endedByLearner));
    const heading = await screen.findByRole("heading", { name: "Overall score" });
    await waitFor(() =>
      expect(document.activeElement).toBe(endedByLearner ? heading : document.body),
    );
  });

  it("R24 keeps the focus on an ended room that opens or polls by itself", async () => {
    mockApi({ [`GET ${interviewPath}/report`]: () => reportView() });
    renderRoom(transcriptOf("ended", answered));
    await screen.findByRole("heading", { name: "Overall score" });
    expect(document.activeElement).toBe(document.body);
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

  it("shows_the_learning_hint_panel_only_for_active_text_learning_unanswered_turns", () => {
    mockApi({ [`GET ${interviewPath}/report`]: noReport });

    renderRoom(transcriptOf("active", [turn()], { mode: "learning" }));
    expect(screen.getByRole("region", { name: "Learning hints" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Give me a hint" })).toBeTruthy();
    expect(screen.queryByRole("heading", { name: "Learning hints" })).toBeNull();

    cleanup();
    renderRoom(transcriptOf("active", [turn()], { mode: "interview" }));
    expect(screen.queryByRole("region", { name: "Learning hints" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Give me a hint" })).toBeNull();

    cleanup();
    renderRoom(
      transcriptOf("active", [turn({ answer: "An answer.", answerId: "answer-1" })], {
        mode: "learning",
      }),
    );
    expect(screen.queryByRole("region", { name: "Learning hints" })).toBeNull();

    cleanup();
    renderRoom(transcriptOf("active", [turn()], { mode: "learning", channel: "voice" }));
    expect(screen.getByText("Voice room")).toBeTruthy();
    expect(screen.queryByRole("region", { name: "Learning hints" })).toBeNull();

    for (const status of ["ready", "paused", "interrupted", "expired", "ended", "abandoned"] as const) {
      cleanup();
      renderRoom(transcriptOf(status, [turn()], { mode: "learning" }));
      expect(screen.queryByRole("region", { name: "Learning hints" })).toBeNull();
    }
  });

  it("posts_a_generated_hint_id_and_updates_tiers_cap_and_focus", async () => {
    const hintsByStep = [
      [hint({ id: "hint-1", level: 1, text: "Nudge text." })],
      [
        hint({ id: "hint-1", level: 1, text: "Nudge text." }),
        hint({ id: "hint-2", level: 2, text: "Concept text." }),
      ],
      [
        hint({ id: "hint-1", level: 1, text: "Nudge text." }),
        hint({ id: "hint-2", level: 2, text: "Concept text." }),
        hint({ id: "hint-3", level: 3, text: "Example text." }),
      ],
    ];
    let step = 0;
    const path = `${interviewPath}/turns/turn-1/hints`;
    mockApi({
      [`POST ${path}`]: () => {
        const hints = hintsByStep[step++];
        return envelope("active", turn({ hints, isHinted: true }), { mode: "learning" });
      },
    });

    renderRoom(transcriptOf("active", [turn()], { mode: "learning" }));
    fireEvent.change(screen.getByLabelText("Your answer"), {
      target: { value: "My draft answer." },
    });
    fireEvent.click(screen.getByRole("button", { name: "Give me a hint" }));

    expect(await screen.findByText("Nudge text.")).toBeTruthy();
    expect(screen.getByText("Nudge")).toBeTruthy();
    expect(screen.getByText("1 of 3 hints used")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Explain the concept" })).toBeTruthy();
    expect(invalidateBootstrapMock).toHaveBeenCalled();
    expect(apiFetchMock).toHaveBeenCalledWith(
      path,
      expect.objectContaining({
        method: "POST",
        headers: { "Content-Type": "application/json" },
      }),
    );
    const firstBodies = hintRequestBodies(path);
    expect(firstBodies).toHaveLength(1);
    expect(Object.keys(firstBodies[0])).toEqual(["hintId"]);
    expect(firstBodies[0].hintId).toMatch(/^[0-9a-f-]{36}$/);
    expect((screen.getByLabelText("Your answer") as HTMLTextAreaElement).value).toBe(
      "My draft answer.",
    );

    fireEvent.click(screen.getByRole("button", { name: "Explain the concept" }));
    expect(await screen.findByText("Concept text.")).toBeTruthy();
    expect(screen.getByText("2 of 3 hints used")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Show a worked example" })).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Show a worked example" }));
    expect(await screen.findByText("Example text.")).toBeTruthy();
    expect(screen.getByText("3 of 3 hints used")).toBeTruthy();
    expect(screen.getByText("All 3 hints used for this question.")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Give me a hint" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Explain the concept" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Show a worked example" })).toBeNull();
    // Focus moves in a passive effect, which React may flush after the commit that rendered
    // the third hint (findBy runs outside act), so wait for it instead of reading it once.
    await waitFor(() =>
      expect(document.activeElement?.textContent).toBe("All 3 hints used for this question."),
    );

    const bodies = hintRequestBodies(path);
    expect(bodies).toHaveLength(3);
    expect(new Set(bodies.map((body) => body.hintId)).size).toBe(3);
    expect(screen.queryByText(/rubric/i)).toBeNull();
    expect(screen.queryByText(/dimension/i)).toBeNull();
  });

  it("shows_hint_loading_disables_answer_controls_and_keeps_the_draft", async () => {
    const path = `${interviewPath}/turns/turn-1/hints`;
    let resolveHint!: (value: InterviewEnvelope) => void;
    mockApi({
      [`POST ${path}`]: () =>
        new Promise<InterviewEnvelope>((resolve) => {
          resolveHint = resolve;
        }),
    });

    renderRoom(transcriptOf("active", [turn()], { mode: "learning" }));
    fireEvent.change(screen.getByLabelText("Your answer"), {
      target: { value: "My draft answer." },
    });
    fireEvent.click(screen.getByRole("button", { name: "Give me a hint" }));

    const loadingTrigger = screen.getByRole("button", { name: "Getting a hint…" });
    expect(loadingTrigger.hasAttribute("disabled")).toBe(true);
    expect(loadingTrigger.getAttribute("aria-busy")).toBe("true");
    expect(screen.getByText("Getting a hint…").getAttribute("aria-busy")).toBe("true");
    expect((screen.getByLabelText("Your answer") as HTMLTextAreaElement).disabled).toBe(true);
    expect((screen.getByRole("button", { name: "Send answer" }) as HTMLButtonElement).disabled).toBe(
      true,
    );
    expect((screen.getByRole("button", { name: "Pause" }) as HTMLButtonElement).disabled).toBe(true);
    expect((screen.getByRole("button", { name: "End" }) as HTMLButtonElement).disabled).toBe(true);
    expect((screen.getByLabelText("Your answer") as HTMLTextAreaElement).value).toBe(
      "My draft answer.",
    );

    await act(async () => {
      resolveHint(envelope("active", turn({ hints: [hint()], isHinted: true }), { mode: "learning" }));
    });

    expect(await screen.findByText("Nudge")).toBeTruthy();
    expect((screen.getByLabelText("Your answer") as HTMLTextAreaElement).value).toBe(
      "My draft answer.",
    );
    expect((screen.getByLabelText("Your answer") as HTMLTextAreaElement).disabled).toBe(false);
  });

  it("consent_acceptance_for_a_hint_reuses_the_same_generated_hint_id", async () => {
    const path = `${interviewPath}/turns/turn-1/hints`;
    let attempts = 0;
    mockApi({
      [`POST ${path}`]: () => {
        attempts += 1;
        if (attempts === 1) {
          throw new ApiError(403, "AI consent is required.", "CONSENT_REQUIRED");
        }
        return envelope("active", turn({ hints: [hint()], isHinted: true }), { mode: "learning" });
      },
      [`POST /api/v1/settings/consent`]: () => ({}),
    });

    renderRoom(transcriptOf("active", [turn()], { mode: "learning" }));
    fireEvent.click(screen.getByRole("button", { name: "Give me a hint" }));

    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Accept" }));

    expect(await screen.findByText("Nudge")).toBeTruthy();
    const bodies = hintRequestBodies(path);
    expect(bodies).toHaveLength(2);
    expect(bodies[1].hintId).toBe(bodies[0].hintId);
  });

  it("consent_cancel_for_a_hint_leaves_state_and_draft_unchanged_without_an_error", async () => {
    const path = `${interviewPath}/turns/turn-1/hints`;
    mockApi({
      [`POST ${path}`]: () => {
        throw new ApiError(403, "AI consent is required.", "CONSENT_REQUIRED");
      },
    });

    renderRoom(transcriptOf("active", [turn()], { mode: "learning" }));
    fireEvent.change(screen.getByLabelText("Your answer"), {
      target: { value: "My draft answer." },
    });
    fireEvent.click(screen.getByRole("button", { name: "Give me a hint" }));

    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Cancel" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.queryByText("Nudge")).toBeNull();
    expect(
      screen.getByText(
        "You can ask for up to 3 hints per question. Scores stay hidden until the report.",
      ),
    ).toBeTruthy();
    expect(screen.getByRole("button", { name: "Give me a hint" })).toBeTruthy();
    expect((screen.getByLabelText("Your answer") as HTMLTextAreaElement).value).toBe(
      "My draft answer.",
    );
    expect(hintRequestBodies(path)).toHaveLength(1);
  });

  it("shows_a_hint_error_alert_and_retry_reuses_the_same_hint_id", async () => {
    const path = `${interviewPath}/turns/turn-1/hints`;
    let attempts = 0;
    mockApi({
      [`POST ${path}`]: () => {
        attempts += 1;
        if (attempts === 1) {
          throw new ApiError(502, "The AI provider returned an error.", "AI_PROVIDER_ERROR");
        }
        return envelope("active", turn({ hints: [hint()], isHinted: true }), { mode: "learning" });
      },
    });

    renderRoom(transcriptOf("active", [turn()], { mode: "learning" }));
    fireEvent.click(screen.getByRole("button", { name: "Give me a hint" }));

    expect(await screen.findByRole("alert")).toBeTruthy();
    expect(screen.getByRole("alert").textContent).toBe("The AI provider returned an error.");
    expect(
      (screen.getByRole("button", { name: "Give me a hint" }) as HTMLButtonElement).disabled,
    ).toBe(true);

    fireEvent.click(screen.getByRole("button", { name: "Retry" }));

    expect(await screen.findByText("Nudge")).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
    const bodies = hintRequestBodies(path);
    expect(bodies).toHaveLength(2);
    expect(bodies[1].hintId).toBe(bodies[0].hintId);
  });

  it("hint_error_resets_when_the_next_turn_begins", async () => {
    const path = `${interviewPath}/turns/turn-1/hints`;
    const nextTurn = turn({ id: "turn-2", sequence: 2, question: "Next question?" });
    mockApi({
      [`POST ${path}`]: () => {
        throw new ApiError(502, "The AI provider returned an error.", "AI_PROVIDER_ERROR");
      },
      [`POST ${interviewPath}/answers`]: () => envelope("active", nextTurn, { mode: "learning" }),
      [`GET ${interviewPath}/transcript`]: () =>
        transcriptOf(
          "active",
          [
            turn({
              answer: "My answer.",
              answerId: "answer-1",
              answeredAt: "2026-12-12T00:03:00Z",
            }),
            nextTurn,
          ],
          { mode: "learning" },
        ),
    });

    renderRoom(transcriptOf("active", [turn()], { mode: "learning" }));
    fireEvent.click(screen.getByRole("button", { name: "Give me a hint" }));
    expect((await screen.findByRole("alert")).textContent).toBe(
      "The AI provider returned an error.",
    );
    expect(
      (screen.getByRole("button", { name: "Give me a hint" }) as HTMLButtonElement).disabled,
    ).toBe(true);

    fireEvent.change(screen.getByLabelText("Your answer"), {
      target: { value: "My answer." },
    });
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    expect(await screen.findByText(nextTurn.question)).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.queryByRole("button", { name: "Retry" })).toBeNull();
    expect(screen.queryByText(/Hint added\./)).toBeNull();
    const trigger = screen.getByRole("button", { name: "Give me a hint" });
    expect(trigger.hasAttribute("disabled")).toBe(false);
  });

  it("hint_status_resets_when_the_next_turn_begins", async () => {
    const path = `${interviewPath}/turns/turn-1/hints`;
    const nextTurn = turn({ id: "turn-2", sequence: 2, question: "Next question?" });
    mockApi({
      [`POST ${path}`]: () =>
        envelope("active", turn({ hints: [hint()], isHinted: true }), { mode: "learning" }),
      [`POST ${interviewPath}/answers`]: () => envelope("active", nextTurn, { mode: "learning" }),
      [`GET ${interviewPath}/transcript`]: () =>
        transcriptOf("active", [nextTurn], { mode: "learning" }),
    });

    renderRoom(transcriptOf("active", [turn()], { mode: "learning" }));
    fireEvent.click(screen.getByRole("button", { name: "Give me a hint" }));
    expect(await screen.findByText("Hint added.")).toBeTruthy();

    fireEvent.change(screen.getByLabelText("Your answer"), {
      target: { value: "My answer." },
    });
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    expect(await screen.findByText(nextTurn.question)).toBeTruthy();
    await waitFor(() => expect(screen.queryByText("Hint added.")).toBeNull());
    const trigger = screen.getByRole("button", { name: "Give me a hint" });
    expect(trigger.hasAttribute("disabled")).toBe(false);
  });

  it("hint_retry_consent_cancel_preserves_the_error_and_retry_stays_usable", async () => {
    const path = `${interviewPath}/turns/turn-1/hints`;
    let attempts = 0;
    mockApi({
      [`POST ${path}`]: () => {
        attempts += 1;
        if (attempts === 1) {
          throw new ApiError(502, "The AI provider returned an error.", "AI_PROVIDER_ERROR");
        }
        if (attempts === 2) {
          throw new ApiError(403, "AI consent is required.", "CONSENT_REQUIRED");
        }
        return envelope("active", turn({ hints: [hint()], isHinted: true }), { mode: "learning" });
      },
    });

    renderRoom(transcriptOf("active", [turn()], { mode: "learning" }));
    fireEvent.click(screen.getByRole("button", { name: "Give me a hint" }));
    expect((await screen.findByRole("alert")).textContent).toBe(
      "The AI provider returned an error.",
    );

    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Cancel" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(screen.getByRole("alert").textContent).toBe("The AI provider returned an error.");
    const retry = screen.getByRole("button", { name: "Retry" });
    expect(retry.hasAttribute("disabled")).toBe(false);
    expect(
      (screen.getByRole("button", { name: "Give me a hint" }) as HTMLButtonElement).disabled,
    ).toBe(true);

    fireEvent.click(retry);

    expect(await screen.findByText("Nudge")).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
    const bodies = hintRequestBodies(path);
    expect(bodies).toHaveLength(3);
    expect(bodies.every((body) => body.hintId === bodies[0].hintId)).toBe(true);
  });

  it("a_key_state_hint_error_refreshes_ai_access", async () => {
    getBootstrapMock.mockClear();
    const path = `${interviewPath}/turns/turn-1/hints`;
    mockApi({
      [`POST ${path}`]: () => {
        throw new ApiError(
          409,
          "Your Gemini API key was rejected by Google. Replace it in Settings.",
          "GEMINI_KEY_INVALID",
        );
      },
    });
    const access: AiAccess = {
      keyState: "active",
      keySource: "personal",
      maskedKey: "••••••••1234",
      tier: "unknown",
      limitedMode: false,
      aiAvailable: true,
    };

    render(
      <AiAccessProvider initialAiAccess={access} initialAiConsentState="current">
        <InterviewRoom transcript={transcriptOf("active", [turn()], { mode: "learning" })} />
      </AiAccessProvider>,
    );
    fireEvent.click(screen.getByRole("button", { name: "Give me a hint" }));

    expect((await screen.findByRole("alert")).textContent).toContain("Gemini API key");
    await waitFor(() => expect(getBootstrapMock).toHaveBeenCalled());
  });

  it("an_ai_blocked_room_disables_hint_actions_with_a_linked_reason_and_keeps_the_notice", () => {
    mockApi({});
    const access: AiAccess = {
      keyState: "missing",
      keySource: "none",
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    };

    const { container } = render(
      <AiAccessProvider initialAiAccess={access} initialAiConsentState="current">
        <InterviewRoom transcript={transcriptOf("active", [turn()], { mode: "learning" })} />
      </AiAccessProvider>,
    );

    const trigger = screen.getByRole("button", { name: "Give me a hint" });
    expect(trigger.hasAttribute("disabled")).toBe(true);
    const reasonId = trigger.getAttribute("aria-describedby");
    expect(reasonId).toBeTruthy();
    expect(document.getElementById(reasonId!)?.textContent).toBe(
      "Add a Gemini API key or review AI consent to get hints.",
    );
    expect(container.querySelector('[data-feature="interview"]')).toBeTruthy();
    expect(screen.queryByText(/rubric/i)).toBeNull();
  });

  it("a_paused_hint_envelope_hides_the_panel_and_shows_the_budget_copy", async () => {
    const path = `${interviewPath}/turns/turn-1/hints`;
    let resolveHint!: (value: InterviewEnvelope) => void;
    mockApi({
      [`POST ${path}`]: () =>
        new Promise<InterviewEnvelope>((resolve) => {
          resolveHint = resolve;
        }),
    });

    renderRoom(transcriptOf("active", [turn()], { mode: "learning" }));
    fireEvent.click(screen.getByRole("button", { name: "Give me a hint" }));

    await act(async () => {
      resolveHint(
        envelope(
          "paused",
          turn({ hints: [hint()], isHinted: true }),
          { pausedReason: "budget", mode: "learning" },
        ),
      );
    });

    await waitFor(() =>
      expect(screen.queryByRole("region", { name: "Learning hints" })).toBeNull(),
    );
    expect(screen.getByText("The AI budget for this interview ran out. It is paused.")).toBeTruthy();
  });

  it("previous_and_ended_transcripts_show_hinted_answer_and_exchange", () => {
    mockApi({ [`GET ${interviewPath}/report`]: noReport });
    const hinted = turn({
      id: "turn-1",
      answer: "My answer.",
      answerId: "answer-1",
      answeredAt: "2026-12-12T00:03:00Z",
      hints: [hint({ text: "Previous hint text." })],
      isHinted: true,
    });
    const current = turn({ id: "turn-2", sequence: 2, question: "Current question?" });

    renderRoom(transcriptOf("active", [hinted, current], { mode: "learning" }));

    expect(screen.getByText("Hinted answer")).toBeTruthy();
    expect(screen.getByText("Previous hint text.")).toBeTruthy();
    expect(screen.getByText("Nudge")).toBeTruthy();

    cleanup();
    renderRoom(transcriptOf("ended", [hinted], { mode: "learning" }));

    expect(screen.getByText("Hinted answer")).toBeTruthy();
    expect(screen.getByText("Previous hint text.")).toBeTruthy();
    expect(screen.queryByRole("region", { name: "Learning hints" })).toBeNull();
  });

  it("unanswered_hinted_turn_shows_the_exchange_without_the_hinted_answer_marker", () => {
    mockApi({ [`GET ${interviewPath}/report`]: noReport });

    renderRoom(
      transcriptOf(
        "ended",
        [
          turn({
            answer: null,
            answerId: null,
            answeredAt: null,
            hints: [hint({ text: "Pending hint text." })],
            isHinted: true,
          }),
        ],
        { mode: "learning" },
      ),
    );

    expect(screen.getByText("Pending hint text.")).toBeTruthy();
    expect(screen.getByText("Nudge")).toBeTruthy();
    expect(screen.queryByText("Hinted answer")).toBeNull();
  });
});


describe("InterviewRoom behavioral turn", () => {
  it("warns_against_real_names_on_a_behavioral_turn", () => {
    renderRoom(transcriptOf("active", [turn({ questionType: "behavioral" })]));

    expect(screen.getByText("Do not use names of real people or companies.")).toBeTruthy();
  });
});

describe("InterviewRoom design round", () => {
  const designRound = {
    title: "Order service",
    goal: "Design an order service.",
    context: "A shop takes orders.",
    stages: [
      { key: "requirements", endsAtSecond: 360 },
      { key: "high_level", endsAtSecond: 900 },
      { key: "summary", endsAtSecond: null },
    ],
  };
  const overrides = { format: "design_round" as const, designRound, activeSeconds: 60 };

  it("shows_the_problem_and_the_stage_bar_in_place_of_plan_coverage", () => {
    renderRoom(transcriptOf("active", [turn({ stage: "requirements" })], overrides));

    expect(screen.getByRole("heading", { name: "Order service" })).toBeTruthy();
    expect(screen.getByText("Design an order service.")).toBeTruthy();
    expect(screen.getByText("A shop takes orders.")).toBeTruthy();
    const current = screen.getByRole("listitem", { current: "step" });
    expect(current.textContent).toContain("Requirements");
    expect(current.textContent).toContain("5:00 left");
    expect(screen.queryByText("Plan coverage")).toBeNull();
  });

  it("marks_the_stage_of_the_newest_turn", () => {
    renderRoom(
      transcriptOf(
        "active",
        [turn({ stage: "requirements", answer: "Ten thousand orders." }), turn({ id: "turn-2", sequence: 2, stage: "high_level" })],
        { ...overrides, activeSeconds: 400 },
      ),
    );

    expect(screen.getByRole("listitem", { current: "step" }).textContent).toContain("High-level design");
  });

  beforeEach(() => window.localStorage.clear());

  const answersPath = `${interviewPath}/answers`;
  const boardNode = { id: "n1", label: "Web app", kind: "client" as const };
  const highLevel = () =>
    transcriptOf(
      "active",
      [
        turn({
          stage: "high_level",
          answer: "A first cut.",
          board: { version: 1, nodes: [boardNode], links: [] },
        }),
        turn({ id: "turn-2", sequence: 2, stage: "high_level" }),
      ],
      overrides,
    );
  const addComponent = (name: string) => {
    fireEvent.change(screen.getByLabelText("Component name"), { target: { value: name } });
    fireEvent.submit(screen.getByLabelText("Component name").closest("form")!);
  };
  const editor = () => within(screen.getByRole("region", { name: "Design board" }));
  const componentNames = () =>
    Array.from(editor().getByRole("list", { name: "Components" }).querySelectorAll("li"), (item) =>
      item.querySelector("span")!.textContent,
    );
  const sentBodies = () => requestBodies(answersPath) as unknown as { text: string; board?: { nodes: { label: string }[] } }[];
  const typeAnswer = (value: string) =>
    fireEvent.change(screen.getByLabelText("Your answer"), { target: { value } });

  it("shows_no_board_in_the_requirements_stage_or_a_standard_interview", () => {
    renderRoom(transcriptOf("active", [turn({ stage: "requirements" })], overrides));
    expect(screen.queryByRole("heading", { name: "Design board" })).toBeNull();
    cleanup();

    renderRoom(transcriptOf("active", [turn()]));
    expect(screen.queryByRole("heading", { name: "Design board" })).toBeNull();
  });

  it("starts_a_turn_with_the_board_of_the_previous_turn_and_keeps_its_draft_without_text", () => {
    renderRoom(highLevel());
    expect(componentNames()).toEqual(["Web app (Client)"]);
    addComponent("Orders API");
    cleanup();

    renderRoom(highLevel());

    expect((screen.getByLabelText("Your answer") as HTMLTextAreaElement).value).toBe("");
    expect(componentNames()).toEqual(["Web app (Client)", "Orders API (Service)"]);
  });

  it("sends_the_board_with_the_answer_and_starts_the_next_turn_with_it", async () => {
    const next = turn({ id: "turn-3", sequence: 3, stage: "high_level" });
    mockApi({
      [`POST ${answersPath}`]: () => envelope("active", next, overrides),
      // The read after the answer can fail; the board must not be lost with it.
      [`GET ${interviewPath}/transcript`]: () => {
        throw new ApiError(500, "Request failed with status 500.");
      },
    });
    renderRoom(highLevel());
    addComponent("Orders API");
    typeAnswer("Two parts.");
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    await waitFor(() => expect(screen.getByText(/Question 3/)).toBeTruthy());
    expect(sentBodies()[0].board!.nodes.map((node) => node.label)).toEqual(["Web app", "Orders API"]);
    expect(componentNames()).toEqual(["Web app (Client)", "Orders API (Service)"]);
  });

  it("keeps_the_answer_and_board_editable_after_a_400_on_the_board", async () => {
    let calls = 0;
    mockApi({
      [`POST ${answersPath}`]: () => {
        calls += 1;
        if (calls === 1) {
          throw new ApiError(400, "One or more validation errors occurred.", undefined, {
            board: ["The board is too large. Shorten labels or notes."],
          });
        }
        return envelope("active", turn({ id: "turn-3", sequence: 3, stage: "high_level" }), overrides);
      },
      [`GET ${interviewPath}/transcript`]: () => highLevel(),
    });
    renderRoom(highLevel());
    typeAnswer("Two parts.");
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    const message = await screen.findByText("The board is too large. Shorten labels or notes.");
    expect(message.getAttribute("role")).toBe("alert");
    await waitFor(() => expect(document.activeElement).toBe(message));
    expect((screen.getByLabelText("Your answer") as HTMLTextAreaElement).value).toBe("Two parts.");
    expect((screen.getByLabelText("Your answer") as HTMLTextAreaElement).disabled).toBe(false);
    expect((screen.getByLabelText("Component name") as HTMLInputElement).matches(":disabled")).toBe(false);
    expect(screen.queryByRole("button", { name: /Retry/ })).toBeNull();

    addComponent("Orders API");
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    await waitFor(() => expect(calls).toBe(2));
    expect(sentBodies()[1].text).toBe("Two parts.");
    expect(sentBodies()[1].board!.nodes.map((node) => node.label)).toEqual(["Web app", "Orders API"]);
    await waitFor(() => expect(screen.queryByText("The board is too large. Shorten labels or notes.")).toBeNull());
  });

  const typeMermaid = (value: string) => {
    fireEvent.click(screen.getByRole("tab", { name: "Mermaid" }));
    fireEvent.change(screen.getByLabelText("Mermaid text"), { target: { value } });
  };
  type SentBoard = { board: { mermaidText?: string; nodes: { label: string; kind: string }[] } };
  const answerAccepted = () =>
    mockApi({
      [`POST ${answersPath}`]: () => envelope("active", turn({ id: "turn-3", sequence: 3, stage: "high_level" }), overrides),
      [`GET ${interviewPath}/transcript`]: () => highLevel(),
    });

  it.each([
    ["flowchart LR\n  n1[Web app] --> q[Queue]", ["Web app", "Queue"], true],
    ["flowchart LR\n  subgraph x", ["Web app"], false],
  ])("reads_pending_mermaid_text_on_submit_%j", async (text, labels, sendsText) => {
    answerAccepted();
    renderRoom(highLevel());
    typeAnswer("Two parts.");
    typeMermaid(text);
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    await waitFor(() => expect(sentBodies()).toHaveLength(1));
    const { board } = sentBodies()[0] as unknown as SentBoard;
    expect(board.nodes.map((node) => node.label)).toEqual(labels);
    expect(board.mermaidText).toBe(sendsText ? text : undefined);
  });

  it("locks_the_text_box_and_editor_while_it_reads_the_text_on_submit", async () => {
    let finish!: () => void;
    mermaidParseMock.mockImplementationOnce(() => new Promise((resolve) => (finish = () => resolve(true))));
    answerAccepted();
    renderRoom(highLevel());
    typeAnswer("Two parts.");
    typeMermaid("flowchart LR\n  a");
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    await waitFor(() => expect((screen.getByLabelText("Your answer") as HTMLTextAreaElement).disabled).toBe(true));
    expect((screen.getByLabelText("Mermaid text") as HTMLTextAreaElement).disabled).toBe(true);
    expect(sentBodies()).toHaveLength(0);
    await act(async () => finish());
    await waitFor(() => expect(sentBodies()).toHaveLength(1));
  });

  it("keeps_a_set_kind_and_typed_text_after_a_reload", async () => {
    renderRoom(highLevel());
    fireEvent.change(screen.getByLabelText("Component name"), { target: { value: "Hot keys" } });
    fireEvent.change(screen.getByLabelText("Component type"), { target: { value: "cache" } });
    fireEvent.submit(screen.getByLabelText("Component name").closest("form")!);
    cleanup();

    renderRoom(highLevel());
    fireEvent.click(screen.getByRole("tab", { name: "Mermaid" }));
    const text = (screen.getByLabelText("Mermaid text") as HTMLTextAreaElement).value;
    fireEvent.change(screen.getByLabelText("Mermaid text"), { target: { value: `${text}\n  n2[(Hot keys)]\n  bad -->` } });
    cleanup();

    renderRoom(highLevel());
    fireEvent.click(screen.getByRole("tab", { name: "Mermaid" }));
    const stored = screen.getByLabelText("Mermaid text") as HTMLTextAreaElement;
    expect(stored.value).toContain("bad -->");
    fireEvent.change(stored, { target: { value: stored.value.replace("\n  bad -->", "") } });
    fireEvent.click(screen.getByRole("tab", { name: "List" }));

    await waitFor(() => expect(componentNames()).toEqual(["Web app (Client)", "Hot keys (Cache)"]));
  });

  const boardKey = "interview-board:interview-1:turn-2";

  it("removes_the_board_draft_once_the_answer_is_accepted", async () => {
    answerAccepted();
    renderRoom(highLevel());
    addComponent("Orders API");
    expect(window.localStorage.getItem(boardKey)).not.toBeNull();
    typeAnswer("Two parts.");
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    await waitFor(() => expect(window.localStorage.getItem(boardKey)).toBeNull());
  });

  it("removes_the_board_drafts_of_a_deleted_interview_only", async () => {
    mockApi({ [`DELETE ${interviewPath}`]: () => undefined });
    window.localStorage.setItem(boardKey, "{}");
    window.localStorage.setItem("interview-board:interview-2:turn-9", "{}");
    renderRoom(transcriptOf("ended", [turn({ answer: "A first cut.", answerId: "answer-1" })], overrides));

    fireEvent.click(screen.getByRole("button", { name: "Delete this interview" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Delete interview" }));

    await waitFor(() => expect(push).toHaveBeenCalledWith("/interviews"));
    expect(window.localStorage.getItem(boardKey)).toBeNull();
    expect(window.localStorage.getItem("interview-board:interview-2:turn-9")).toBe("{}");
  });

  it("sends_the_board_when_storage_refuses_the_draft", async () => {
    answerAccepted();
    const write = vi.spyOn(Storage.prototype, "setItem").mockImplementation(() => {
      throw new DOMException("full", "QuotaExceededError");
    });
    try {
      renderRoom(highLevel());
      typeAnswer("Two parts.");
      fireEvent.click(screen.getByRole("button", { name: "Send answer" }));
      await waitFor(() => expect(sentBodies()).toHaveLength(1));
    } finally {
      write.mockRestore();
    }
  });

  it("leaves_out_generated_mermaid_text_that_is_over_the_limit", async () => {
    answerAccepted();
    const nodes = Array.from({ length: 25 }, (_, index) => ({
      id: `n${index + 1}`,
      label: `${index + 1} `.padEnd(45, "a"),
      kind: "service" as const,
    }));
    const links = Array.from({ length: 50 }, (_, index) => ({
      from: nodes[index % 25].id,
      to: nodes[(index + 1) % 25].id,
      label: "b".repeat(40),
      mode: "sync" as const,
    }));
    renderRoom(
      transcriptOf(
        "active",
        [
          turn({ stage: "high_level", answer: "A first cut.", board: { version: 1, nodes, links } }),
          turn({ id: "turn-2", sequence: 2, stage: "high_level" }),
        ],
        overrides,
      ),
    );
    addComponent("Orders API");
    typeAnswer("Two parts.");
    fireEvent.click(screen.getByRole("tab", { name: "Mermaid" })); // Writes the text from the board.
    expect((screen.getByLabelText("Mermaid text") as HTMLTextAreaElement).value.length).toBeGreaterThan(4000);
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    await waitFor(() => expect(sentBodies()).toHaveLength(1));
    const { board } = sentBodies()[0] as unknown as SentBoard;
    expect(board.nodes).toHaveLength(26);
    expect(board.mermaidText).toBeUndefined();
  });

  it("shows_the_board_of_an_answered_turn_in_the_previous_questions", () => {
    renderRoom(highLevel());

    const previous = within(screen.getByRole("list", { name: "Transcript" }));
    expect(previous.getByRole("list", { name: "Components" }).textContent).toBe("Web app (Client)");
    expect(previous.queryByRole("button")).toBeNull();
  });

  it("keeps_plan_coverage_for_an_interview_with_no_format", () => {
    renderRoom(transcriptOf("active", [turn()]));

    expect(screen.getByText("Plan coverage")).toBeTruthy();
    expect(screen.queryByRole("listitem", { current: "step" })).toBeNull();
  });
});


// The opening question of a design round is a title, goal and context on their own lines.
const runOn = "Order service\n\nDesign an order service.";

it("keeps_the_line_breaks_of_a_question", () => {
  renderRoom(transcriptOf("active", [turn({ question: runOn, answer: "A cut." }), turn({ id: "turn-2", sequence: 2, question: runOn })]));

  const shown = screen.getAllByText((_, element) => element?.tagName === "P" && element.textContent === runOn);
  expect(shown.map((element) => element.classList.contains("whitespace-pre-line"))).toEqual([true, true]);
});
