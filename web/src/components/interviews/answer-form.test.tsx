// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { useState } from "react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { AnswerForm } from "./answer-form";

function Harness({
  busy = false,
  onSubmit = vi.fn(),
}: {
  busy?: boolean;
  onSubmit?: () => void;
}) {
  const [value, setValue] = useState("");

  return <AnswerForm value={value} onChange={setValue} onSubmit={onSubmit} busy={busy} />;
}

afterEach(cleanup);

describe("AnswerForm", () => {
  it("keeps_the_repeated_save_time_out_of_the_live_region", () => {
    const { rerender } = render(
      <AnswerForm
        value="An answer"
        onChange={vi.fn()}
        onSubmit={vi.fn()}
        busy={false}
        savedAt={null}
      />,
    );

    const status = screen.getByRole("status");
    expect(status.textContent).toContain("Draft kept on this page");
    expect(status.className).toContain("text-sm");

    rerender(
      <AnswerForm
        value="An answer"
        onChange={vi.fn()}
        onSubmit={vi.fn()}
        busy={false}
        savedAt="14:32"
      />,
    );

    expect(screen.getByText("Draft saved 14:32")).toBeTruthy();
    expect(screen.queryByRole("status")).toBeNull();
  });

  it("counts_characters_and_submits_the_answer", () => {
    const onSubmit = vi.fn();

    render(<Harness onSubmit={onSubmit} />);
    fireEvent.change(screen.getByLabelText("Your answer"), {
      target: { value: "I chose Postgres." },
    });

    expect(screen.getByText("17 / 20,000 characters")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));

    expect(onSubmit).toHaveBeenCalledTimes(1);
  });

  it("keeps_the_answer_below_the_twenty_thousand_character_limit", () => {
    render(<Harness />);

    const textarea = screen.getByLabelText("Your answer") as HTMLTextAreaElement;

    expect(textarea.getAttribute("maxlength")).toBe("20000");
  });

  it("disables_submit_for_an_empty_or_whitespace_answer", () => {
    render(<Harness />);

    const submit = screen.getByRole("button", { name: "Send answer" }) as HTMLButtonElement;
    expect(submit.disabled).toBe(true);

    fireEvent.change(screen.getByLabelText("Your answer"), { target: { value: "   " } });
    expect(submit.disabled).toBe(true);

    fireEvent.change(screen.getByLabelText("Your answer"), { target: { value: "A real answer" } });
    expect(submit.disabled).toBe(false);
  });

  it("disables_the_textarea_and_submit_while_busy", () => {
    render(<Harness busy />);

    expect((screen.getByLabelText("Your answer") as HTMLTextAreaElement).disabled).toBe(true);
    expect(screen.getByRole("button", { name: "Sending…" }).hasAttribute("disabled")).toBe(true);
  });
});

describe("AnswerForm name warning", () => {
  const warning = "Do not use names of real people or companies.";

  it("shows_it_only_when_asked", () => {
    const { rerender } = render(
      <AnswerForm value="" onChange={vi.fn()} onSubmit={vi.fn()} busy={false} />,
    );
    expect(screen.queryByText(warning)).toBeNull();

    rerender(
      <AnswerForm value="" onChange={vi.fn()} onSubmit={vi.fn()} busy={false} nameWarning />,
    );
    expect(screen.getByText(warning)).toBeTruthy();
  });
});
