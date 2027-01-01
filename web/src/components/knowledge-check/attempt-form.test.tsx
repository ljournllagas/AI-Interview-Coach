// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { takeArrival } from "@/lib/arrival";
import { BANNED_WORDS } from "@/lib/certificates/texts";
import type { KnowledgeCheckAttemptView } from "@/lib/knowledge-check/types";

import { AttemptForm } from "./attempt-form";

const refresh = vi.fn();
// One object, as in Next: the form depends on the router.
const router = { refresh };
vi.mock("next/navigation", () => ({ useRouter: () => router }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const attempt = (answered = 0): KnowledgeCheckAttemptView => ({
  id: "a1",
  careerProfileKey: "data-engineer",
  profileName: "Data Engineer",
  offered: true,
  submittedAt: null,
  questions: Array.from({ length: 30 }, (_, index) => ({
    id: `q-${index + 1}`,
    competencyName: "SQL",
    text: `Question ${index + 1}?`,
    options: ["Alpha", "Beta", "Gamma", "Delta"].map((option) => `${option} ${index + 1}`),
  })),
  answers: Object.fromEntries(
    Array.from({ length: answered }, (_, index) => [`q-${index + 1}`, 0]),
  ),
  result: null,
});

/** What the server answers when the form reads the attempt. */
let served: KnowledgeCheckAttemptView;
/** Renders and lets the read of the saved answers finish. */
const show = async (answered = 0) => {
  served = attempt(answered);
  const view = render(<AttemptForm attempt={attempt(answered)} />);
  await act(async () => {});
  return view;
};
const choose = (name: string) => fireEvent.click(screen.getByRole("radio", { name }));
const submit = () => fireEvent.click(screen.getByRole("button", { name: "Submit" }));
/** The saves and submits: the form also reads the attempt when it mounts. */
const writes = () => apiFetchMock.mock.calls.filter(([, init]) => init);
const pending = () => new Promise<never>(() => {});
const radio = (name: string) => screen.getByRole<HTMLInputElement>("radio", { name });

beforeEach(() => {
  apiFetchMock.mockReset();
  apiFetchMock.mockImplementation((_path, init) => Promise.resolve((init ? undefined : served) as never));
  refresh.mockReset();
});

afterEach(cleanup);

describe("AttemptForm", () => {
  it("shows backtick spans of a question and an option as code", async () => {
    const coded = attempt();
    coded.questions[0] = {
      ...coded.questions[0]!,
      text: "Why avoid `async void`?",
      options: ["`Task` is awaitable", "Beta 1", "Gamma 1", "Delta 1"],
    };
    const { container } = render(<AttemptForm attempt={coded} />);

    expect([...container.querySelectorAll("code")].map((code) => code.textContent)).toEqual([
      "async void",
      "Task",
    ]);
    expect(radio("Task is awaitable")).toBeTruthy();
    expect(container.textContent).not.toContain("`");
  });

  it("shows 30 groups and does not submit until each has a choice", async () => {
    await show();

    expect(screen.getAllByRole("group")).toHaveLength(30);
    expect(screen.getByText("0 of 30 answered")).toBeTruthy();
    expect(screen.getByText("Answer 30 more to submit.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Submit" }).getAttribute("aria-disabled")).toBe("true");
    submit();

    expect(writes()).toHaveLength(0);
  });

  it("saves a choice and counts it", async () => {
    await show();
    choose("Gamma 1");

    expect(screen.getByText("1 of 30 answered")).toBeTruthy();
    await vi.waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/knowledge-check-attempts/a1/answers/q-1", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ option: 2 }),
      }),
    );
  });

  it("starts from the saved answers", async () => {
    await show(2);

    expect(screen.getByText("2 of 30 answered")).toBeTruthy();
    expect(radio("Alpha 2").checked).toBe(true);
  });

  it("shows the answers that the server holds when the page data is old", async () => {
    apiFetchMock.mockResolvedValueOnce(attempt(3) as never);
    await show();

    expect(await screen.findByText("3 of 30 answered")).toBeTruthy();
    expect(radio("Alpha 3").checked).toBe(true);
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/knowledge-check-attempts/a1");
  });

  it("keeps a choice made before the server's answers arrive", async () => {
    let arrive: (latest: KnowledgeCheckAttemptView) => void = () => {};
    apiFetchMock.mockReturnValueOnce(
      new Promise<KnowledgeCheckAttemptView>((resolve) => (arrive = resolve)) as Promise<never>,
    );
    await show();
    choose("Beta 1");
    await act(async () => arrive(attempt(2)));

    expect(radio("Beta 1").checked).toBe(true);
    expect(radio("Alpha 2").checked).toBe(true);
  });

  it.each([{ submittedAt: "2026-12-30T00:00:00Z" }, { offered: false }])(
    "loads the attempt again when the server no longer holds it open: %o",
    async (closed) => {
      apiFetchMock.mockResolvedValueOnce({ ...attempt(), ...closed } as never);
      await show();

      expect(refresh).toHaveBeenCalled();
    },
  );

  it("does not submit before the saved answers have arrived", async () => {
    apiFetchMock.mockReturnValueOnce(pending());
    await show(30);
    submit();

    expect(screen.getByRole("button", { name: "Submit" }).getAttribute("aria-disabled")).toBe("true");
    expect(writes()).toHaveLength(0);
  });

  it("says that the saved answers did not load, and reads them again", async () => {
    apiFetchMock.mockRejectedValueOnce(new Error("offline"));
    await show(30);
    submit();

    expect(screen.getByRole("alert").textContent).toBe(
      "Your saved answers did not load. Try again before you submit.",
    );
    expect(writes()).toHaveLength(0);
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    await act(async () => {});

    expect(screen.queryByRole("alert")).toBeNull();
    submit();
    expect(writes()).toHaveLength(1);
  });

  it("waits for a save that is still running before it reads the saved answers", async () => {
    let stored: () => void = () => {};
    const first = await show();
    apiFetchMock.mockReturnValueOnce(new Promise<never>((resolve) => (stored = resolve as () => void)));
    choose("Alpha 1");
    await act(async () => {});
    first.unmount();
    apiFetchMock.mockClear();
    await show(1);

    expect(apiFetchMock).not.toHaveBeenCalled();
    await act(async () => stored());
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/knowledge-check-attempts/a1");
  });

  it("keeps a choice whose save failed, says so, and still submits it", async () => {
    await show(29);
    apiFetchMock.mockRejectedValueOnce(new Error("offline"));
    choose("Delta 30");

    expect((await screen.findByRole("alert")).textContent).toBe(
      "Your answer was not saved. Submit still sends it.",
    );
    expect(radio("Delta 30").checked).toBe(true);
    submit();

    await vi.waitFor(() => expect(refresh).toHaveBeenCalled());
    const [path, init] = writes()[1];
    expect(path).toBe("/api/v1/knowledge-check-attempts/a1/submit");
    expect(init?.method).toBe("POST");
    const { answers } = JSON.parse(init?.body as string);
    expect(answers).toHaveLength(30);
    expect(answers[0]).toEqual({ questionId: "q-1", option: 0 });
    expect(answers[29]).toEqual({ questionId: "q-30", option: 3 });
    expect(takeArrival("/certificates/attempts/a1")).toBe(true);
  });

  it("sends the saves of one question one after another", async () => {
    let first: () => void = () => {};
    await show();
    apiFetchMock.mockReturnValueOnce(new Promise<never>((resolve) => (first = resolve as () => void)));
    choose("Alpha 1");
    choose("Beta 1");
    await act(async () => {});

    expect(writes()).toHaveLength(1);
    await act(async () => first());
    expect(writes()).toHaveLength(2);
    expect(writes()[1][1]?.body).toBe(JSON.stringify({ option: 1 }));
  });

  it("loads the attempt again when a save finds it submitted", async () => {
    await show();
    apiFetchMock.mockRejectedValue(new ApiError(409, "Submitted.", "KNOWLEDGE_CHECK_SUBMITTED"));
    choose("Alpha 1");

    await vi.waitFor(() => expect(refresh).toHaveBeenCalled());
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("loads the attempt again when a submit finds it not offered", async () => {
    await show(30);
    apiFetchMock.mockRejectedValue(new ApiError(409, "Off.", "KNOWLEDGE_CHECK_NOT_OFFERED"));
    submit();

    await vi.waitFor(() => expect(refresh).toHaveBeenCalled());
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("keeps the choices when a submit fails", async () => {
    await show(30);
    apiFetchMock.mockRejectedValue(new ApiError(500, "Boom"));
    submit();

    expect((await screen.findByRole("alert")).textContent).toBe(
      "Your answers were not submitted. Try again.",
    );
    expect(radio("Alpha 30").checked).toBe(true);
    expect(refresh).not.toHaveBeenCalled();
  });

  it("uses no banned word", async () => {
    const { container } = await show();
    const shown = (container.textContent ?? "").toLowerCase();

    for (const word of BANNED_WORDS) expect(shown).not.toContain(word);
  });
});
