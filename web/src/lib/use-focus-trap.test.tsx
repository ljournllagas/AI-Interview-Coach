// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { useRef } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { useFocusTrap } from "./use-focus-trap";

function Trap({
  label,
  modal = true,
  withDisabledConfirm = false,
}: {
  label: string;
  modal?: boolean;
  withDisabledConfirm?: boolean;
}) {
  const ref = useRef<HTMLDivElement>(null);
  useFocusTrap(ref);

  return (
    <div ref={ref} aria-modal={modal || undefined} role="dialog">
      {withDisabledConfirm && <input aria-label={`${label} input`} />}
      <button type="button">{label} one</button>
      <button type="button">{label} two</button>
      {withDisabledConfirm && (
        // Base UI keeps tabindex="0" on disabled confirmation buttons.
        <button type="button" disabled tabIndex={0}>
          {label} confirm
        </button>
      )}
    </div>
  );
}

beforeEach(() => {
  // jsdom has no layout, so the visibility filter needs a rect for every node.
  vi.spyOn(HTMLElement.prototype, "getClientRects").mockReturnValue({
    length: 1,
    item: () => null,
  } as unknown as DOMRectList);
});

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("useFocusTrap", () => {
  it("lets only the modal appended last pull focus back inside", () => {
    render(
      <>
        <Trap label="under" />
        <Trap label="top" />
        <button type="button">outside</button>
      </>,
    );

    screen.getByRole("button", { name: "outside" }).focus();
    fireEvent.keyDown(document, { key: "Tab" });

    expect(document.activeElement?.textContent).toBe("top one");
  });

  it("ignores_a_trap_that_is_not_a_modal", () => {
    render(
      <>
        <Trap label="page" modal={false} />
        <button type="button">outside</button>
      </>,
    );

    screen.getByRole("button", { name: "outside" }).focus();
    fireEvent.keyDown(document, { key: "Tab" });

    expect(document.activeElement?.textContent).toBe("outside");
  });

  it("wraps_from_the_last_control_to_the_first", () => {
    render(<Trap label="only" />);

    screen.getByRole("button", { name: "only two" }).focus();
    fireEvent.keyDown(document, { key: "Tab" });

    expect(document.activeElement?.textContent).toBe("only one");
  });

  it("wraps Shift+Tab from the first control to the last enabled control", () => {
    render(<Trap label="only" />);

    screen.getByRole("button", { name: "only one" }).focus();
    fireEvent.keyDown(document, { key: "Tab", shiftKey: true });

    expect(document.activeElement?.textContent).toBe("only two");
  });

  it("skips a disabled confirmation button with tabindex=0 when wrapping backwards", () => {
    render(<Trap label="delete" withDisabledConfirm />);

    const input = screen.getByRole("textbox", { name: "delete input" });
    input.focus();
    fireEvent.keyDown(document, { key: "Tab", shiftKey: true });

    expect(document.activeElement).toBe(screen.getByRole("button", { name: "delete two" }));
  });

  it("wraps forward to the first control even with a disabled last button", () => {
    render(<Trap label="delete" withDisabledConfirm />);

    screen.getByRole("button", { name: "delete two" }).focus();
    fireEvent.keyDown(document, { key: "Tab" });

    expect(document.activeElement).toBe(screen.getByRole("textbox", { name: "delete input" }));
  });
});
