// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { GlossaryProvider } from "@/components/glossary/glossary-provider";
import type { GlossaryEntryView } from "@/lib/glossary/types";
import { MarkdownView } from "@/components/markdown/markdown-view";

function entry(id: string, term: string, aliases: string[] = []): GlossaryEntryView {
  return {
    id,
    term,
    aliases,
    definition: `Definition for ${term}.`,
    example: `Example for ${term}.`,
    relatedTermIds: [],
    relatedCompetencies: [],
    relatedQuestions: [],
  };
}

function renderTerms(markdown: string, entries: GlossaryEntryView[]) {
  return render(
    <GlossaryProvider entries={entries}>
      <MarkdownView markdown={markdown} />
    </GlossaryProvider>,
  );
}

function triggerFor(container: HTMLElement, id: string): HTMLButtonElement {
  const trigger = container.querySelector<HTMLButtonElement>(`button[data-glossary-term="${id}"]`);
  if (!trigger) throw new Error(`Missing trigger ${id}`);
  return trigger;
}

afterEach(() => {
  cleanup();
  vi.useRealTimers();
});

describe("GlossaryTerm popover", () => {
  it("keeps closed content unmounted and exposes aria relationships while open", () => {
    const { container } = renderTerms("Use retry now.", [entry("retry", "Retry")]);
    const trigger = triggerFor(container, "retry");

    expect(trigger.textContent).toBe("retry");
    expect(trigger.getAttribute("type")).toBe("button");
    expect(trigger.getAttribute("title")).toBeNull();
    expect(trigger.getAttribute("aria-expanded")).toBe("false");
    expect(trigger.hasAttribute("aria-controls")).toBe(false);
    expect(trigger.hasAttribute("aria-describedby")).toBe(false);
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(screen.queryByText("Definition for Retry.")).toBeNull();

    act(() => trigger.focus());

    expect(trigger.getAttribute("aria-expanded")).toBe("true");
    const controls = trigger.getAttribute("aria-controls");
    const describedBy = trigger.getAttribute("aria-describedby");
    expect(controls).toBeTruthy();
    expect(describedBy).toBeTruthy();
    const dialog = screen.getByRole("dialog");
    expect(dialog.id).toBe(controls);
    expect(dialog.hasAttribute("aria-modal")).toBe(false);
    const label = document.getElementById(dialog.getAttribute("aria-labelledby") ?? "");
    const definition = document.getElementById(dialog.getAttribute("aria-describedby") ?? "");
    expect(label?.textContent).toBe("Retry");
    expect(definition?.textContent).toBe("Definition for Retry.");
    expect(describedBy).toBe(dialog.getAttribute("aria-describedby"));
    expect(dialog.textContent).toContain("Example");
    expect(dialog.textContent).toContain("Example for Retry.");
    expect(dialog.className).toContain("print:hidden");
    expect(document.activeElement).toBe(trigger);

    cleanup();
    const exact = renderTerms("Use retry now.", [entry("retry", "Retry")]);
    const triggerTwo = triggerFor(exact.container, "retry");
    act(() => triggerTwo.focus());
    expect(document.activeElement).toBe(triggerTwo);
  });

  it("closes after moving from the trigger into the popover and leaving, without returning focus", () => {
    vi.useFakeTimers();
    const { container } = renderTerms("Use retry now.", [entry("retry", "Retry")]);
    const trigger = triggerFor(container, "retry");

    fireEvent.mouseEnter(trigger);
    const dialog = screen.getByRole("dialog");
    fireEvent.mouseLeave(trigger);
    fireEvent.mouseEnter(dialog);
    act(() => {
      vi.advanceTimersByTime(200);
    });
    expect(screen.queryByRole("dialog")).toBeTruthy();

    fireEvent.mouseLeave(dialog);
    act(() => {
      vi.advanceTimersByTime(149);
    });
    expect(screen.queryByRole("dialog")).toBeTruthy();
    act(() => {
      vi.advanceTimersByTime(1);
    });

    expect(screen.queryByRole("dialog")).toBeNull();
    expect(trigger.getAttribute("aria-expanded")).toBe("false");
    expect(document.activeElement).not.toBe(trigger);
    expect(document.activeElement).toBe(document.body);

    act(() => {
      vi.advanceTimersByTime(500);
    });
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("opens a preview on hover, keeps focus, and closes after a 150ms pointer-leave grace", () => {
    vi.useFakeTimers();
    const { container } = renderTerms("Use retry now.", [entry("retry", "Retry")]);
    const trigger = triggerFor(container, "retry");

    fireEvent.mouseEnter(trigger);
    expect(screen.getByRole("dialog")).toBeTruthy();
    expect(document.activeElement).toBe(document.body);

    fireEvent.mouseLeave(trigger);
    act(() => {
      vi.advanceTimersByTime(149);
    });
    expect(screen.queryByRole("dialog")).toBeTruthy();
    act(() => {
      vi.advanceTimersByTime(1);
    });
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(trigger.getAttribute("aria-expanded")).toBe("false");
    expect(trigger.hasAttribute("aria-controls")).toBe(false);

    fireEvent.mouseEnter(trigger);
    fireEvent.mouseLeave(trigger);
    act(() => {
      vi.advanceTimersByTime(100);
    });
    fireEvent.mouseEnter(trigger);
    act(() => {
      vi.advanceTimersByTime(200);
    });
    expect(screen.queryByRole("dialog")).toBeTruthy();
  });

  it("does not close on the leave timer while the trigger or popover keeps focus", () => {
    vi.useFakeTimers();
    const { container } = renderTerms("Use retry now.", [entry("retry", "Retry")]);
    const trigger = triggerFor(container, "retry");

    act(() => trigger.focus());
    fireEvent.mouseEnter(trigger);
    fireEvent.mouseLeave(trigger);
    act(() => {
      vi.advanceTimersByTime(200);
    });
    expect(screen.queryByRole("dialog")).toBeTruthy();

    fireEvent.blur(trigger);
    act(() => {
      vi.advanceTimersByTime(200);
    });
    expect(screen.queryByRole("dialog")).toBeNull();

    fireEvent.mouseEnter(trigger);
    const dialog = screen.getByRole("dialog");
    act(() => dialog.focus());
    fireEvent.mouseLeave(trigger);
    act(() => {
      vi.advanceTimersByTime(200);
    });
    expect(screen.queryByRole("dialog")).toBeTruthy();

    fireEvent.blur(dialog, { relatedTarget: null });
    act(() => {
      vi.advanceTimersByTime(200);
    });
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("pins a preview-open term on pointer click instead of closing and toggles a pinned term closed", () => {
    const { container } = renderTerms("Use retry now.", [entry("retry", "Retry")]);
    const trigger = triggerFor(container, "retry");

    fireEvent.mouseEnter(trigger);
    expect(screen.getByRole("dialog")).toBeTruthy();

    fireEvent.click(trigger);
    expect(screen.getByRole("dialog")).toBeTruthy();
    expect(trigger.getAttribute("aria-expanded")).toBe("true");

    fireEvent.click(trigger);
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(trigger.getAttribute("aria-expanded")).toBe("false");

    fireEvent.click(trigger);
    expect(screen.getByRole("dialog")).toBeTruthy();
    expect(document.activeElement).not.toBe(screen.getByRole("link", { name: "Open in glossary" }));
  });

  it("pins on keyboard Enter or Space and focuses the Open in glossary link, then closes on repeat", () => {
    const { container } = renderTerms("Use retry now.", [entry("retry", "Retry")]);
    const trigger = triggerFor(container, "retry");

    act(() => trigger.focus());
    fireEvent.keyDown(trigger, { key: "Enter" });

    const link = screen.getByRole("link", { name: "Open in glossary" });
    expect(link.getAttribute("href")).toBe("/glossary#retry");
    expect(link.className).toContain("min-h-11");
    expect(document.activeElement).toBe(link);

    fireEvent.keyDown(trigger, { key: "Enter" });
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(trigger.getAttribute("aria-expanded")).toBe("false");

    act(() => trigger.focus());
    fireEvent.keyDown(trigger, { key: " " });
    expect(screen.getByRole("dialog")).toBeTruthy();
    expect(document.activeElement).toBe(screen.getByRole("link", { name: "Open in glossary" }));
  });

  it("closes on Escape, clears pinned state, returns focus to the trigger and reopens unpinned", () => {
    const { container } = renderTerms("Use retry now.", [entry("retry", "Retry")]);
    const trigger = triggerFor(container, "retry");

    act(() => trigger.focus());
    fireEvent.keyDown(trigger, { key: "Enter" });
    const link = screen.getByRole("link", { name: "Open in glossary" });
    expect(document.activeElement).toBe(link);

    fireEvent.keyDown(link, { key: "Escape" });

    expect(screen.queryByRole("dialog")).toBeNull();
    expect(trigger.getAttribute("aria-expanded")).toBe("false");
    expect(document.activeElement).toBe(trigger);

    act(() => trigger.blur());
    act(() => trigger.focus());
    expect(screen.getByRole("dialog")).toBeTruthy();
    fireEvent.click(trigger);
    expect(screen.getByRole("dialog")).toBeTruthy();
    expect(trigger.getAttribute("aria-expanded")).toBe("true");
  });

  // jsdom never moves focus on Tab: a key left unprevented is one the browser acts on, and it can
  // only reach the next thing after the term once Base UI's focus guards are gone.
  it("moves Tab into the preview, then on past the term, and Shift+Tab back", () => {
    const { container } = renderTerms("Use retry now.", [entry("retry", "Retry")]);
    const trigger = triggerFor(container, "retry");
    const guards = () => document.querySelectorAll("[data-base-ui-focus-guard]");

    act(() => trigger.focus());
    expect(fireEvent.keyDown(trigger, { key: "Tab" })).toBe(false);
    const link = screen.getByRole("link", { name: "Open in glossary" });
    expect(document.activeElement).toBe(link);

    expect(fireEvent.keyDown(link, { key: "Tab", shiftKey: true })).toBe(false);
    expect(document.activeElement).toBe(trigger);
    expect(screen.getByRole("dialog")).toBeTruthy();

    fireEvent.keyDown(trigger, { key: "Tab" });
    expect(fireEvent.keyDown(document.activeElement!, { key: "Tab" })).toBe(true);
    expect(document.activeElement).toBe(trigger);
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(guards()).toHaveLength(0);
  });

  it("closes on Shift+Tab from the term and leaves the browser to move back", () => {
    const { container } = renderTerms("Use retry now.", [entry("retry", "Retry")]);
    const trigger = triggerFor(container, "retry");

    act(() => trigger.focus());
    expect(fireEvent.keyDown(trigger, { key: "Tab", shiftKey: true })).toBe(true);
    expect(document.activeElement).toBe(trigger);
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(document.querySelectorAll("[data-base-ui-focus-guard]")).toHaveLength(0);
  });

  it("closes a hover preview on Tab from elsewhere without moving focus", () => {
    const { container } = renderTerms("Use retry now.", [entry("retry", "Retry")]);

    fireEvent.mouseEnter(triggerFor(container, "retry"));
    expect(fireEvent.keyDown(document.body, { key: "Tab" })).toBe(true);
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("atomically replaces an open term with another term opened by preview or click", () => {
    const { container } = renderTerms("Retry and alpha work.", [
      entry("retry", "Retry"),
      entry("alpha", "alpha"),
    ]);
    const retry = triggerFor(container, "retry");
    const alpha = triggerFor(container, "alpha");

    act(() => retry.focus());
    fireEvent.click(retry);
    expect(screen.getByRole("dialog").textContent).toContain("Retry");

    fireEvent.mouseEnter(alpha);
    expect(screen.getAllByRole("dialog")).toHaveLength(1);
    expect(screen.getByRole("dialog").textContent).toContain("alpha");
    expect(retry.getAttribute("aria-expanded")).toBe("false");
    expect(alpha.getAttribute("aria-expanded")).toBe("true");

    fireEvent.click(alpha);
    expect(screen.getAllByRole("dialog")).toHaveLength(1);
    expect(alpha.getAttribute("aria-expanded")).toBe("true");
    expect(screen.getByRole("dialog").textContent).toContain("alpha");

    fireEvent.click(retry);
    expect(screen.getAllByRole("dialog")).toHaveLength(1);
    expect(screen.getByRole("dialog").textContent).toContain("Retry");
    expect(alpha.getAttribute("aria-expanded")).toBe("false");
  });

  it("closes on outside pointerdown, scroll, resize and hashchange and returns focus from the popup", () => {
    const outside = vi.fn();
    const { container } = render(
      <>
        <button type="button" onClick={outside}>
          Outside
        </button>
        <GlossaryProvider entries={[entry("retry", "Retry")]}>
          <MarkdownView markdown="Use retry now." />
        </GlossaryProvider>
      </>,
    );
    const trigger = triggerFor(container, "retry");

    act(() => trigger.focus());
    fireEvent.click(trigger);
    expect(screen.getByRole("dialog")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Outside" }));
    fireEvent.pointerDown(screen.getByRole("button", { name: "Outside" }));
    expect(outside).toHaveBeenCalled();
    expect(screen.queryByRole("dialog")).toBeNull();

    act(() => trigger.focus());
    fireEvent.click(trigger);
    expect(screen.getByRole("dialog")).toBeTruthy();
    fireEvent.pointerDown(document.body);
    expect(screen.queryByRole("dialog")).toBeNull();

    act(() => trigger.focus());
    fireEvent.keyDown(trigger, { key: "Enter" });
    const link = screen.getByRole("link", { name: "Open in glossary" });
    expect(document.activeElement).toBe(link);
    fireEvent.scroll(window);
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(document.activeElement).toBe(trigger);

    act(() => trigger.focus());
    fireEvent.click(trigger);
    act(() => {
      window.dispatchEvent(new Event("resize"));
    });
    expect(screen.queryByRole("dialog")).toBeNull();

    act(() => trigger.focus());
    fireEvent.click(trigger);
    act(() => {
      window.dispatchEvent(new HashChangeEvent("hashchange"));
    });
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("renders plain text content only and keeps outside content operable", () => {
    const outside = vi.fn();
    const malicious = "Safe <b>text</b> & <script>alert(1)</script>";
    const dangerousEntry: GlossaryEntryView = {
      ...entry("retry", "Retry"),
      definition: malicious,
      example: malicious,
    };
    const { container } = render(
      <>
        <button type="button" onClick={outside}>
          Operable
        </button>
        <GlossaryProvider entries={[dangerousEntry]}>
          <MarkdownView markdown="Use retry now." />
        </GlossaryProvider>
      </>,
    );
    const trigger = triggerFor(container, "retry");
    act(() => trigger.focus());
    const dialog = screen.getByRole("dialog");
    expect(dialog.querySelector("script")).toBeNull();
    expect(dialog.querySelector("b")).toBeNull();
    expect(dialog.textContent).toContain(malicious);
    fireEvent.click(screen.getByRole("button", { name: "Operable" }));
    expect(outside).toHaveBeenCalled();
    expect(screen.queryByRole("dialog")).toBeNull();
  });
});
