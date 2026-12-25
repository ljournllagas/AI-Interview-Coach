// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import type { AiAccess } from "@/lib/api/client";
import { requestReportItemExplainer } from "@/lib/explainer/client";
import type { ReportExplainerItem } from "@/lib/explainer/types";

import { ReportItemExplainer, ReportSectionExplainer } from "./report-item-explainer";

vi.mock("@/lib/explainer/client", () => ({
  requestReportItemExplainer: vi.fn(),
}));

const requestMock = vi.mocked(requestReportItemExplainer);

const availableAccess: AiAccess = {
  keyState: "active",
  keySource: "personal",
  maskedKey: null,
  tier: "unknown",
  limitedMode: false,
  aiAvailable: true,
};

const missingKey: AiAccess = {
  keyState: "missing",
  keySource: "none",
  maskedKey: null,
  tier: null,
  limitedMode: true,
  aiAvailable: false,
};

const item: ReportExplainerItem = { itemKind: "stronger_answer", turnId: "t1" };
const sourceLabel = "question 1, stronger answer";
const toggleName = `Explain this (${sourceLabel})`;
const modeName = `Explain this simply for ${sourceLabel}`;

function renderToggle({
  aiAccess = availableAccess,
  consent = "current" as "never" | "current" | "outdated" | "withdrawn",
}: {
  aiAccess?: AiAccess;
  consent?: "never" | "current" | "outdated" | "withdrawn";
} = {}) {
  return render(
    <AiAccessProvider initialAiAccess={aiAccess} initialAiConsentState={consent}>
      <ReportItemExplainer interviewId="interview-1" item={item} sourceLabel={sourceLabel} />
    </AiAccessProvider>,
  );
}

beforeEach(() => {
  requestMock.mockReset();
  requestMock.mockResolvedValue({
    mode: "simpler",
    explanation: "x",
    citations: [{ kind: "report", sourceId: "report:priority:1", label: "Report: priority improvement 1" }],
  });
});

afterEach(() => {
  cleanup();
});

describe("ReportItemExplainer", () => {
  it("renders collapsed and makes no request", () => {
    renderToggle();

    const button = screen.getByRole("button", { name: toggleName });
    expect(button.getAttribute("aria-expanded")).toBe("false");
    expect(button.getAttribute("aria-controls")).toBeNull();
    expect(screen.queryByRole("button", { name: new RegExp(`^Explain this simply for`) })).toBeNull();
    expect(requestMock).not.toHaveBeenCalled();
    expect(button.parentElement?.className).toContain("print:hidden");
    expect(button.className).toContain("min-h-11");
    expect(button.className).toContain("text-primary");
    expect(button.className).not.toContain("border-border-control");
    expect(button.querySelector("svg")).toBeTruthy();
    expect(button.querySelector("svg")?.classList.contains("rotate-90")).toBe(false);
  });

  it("opens the controlled panel without making a request", () => {
    renderToggle();

    const button = screen.getByRole("button", { name: toggleName });
    fireEvent.click(button);

    expect(button.getAttribute("aria-expanded")).toBe("true");
    expect(button.querySelector("svg")?.classList.contains("rotate-90")).toBe(true);
    const panelId = button.getAttribute("aria-controls");
    expect(panelId).toBeTruthy();
    const panel = document.getElementById(panelId!);
    expect(panel).toBeTruthy();
    expect(panel?.querySelector(`button[aria-label="${modeName}"]`)).toBeTruthy();
    expect(requestMock).not.toHaveBeenCalled();
  });

  it("requests the selected report item for the chosen mode", async () => {
    renderToggle();

    fireEvent.click(screen.getByRole("button", { name: toggleName }));
    fireEvent.click(screen.getByRole("button", { name: modeName }));

    await waitFor(() => expect(requestMock).toHaveBeenCalledTimes(1));
    expect(requestMock).toHaveBeenCalledWith("interview-1", "simpler", item);
  });

  it("collapses the panel without making a request", () => {
    renderToggle();

    const button = screen.getByRole("button", { name: toggleName });
    fireEvent.click(button);
    fireEvent.click(button);

    expect(button.getAttribute("aria-expanded")).toBe("false");
    expect(button.getAttribute("aria-controls")).toBeNull();
    expect(screen.queryByRole("button", { name: modeName })).toBeNull();
    expect(requestMock).not.toHaveBeenCalled();
  });

  it("shows the AI unavailable notice and disables mode buttons when AI is unavailable", () => {
    renderToggle({ aiAccess: missingKey, consent: "outdated" });

    fireEvent.click(screen.getByRole("button", { name: toggleName }));

    const panelId = screen.getByRole("button", { name: toggleName }).getAttribute("aria-controls")!;
    const panel = document.getElementById(panelId)!;
    expect(panel.textContent).toContain("AI features need your own Gemini API key.");
    const addKey = screen.getByRole("link", { name: "Add Gemini API key" });
    expect(addKey.getAttribute("href")).toBe("/settings#gemini-key");
    expect(screen.queryByRole("link", { name: "Review AI consent" })).toBeNull();
    const modeButton = screen.getByRole("button", { name: modeName }) as HTMLButtonElement;
    expect(modeButton.disabled).toBe(true);
  });

  it("links a consent-only compact notice to privacy settings and disables mode buttons", () => {
    renderToggle({
      aiAccess: { ...availableAccess, aiAvailable: false },
      consent: "outdated",
    });

    fireEvent.click(screen.getByRole("button", { name: toggleName }));

    const panelId = screen.getByRole("button", { name: toggleName }).getAttribute("aria-controls")!;
    const panel = document.getElementById(panelId)!;
    expect(panel.textContent).toContain("The AI privacy notice was updated.");
    const review = screen.getByRole("link", { name: "Review AI consent" });
    expect(review.getAttribute("href")).toBe("/settings#privacy");
    expect(screen.queryByRole("link", { name: "Add Gemini API key" })).toBeNull();
    const modeButton = screen.getByRole("button", { name: modeName }) as HTMLButtonElement;
    expect(modeButton.disabled).toBe(true);
  });
});

