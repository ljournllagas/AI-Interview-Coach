// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { takeArrival } from "@/lib/arrival";
import { BANNED_WORDS } from "@/lib/certificates/texts";
import { formatManilaDateTime } from "@/lib/dates";
import type { KnowledgeCheckStatusView } from "@/lib/knowledge-check/types";

import { KnowledgeCheckPart } from "./knowledge-check-part";

const push = vi.fn();
const refresh = vi.fn();
vi.mock("next/navigation", () => ({ useRouter: () => ({ push, refresh }) }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const last = (correctCount: number) => ({
  id: "last-1",
  correctCount,
  passed: correctCount >= 24,
  submittedAt: "2026-12-30T00:00:00Z",
});

const status = (overrides: Partial<KnowledgeCheckStatusView> = {}): KnowledgeCheckStatusView => ({
  offered: true,
  state: "not_started",
  openAttempt: null,
  lastAttempt: null,
  nextAttemptAt: null,
  ...overrides,
});

const at = "2026-12-31T00:00:00Z";

const states: Record<string, KnowledgeCheckStatusView> = {
  not_started: status(),
  in_progress: status({ state: "in_progress", openAttempt: { id: "open-1", answered: 12 } }),
  waiting: status({ state: "waiting", lastAttempt: last(20), nextAttemptAt: at }),
  retry: status({ state: "waiting", lastAttempt: last(20) }),
  passed: status({ state: "passed", lastAttempt: last(26) }),
  created: status({ state: "created", lastAttempt: last(26) }),
  off: status({ offered: false, lastAttempt: last(20), state: "waiting" }),
  off_without_attempt: status({ offered: false }),
};

const show = (value: KnowledgeCheckStatusView) =>
  render(<KnowledgeCheckPart profileKey="data-engineer" status={value} />);
const text = () => document.body.textContent ?? "";
const buttons = () => screen.queryAllByRole("button").map((button) => button.textContent);
const links = () =>
  screen.queryAllByRole("link").map((link) => [link.textContent, link.getAttribute("href")]);
const press = (name: string) => fireEvent.click(screen.getByRole("button", { name }));

beforeEach(() => {
  apiFetchMock.mockReset();
  push.mockReset();
  refresh.mockReset();
});

afterEach(cleanup);

const seeAnswers = ["See your answers", "/certificates/attempts/last-1"];

describe("KnowledgeCheckPart", () => {
  it("offers a start with a closed part that says how it is earned", () => {
    show(states.not_started);

    expect(screen.getByRole("heading", { name: "Knowledge Check" })).toBeTruthy();
    expect(text()).toContain(
      "Answer 30 questions. Get 24 right to earn a certificate. You do not need an AI key.",
    );
    expect(buttons()).toEqual(["Start the Knowledge Check"]);
    const details = screen.getByText("How this is earned").closest("details")!;
    expect(details.open).toBe(false);
    expect(details.textContent).toContain("You need 24 of 30 to pass.");
  });

  it("continues an open attempt", () => {
    show(states.in_progress);

    expect(text()).toContain("12 of 30 answered.");
    expect(links()).toEqual([["Continue", "/certificates/attempts/open-1"]]);
    expect(buttons()).toEqual([]);
  });

  it("gives the time of the next try", () => {
    show(states.waiting);

    expect(text()).toContain(`You got 20 of 30. You can try again after ${formatManilaDateTime(at)}.`);
    expect(links()).toEqual([seeAnswers]);
    expect(buttons()).toEqual([]);
  });

  it("offers a new try when the wait is over", () => {
    show(states.retry);

    expect(text()).toContain("You got 20 of 30.");
    expect(text()).not.toContain("You can try again after");
    expect(buttons()).toEqual(["Try again"]);
    expect(links()).toEqual([seeAnswers]);
  });

  it("offers a certificate after a pass", () => {
    show(states.passed);

    expect(text()).toContain("You passed with 26 of 30.");
    expect(buttons()).toEqual(["Create my certificate"]);
    expect(links()).toEqual([seeAnswers]);
  });

  it("shows only the answers when the certificate exists", () => {
    show(states.created);

    expect(text()).not.toContain("26 of 30");
    expect(buttons()).toEqual([]);
    expect(links()).toEqual([seeAnswers]);
  });

  it("shows only the answers when the check is not offered", () => {
    show(states.off);

    expect(links()).toEqual([seeAnswers]);
    expect(buttons()).toEqual([]);
    expect(screen.queryByText("How this is earned")).toBeNull();
    expect(text()).not.toContain("20 of 30");
  });

  it("is absent when the check is not offered and no attempt was submitted", () => {
    const { container } = show(states.off_without_attempt);

    expect(container.innerHTML).toBe("");
  });

  it.each([
    ["not_started", "Start the Knowledge Check"],
    ["retry", "Try again"],
  ])("starts an attempt from %s and opens it", async (state, name) => {
    apiFetchMock.mockResolvedValue({ id: "new-1" } as never);
    show(states[state]);
    press(name);

    await vi.waitFor(() => expect(push).toHaveBeenCalledWith("/certificates/attempts/new-1"));
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/knowledge-checks/data-engineer/attempts", {
      method: "POST",
    });
  });

  it("says that a start failed", async () => {
    apiFetchMock.mockRejectedValue(new Error("offline"));
    show(states.not_started);
    press("Start the Knowledge Check");

    expect((await screen.findByRole("alert")).textContent).toBe(
      "Couldn't start the Knowledge Check. Try again.",
    );
    expect(refresh).not.toHaveBeenCalled();
    expect(push).not.toHaveBeenCalled();
  });

  it("loads the state again when the server refuses the start", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(409, "Wait.", "KNOWLEDGE_CHECK_WAIT"));
    show(states.retry);
    press("Try again");

    await vi.waitFor(() => expect(refresh).toHaveBeenCalled());
  });

  it("asks for a name, creates the certificate and opens it", async () => {
    apiFetchMock.mockResolvedValue({ id: "c9" } as never);
    show(states.passed);
    press("Create my certificate");
    fireEvent.change(screen.getByLabelText("Your name, as you want it on the certificate."), {
      target: { value: "Ada" },
    });
    press("Create my certificate");

    await vi.waitFor(() => expect(push).toHaveBeenCalledWith("/certificates/c9"));
    expect(takeArrival("/certificates/c9")).toBe(true);
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/certificates", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        kind: "knowledge_check",
        careerProfileKey: "data-engineer",
        holderName: "Ada",
      }),
    });
  });

  it("uses no banned word in any state", () => {
    for (const value of Object.values(states)) {
      show(value);
      for (const word of BANNED_WORDS) expect(text().toLowerCase()).not.toContain(word);
      cleanup();
    }
  });
});
