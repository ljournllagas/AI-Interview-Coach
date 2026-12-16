// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { useState } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { themeChangeEvent } from "@/lib/theme-preference";

import { CodeAnswerForm } from "./code-answer-form";

type MockEditorProps = {
  value?: string;
  language?: string;
  theme?: string;
  options?: { ariaLabel?: string; readOnly?: boolean };
  onChange?: (value: string | undefined, event: unknown) => void;
};

vi.mock("@monaco-editor/react", () => ({
  default: function MockEditor({
    value = "",
    language,
    theme,
    options,
    onChange,
  }: MockEditorProps) {
    return (
      <div data-testid="monaco-editor" data-language={language} data-theme={theme}>
        <textarea
          aria-label={options?.ariaLabel}
          value={value}
          readOnly={options?.readOnly}
          onChange={(event) => onChange?.(event.target.value, {})}
        />
      </div>
    );
  },
}));

function Harness({
  busy = false,
  locked = false,
  onSubmit = vi.fn(),
}: {
  busy?: boolean;
  locked?: boolean;
  onSubmit?: () => void;
}) {
  const [value, setValue] = useState("");

  return (
    <CodeAnswerForm
      value={value}
      onChange={setValue}
      onSubmit={onSubmit}
      busy={busy}
      locked={locked}
    />
  );
}

beforeEach(() => {
  document.documentElement.dataset.theme = "light";
});

afterEach(() => {
  cleanup();
  delete document.documentElement.dataset.theme;
});

describe("CodeAnswerForm", () => {
  it("renders_a_csharp_editor_with_a_static_review_notice_and_follows_the_theme", async () => {
    document.documentElement.dataset.theme = "dark";

    render(<Harness />);

    expect(await screen.findByRole("textbox", { name: "Your code" })).toBeTruthy();
    expect(screen.getByRole("group", { name: "Your code" })).toBeTruthy();
    expect(screen.getByTestId("monaco-editor").getAttribute("data-language")).toBe("csharp");
    expect(screen.getByTestId("monaco-editor").getAttribute("data-theme")).toBe("vs-dark");
    expect(
      screen.getByText(
        "Static review only — your code is not compiled or run, and tests are not executed.",
      ),
    ).toBeTruthy();

    act(() => {
      document.documentElement.dataset.theme = "light";
      window.dispatchEvent(new Event(themeChangeEvent));
    });

    expect(screen.getByTestId("monaco-editor").getAttribute("data-theme")).toBe("vs");
  });

  it("rejects_edits_over_the_character_cap_and_keeps_the_previous_value", async () => {
    render(<Harness />);

    const editor = (await screen.findByRole("textbox", {
      name: "Your code",
    })) as HTMLTextAreaElement;

    fireEvent.change(editor, { target: { value: "a".repeat(5) } });
    expect(screen.getByText("5 / 20,000 characters")).toBeTruthy();

    fireEvent.change(editor, { target: { value: "a".repeat(20_001) } });

    expect(editor.value).toBe("aaaaa");
    expect(screen.getByText("5 / 20,000 characters")).toBeTruthy();
    expect(screen.getByRole("alert").textContent).toContain("limited to 20,000 characters");
  });

  it("disables_submit_while_the_value_is_over_the_limit", async () => {
    render(
      <CodeAnswerForm
        value={"a".repeat(20_001)}
        onChange={vi.fn()}
        onSubmit={vi.fn()}
        busy={false}
      />,
    );

    await screen.findByRole("textbox", { name: "Your code" });

    expect(screen.getByText("20,001 / 20,000 characters")).toBeTruthy();
    expect(
      (screen.getByRole("button", { name: "Send answer" }) as HTMLButtonElement).disabled,
    ).toBe(true);
  });

  it("submits_code_and_locks_the_editor_while_busy", async () => {
    const onSubmit = vi.fn();
    const { rerender } = render(<Harness onSubmit={onSubmit} />);

    const editor = (await screen.findByRole("textbox", {
      name: "Your code",
    })) as HTMLTextAreaElement;
    fireEvent.change(editor, {
      target: { value: "public static int Add(int a, int b) => a + b;" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Send answer" }));
    expect(onSubmit).toHaveBeenCalledTimes(1);

    rerender(
      <CodeAnswerForm
        value="public static int Add(int a, int b) => a + b;"
        onChange={vi.fn()}
        onSubmit={onSubmit}
        busy
      />,
    );

    expect((screen.getByRole("textbox", { name: "Your code" }) as HTMLTextAreaElement).readOnly).toBe(
      true,
    );
    expect(screen.getByRole("button", { name: "Sending…" }).hasAttribute("disabled")).toBe(true);
  });
});
