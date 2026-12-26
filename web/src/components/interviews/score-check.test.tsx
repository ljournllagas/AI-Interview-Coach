// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { ScoreCheck } from "@/lib/interviews/types";

import { ScoreCheckSection } from "./score-check";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

function dimension(key: string, displayName: string, score: number | null) {
  return { key, displayName, score, assessed: score !== null, evidence: "" };
}

function check(overrides: Partial<ScoreCheck> = {}): ScoreCheck {
  return {
    turnId: "t1",
    reason: "too_low",
    first: {
      dimensions: [dimension("depth", "Depth", 4), dimension("clarity", "Clarity", null)],
      strengths: [],
      weaknesses: [],
      overall: 4,
    },
    second: {
      dimensions: [dimension("depth", "Depth", 8), dimension("clarity", "Clarity", 6)],
      strengths: ["New strength"],
      weaknesses: ["New weakness"],
      overall: 8,
    },
    agreement: "differ",
    createdAt: "2026-12-26T00:00:00Z",
    firstCheckOutdated: false,
    ...overrides,
  };
}

function section(props: Partial<Parameters<typeof ScoreCheckSection>[0]> = {}) {
  return (
    <ScoreCheckSection
      interviewId="i1"
      turnId="t1"
      answer="My stored answer."
      scoreCheck={null}
      firstCheckOutdated={false}
      aiBlocked={false}
      {...props}
    />
  );
}

const open = () => fireEvent.click(screen.getByRole("button", { name: "Check this score again" }));
const send = () => screen.getByRole("button", { name: /^(Send|Confirm and send|Try again)$/ });
const choose = (name: string) => fireEvent.click(screen.getByRole("radio", { name }));
const sentBody = () => JSON.parse(String(apiFetchMock.mock.calls[0][1]?.body));

beforeEach(() => {
  apiFetchMock.mockReset();
});
afterEach(cleanup);

describe("score check", () => {
  it("R12 asks for one of four reasons and sends nothing without one", () => {
    render(section());
    open();

    expect(screen.getAllByRole("radio").map((radio) => radio.parentElement?.textContent)).toEqual([
      "The score is too low",
      "The score is too high",
      "This is not what I said",
      "Another reason",
    ]);
    fireEvent.click(send());
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("R13 shows the stored answer and needs a second click", async () => {
    apiFetchMock.mockResolvedValue(check());
    render(section());
    open();
    choose("This is not what I said");

    expect(screen.getByText("My stored answer.")).toBeTruthy();
    expect(screen.getByText("The score uses this text.")).toBeTruthy();
    fireEvent.click(send());
    expect(apiFetchMock).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole("button", { name: "Confirm and send" }));

    await screen.findByRole("table");
    expect(apiFetchMock.mock.calls[0][0]).toBe("/api/v1/interviews/i1/turns/t1/score-checks");
    expect(sentBody()).toEqual({ reason: "not_what_i_said" });
  });

  it("R14 replaces the action with both scores and the new points", async () => {
    apiFetchMock.mockResolvedValue(check({ firstCheckOutdated: true }));
    render(section());
    open();
    choose("The score is too low");
    fireEvent.click(send());

    const table = await screen.findByRole("table");
    const clarity = within(table).getByRole("rowheader", { name: "Clarity" }).closest("tr")!;
    expect(within(clarity).getByText("Not assessed")).toBeTruthy();
    expect(within(clarity).getByText("6.0")).toBeTruthy();
    expect(screen.getByText("New strength")).toBeTruthy();
    expect(screen.getByText("New weakness")).toBeTruthy();
    expect(screen.getByText("The first check used an older version.")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Check this score again" })).toBeNull();
  });

  it.each([
    ["agree", "Both checks agree."],
    ["differ", "The two checks do not agree. Trust this score less."],
    ["not_comparable", "These checks cannot be compared."],
  ] as const)("R14 says %s in words", (agreement, sentence) => {
    render(section({ scoreCheck: check({ agreement }) }));

    expect(screen.getByText(sentence)).toBeTruthy();
    expect(screen.queryByText("The first check used an older version.")).toBeNull();
  });

  it("R15 marks a stored check of an older version", () => {
    render(section({ scoreCheck: check(), firstCheckOutdated: true }));

    expect(screen.getByText("The first check used an older version.")).toBeTruthy();
  });

  it("R17 keeps the reason after a failure and offers Try again", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(502, "The check failed.", "AI_FAILED"));
    render(section());
    open();
    choose("The score is too high");
    fireEvent.click(send());

    expect((await screen.findByRole("alert")).textContent).toBe("The check failed.");
    expect(screen.getByRole("button", { name: "Try again" })).toBeTruthy();
    expect(
      (screen.getByRole("radio", { name: "The score is too high" }) as HTMLInputElement).checked,
    ).toBe(true);
  });

  it("R17 drops the old error when the reason changes, so the confirm step shows", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(502, "The check failed.", "AI_FAILED"));
    render(section());
    open();
    choose("The score is too high");
    fireEvent.click(send());
    await screen.findByRole("alert");

    choose("This is not what I said");

    expect(screen.queryByRole("alert")).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Send" }));
    expect(screen.getByRole("button", { name: "Confirm and send" })).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
  });

  it("R17 disables the action without a key and links to settings", () => {
    render(
      <AiAccessProvider
        initialAiAccess={{
          keyState: "missing",
          keySource: "none",
          maskedKey: null,
          tier: null,
          limitedMode: true,
          aiAvailable: false,
        }}
        initialAiConsentState="current"
      >
        {section({ aiBlocked: true })}
      </AiAccessProvider>,
    );

    expect(
      (screen.getByRole("button", { name: "Check this score again" }) as HTMLButtonElement)
        .disabled,
    ).toBe(true);
    expect(screen.getByRole("link").getAttribute("href")).toBe("/settings#gemini-key");
  });
});
