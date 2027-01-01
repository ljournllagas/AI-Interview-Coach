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
vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh }) }));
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

const show = (answered = 0) => render(<AttemptForm attempt={attempt(answered)} />);
const choose = (name: string) => fireEvent.click(screen.getByRole("radio", { name }));
const submit = () => fireEvent.click(screen.getByRole("button", { name: "Submit" }));
const radio = (name: string) => screen.getByRole<HTMLInputElement>("radio", { name });

beforeEach(() => {
  apiFetchMock.mockReset();
  apiFetchMock.mockResolvedValue(undefined as never);
  refresh.mockReset();
});

afterEach(cleanup);

describe("AttemptForm", () => {
  it("shows backtick spans of a question and an option as code", () => {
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

  it("shows 30 groups and does not submit until each has a choice", () => {
    show();

    expect(screen.getAllByRole("group")).toHaveLength(30);
    expect(screen.getByText("0 of 30 answered")).toBeTruthy();
    expect(screen.getByText("Answer 30 more to submit.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Submit" }).getAttribute("aria-disabled")).toBe("true");
    submit();

    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("saves a choice and counts it", async () => {
    show();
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

  it("starts from the saved answers", () => {
    show(2);

    expect(screen.getByText("2 of 30 answered")).toBeTruthy();
    expect(radio("Alpha 2").checked).toBe(true);
  });

  it("keeps a choice whose save failed, says so, and still submits it", async () => {
    apiFetchMock.mockRejectedValueOnce(new Error("offline"));
    show(29);
    choose("Delta 30");

    expect((await screen.findByRole("alert")).textContent).toBe(
      "Your answer was not saved. Submit still sends it.",
    );
    expect(radio("Delta 30").checked).toBe(true);
    submit();

    await vi.waitFor(() => expect(refresh).toHaveBeenCalled());
    const [path, init] = apiFetchMock.mock.calls[1];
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
    apiFetchMock.mockReturnValueOnce(new Promise<never>((resolve) => (first = resolve as () => void)));
    show();
    choose("Alpha 1");
    choose("Beta 1");
    await act(async () => {});

    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    await act(async () => first());
    expect(apiFetchMock).toHaveBeenCalledTimes(2);
    expect(apiFetchMock.mock.calls[1][1]?.body).toBe(JSON.stringify({ option: 1 }));
  });

  it("loads the attempt again when a save finds it submitted", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(409, "Submitted.", "KNOWLEDGE_CHECK_SUBMITTED"));
    show();
    choose("Alpha 1");

    await vi.waitFor(() => expect(refresh).toHaveBeenCalled());
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("loads the attempt again when a submit finds it not offered", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(409, "Off.", "KNOWLEDGE_CHECK_NOT_OFFERED"));
    show(30);
    submit();

    await vi.waitFor(() => expect(refresh).toHaveBeenCalled());
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("keeps the choices when a submit fails", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(500, "Boom"));
    show(30);
    submit();

    expect((await screen.findByRole("alert")).textContent).toBe(
      "Your answers were not submitted. Try again.",
    );
    expect(radio("Alpha 30").checked).toBe(true);
    expect(refresh).not.toHaveBeenCalled();
  });

  it("uses no banned word", () => {
    const { container } = show();
    const shown = (container.textContent ?? "").toLowerCase();

    for (const word of BANNED_WORDS) expect(shown).not.toContain(word);
  });
});
