// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import type { TurnHint } from "@/lib/interviews/types";

import { HintExchange, LearningHintPanel } from "./learning-hints";

function hint(overrides: Partial<TurnHint> = {}): TurnHint {
  return {
    id: "hint-1",
    hintId: "request-1",
    level: 1,
    text: "Consider what happens when a retry runs twice.",
    createdAt: "2026-12-21T00:00:00Z",
    ...overrides,
  };
}

const emptyCopy =
  "You can ask for up to 3 hints per question. Scores stay hidden until the report.";

function renderPanel(
  overrides: Partial<React.ComponentProps<typeof LearningHintPanel>> = {},
) {
  const onRequest = vi.fn();
  const onRetry = vi.fn();
  const props = {
    hints: [] as TurnHint[],
    busy: false,
    error: null as string | null,
    onRequest,
    onRetry,
    ...overrides,
  };
  const view = render(<LearningHintPanel {...props} />);
  return { ...view, onRequest, onRetry };
}

afterEach(cleanup);

describe("LearningHintPanel", () => {
  it("renders a non-heading label, the empty helper and the first action", () => {
    const { onRequest } = renderPanel();

    const region = screen.getByRole("region", { name: "Learning hints" });
    const label = screen.getByText("Learning hints");
    expect(region.contains(label)).toBe(true);
    expect(screen.queryByRole("heading", { name: "Learning hints" })).toBeNull();
    expect(label.tagName).not.toBe("H2");
    expect(label.tagName).not.toBe("H3");
    expect(screen.getByText(emptyCopy)).toBeTruthy();
    expect(screen.queryByText(/hints used/)).toBeNull();

    const button = screen.getByRole("button", { name: "Give me a hint" });
    fireEvent.click(button);
    expect(onRequest).toHaveBeenCalledTimes(1);
  });

  it("lists stored hints with tier labels, plain text and the used count", () => {
    const { rerender } = render(
      <LearningHintPanel
        hints={[hint({ text: "Line one.\nLine two." })]}
        busy={false}
        error={null}
        onRequest={vi.fn()}
        onRetry={vi.fn()}
      />,
    );

    expect(screen.getByText("Nudge")).toBeTruthy();
    const text = screen.getByText(/Line one\./);
    expect(text.textContent).toBe("Line one.\nLine two.");
    expect(text.className).toContain("whitespace-pre-wrap");
    expect(text.className).toContain("break-words");
    expect(screen.getByText("1 of 3 hints used")).toBeTruthy();
    expect(screen.queryByText(emptyCopy)).toBeNull();
    expect(screen.getByRole("button", { name: "Explain the concept" })).toBeTruthy();

    rerender(
      <LearningHintPanel
        hints={[
          hint(),
          hint({ id: "hint-2", level: 2, text: "Think about idempotency." }),
          hint({ id: "hint-3", level: 3, text: "Outline a strong answer." }),
        ]}
        busy={false}
        error={null}
        onRequest={vi.fn()}
        onRetry={vi.fn()}
      />,
    );

    expect(screen.getByText("Concept reminder")).toBeTruthy();
    expect(screen.getByText("Worked example")).toBeTruthy();
    expect(screen.getByText("3 of 3 hints used")).toBeTruthy();
    expect(screen.queryByRole("button", { name: /hint|concept|example/i })).toBeNull();
    expect(screen.getByText("All 3 hints used for this question.")).toBeTruthy();
  });

  it("progression_relabels_the_action_and_moves_focus_to_the_cap_status", () => {
    const two = [
      hint(),
      hint({ id: "hint-2", level: 2, text: "Second." }),
    ];
    const three = [...two, hint({ id: "hint-3", level: 3, text: "Third." })];
    const { rerender } = render(
      <LearningHintPanel
        hints={[hint()]}
        busy={false}
        error={null}
        onRequest={vi.fn()}
        onRetry={vi.fn()}
      />,
    );
    expect(screen.getByRole("button", { name: "Explain the concept" })).toBeTruthy();

    rerender(
      <LearningHintPanel
        hints={two}
        busy={false}
        error={null}
        onRequest={vi.fn()}
        onRetry={vi.fn()}
      />,
    );
    expect(screen.getByRole("button", { name: "Show a worked example" })).toBeTruthy();

    rerender(
      <LearningHintPanel
        hints={three}
        busy={false}
        error={null}
        onRequest={vi.fn()}
        onRetry={vi.fn()}
      />,
    );
    const status = screen.getByRole("status");
    expect(status.textContent).toBe("All 3 hints used for this question.");
    expect(document.activeElement).toBe(status);
  });

  it("shows the loading label, aria-busy and a disabled trigger while in flight", () => {
    const { rerender } = renderPanel({ busy: true });

    const trigger = screen.getByRole("button", { name: "Getting a hint…" });
    expect(trigger.hasAttribute("disabled")).toBe(true);
    expect(trigger.getAttribute("aria-busy")).toBe("true");
    const status = screen.getByRole("status");
    expect(status.textContent).toBe("Getting a hint…");
    expect(status.getAttribute("aria-busy")).toBe("true");

    rerender(
      <LearningHintPanel
        hints={[hint()]}
        busy
        error={null}
        onRequest={vi.fn()}
        onRetry={vi.fn()}
      />,
    );
    expect(screen.getByRole("button", { name: "Explaining the concept…" })).toBeTruthy();

    rerender(
      <LearningHintPanel
        hints={[hint(), hint({ id: "hint-2", level: 2, text: "Second." })]}
        busy
        error={null}
        onRequest={vi.fn()}
        onRetry={vi.fn()}
      />,
    );
    expect(screen.getByRole("button", { name: "Preparing an example…" })).toBeTruthy();
  });

  it("shows an error alert and retry, and disables the trigger while disabled", () => {
    const { onRetry, onRequest } = renderPanel({
      error: "Couldn't get a hint. Try again.",
      disabled: true,
    });

    const alert = screen.getByRole("alert");
    expect(alert.textContent).toBe("Couldn't get a hint. Try again.");
    const trigger = screen.getByRole("button", { name: "Give me a hint" });
    expect(trigger.hasAttribute("disabled")).toBe(true);
    fireEvent.click(trigger);
    expect(onRequest).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    expect(onRetry).toHaveBeenCalledTimes(1);
  });

  it("explains an AI block on the disabled trigger via aria-describedby", () => {
    renderPanel({ aiBlocked: true });

    const trigger = screen.getByRole("button", { name: "Give me a hint" });
    expect(trigger.hasAttribute("disabled")).toBe(true);
    const describedBy = trigger.getAttribute("aria-describedby");
    expect(describedBy).toBeTruthy();
    const reason = document.getElementById(describedBy!);
    expect(reason?.textContent).toBe(
      "Add a Gemini API key or review AI consent to get hints.",
    );
  });

  it("renders only hint text and tier labels in HintExchange", () => {
    render(
      <HintExchange
        hints={[
          hint({ level: 2, text: "Think about <b>raw</b> text." }),
        ]}
      />,
    );

    expect(screen.getByText("Concept reminder")).toBeTruthy();
    expect(screen.getByText("Think about <b>raw</b> text.")).toBeTruthy();
    expect(document.querySelector("b")).toBeNull();
    expect(screen.queryByText(/rubric|dimension/i)).toBeNull();
  });
});
