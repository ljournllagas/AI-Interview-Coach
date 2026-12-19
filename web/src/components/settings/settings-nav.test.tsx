// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { SettingsNav } from "./settings-nav";

const sections = [
  { id: "appearance", label: "Appearance" },
  { id: "developer-profile", label: "Developer Profile" },
];

class FakeObserver {
  static all: FakeObserver[] = [];

  readonly targets: Element[] = [];

  constructor(readonly callback: IntersectionObserverCallback) {
    FakeObserver.all.push(this);
  }

  observe(target: Element) {
    this.targets.push(target);
  }

  disconnect() {}
  unobserve() {}
  takeRecords() {
    return [];
  }
}

function lastObserver(): FakeObserver {
  const observer = FakeObserver.all.at(-1);
  if (!observer) throw new Error("no observer was created");

  return observer;
}

function enter(observer: FakeObserver, id: string, isIntersecting: boolean) {
  const target = document.getElementById(id)!;
  act(() => {
    observer.callback(
      [{ target, isIntersecting } as unknown as IntersectionObserverEntry],
      observer as unknown as IntersectionObserver,
    );
  });
}

function current(name: string) {
  return screen.getByRole("link", { name }).getAttribute("aria-current");
}

beforeEach(() => {
  FakeObserver.all = [];
  vi.stubGlobal("IntersectionObserver", FakeObserver);
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("SettingsNav", () => {
  it("tracks_the_visible_section_without_a_timer", () => {
    const setIntervalSpy = vi.spyOn(window, "setInterval");
    render(
      <>
        <div id="appearance" />
        <div id="developer-profile" />
        <SettingsNav sections={sections} />
      </>,
    );

    expect(current("Appearance")).toBe("location");
    expect((screen.getByLabelText("Jump to section") as HTMLSelectElement).value).toBe("appearance");
    expect((screen.getByLabelText("Jump to section") as HTMLSelectElement).className).toContain(
      "min-w-0",
    );
    expect(setIntervalSpy).not.toHaveBeenCalled();
    setIntervalSpy.mockRestore();

    enter(lastObserver(), "developer-profile", true);

    expect(current("Developer Profile")).toBe("location");
    expect(current("Appearance")).toBeNull();
    expect((screen.getByLabelText("Jump to section") as HTMLSelectElement).value).toBe(
      "developer-profile",
    );
  });

  it("hands_the_highlight_back_to_the_viewport_when_a_key_press_scrolls", () => {
    render(
      <>
        <div id="appearance" />
        <div id="developer-profile">
          <input aria-label="Display name" />
        </div>
        <SettingsNav sections={sections} />
      </>,
    );

    fireEvent.focusIn(screen.getByLabelText("Display name"));
    expect(current("Developer Profile")).toBe("location");

    // The observer reports the new viewport while the focus lock still holds.
    enter(lastObserver(), "appearance", true);
    enter(lastObserver(), "developer-profile", false);
    expect(current("Developer Profile")).toBe("location");

    fireEvent.scroll(window);
    expect(current("Appearance")).toBe("location");

    // The lock is gone, so the next observer update is free to move again.
    enter(lastObserver(), "developer-profile", true);
    enter(lastObserver(), "appearance", false);
    expect(current("Developer Profile")).toBe("location");
  });

  it("keeps_a_focused_section_active_until_the_reader_scrolls", () => {
    render(
      <>
        <div id="appearance" />
        <div id="developer-profile">
          <input aria-label="Display name" />
        </div>
        <SettingsNav sections={sections} />
      </>,
    );

    fireEvent.focusIn(screen.getByLabelText("Display name"));
    expect(current("Developer Profile")).toBe("location");

    // A late scroll-position update must not steal the highlight from focus.
    enter(lastObserver(), "appearance", true);
    expect(current("Developer Profile")).toBe("location");

    fireEvent.wheel(window);
    enter(lastObserver(), "appearance", true);
    enter(lastObserver(), "developer-profile", false);

    expect(current("Appearance")).toBe("location");
  });

  it("keeps_a_jumped_to_section_active_when_the_reading_band_cannot_reach_it", () => {
    const three = [
      { id: "appearance", label: "Appearance" },
      { id: "developer-profile", label: "Developer Profile" },
      { id: "account", label: "Account" },
    ];

    render(
      <>
        <div id="appearance" />
        <div id="developer-profile" />
        <div id="account" />
        <SettingsNav sections={three} />
      </>,
    );

    fireEvent.click(screen.getByRole("link", { name: "Developer Profile" }));

    // The click's own scroll and the observer both still report the old section.
    fireEvent.scroll(window);
    enter(lastObserver(), "appearance", true);

    expect(current("Developer Profile")).toBe("location");
    expect(current("Appearance")).toBeNull();
  });

  it("keeps_a_deep_linked_section_current_until_the_reader_scrolls_away", () => {
    window.location.hash = "#developer-profile";
    render(
      <>
        <div id="appearance" />
        <div id="developer-profile" />
        <SettingsNav sections={sections} />
      </>,
    );

    expect(current("Developer Profile")).toBe("location");
    expect((screen.getByLabelText("Jump to section") as HTMLSelectElement).value).toBe(
      "developer-profile",
    );
    enter(lastObserver(), "appearance", true);
    expect(current("Developer Profile")).toBe("location");

    fireEvent.wheel(window);
    enter(lastObserver(), "appearance", true);
    expect(current("Appearance")).toBe("location");
    expect((screen.getByLabelText("Jump to section") as HTMLSelectElement).value).toBe("appearance");
    window.location.hash = "";
  });
});

