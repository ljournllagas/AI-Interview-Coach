// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { useRef } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { useFocusTrap } from "./use-focus-trap";

function Trap({ label, modal = true }: { label: string; modal?: boolean }) {
  const ref = useRef<HTMLDivElement>(null);
  useFocusTrap(ref);

  return (
    <div ref={ref} aria-modal={modal || undefined} role="dialog">
      <button type="button">{label} one</button>
      <button type="button">{label} two</button>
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
});