describe("ReportSectionExplainer", () => {
  const choices = [
    {
      key: "improvement-0",
      label: "Improvement 1",
      item: { itemKind: "turn_improvement", turnId: "t1", itemIndex: 0 } as ReportExplainerItem,
      sourceLabel: "question 1, improvement 1",
    },
    { key: "stronger-answer", label: "Stronger answer", item, sourceLabel },
  ];

  function renderSection(list = choices) {
    return render(
      <AiAccessProvider initialAiAccess={availableAccess} initialAiConsentState="current">
        <ReportSectionExplainer interviewId="interview-1" sectionLabel="question 1" choices={list} />
      </AiAccessProvider>,
    );
  }

  it("renders_nothing_without_choices", () => {
    const { container } = renderSection([]);
    expect(container.textContent).toBe("");
  });

  it("keeps_the_item_toggle_for_a_single_choice", () => {
    renderSection([choices[1]]);
    expect(screen.getByRole("button", { name: toggleName })).toBeTruthy();
    expect(screen.queryByLabelText("What to explain")).toBeNull();
  });

  it("resets_the_explanation_when_the_learner_picks_another_item", async () => {
    requestMock.mockResolvedValue({ explanation: "First.", citations: [] } as never);
    renderSection();

    const toggle = screen.getByRole("button", { name: "Explain this (question 1)" });
    expect(toggle.getAttribute("aria-expanded")).toBe("false");
    fireEvent.click(toggle);
    expect(toggle.getAttribute("aria-expanded")).toBe("true");
    fireEvent.click(
      screen.getByRole("button", { name: "Explain this simply for question 1, improvement 1" }),
    );
    await waitFor(() => expect(screen.getByText("First.")).toBeTruthy());
    expect(requestMock).toHaveBeenLastCalledWith("interview-1", "simpler", choices[0].item);

    fireEvent.change(screen.getByLabelText("What to explain"), {
      target: { value: "stronger-answer" },
    });
    expect(screen.queryByText("First.")).toBeNull();
    expect(screen.getByRole("button", { name: modeName })).toBeTruthy();
  });
});
