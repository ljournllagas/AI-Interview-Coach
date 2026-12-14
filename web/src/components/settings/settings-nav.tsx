"use client";

import { useEffect, useRef, useState } from "react";

import { cn } from "@/lib/utils";

/** How long a clicked section owns the highlight, so the jump can settle first. */
const jumpHoldMs = 1_200;

export function SettingsNav({ sections }: { sections: { id: string; label: string }[] }) {
  const [active, setActive] = useState(sections[0]?.id ?? "");
  // A clicked section that the reading band cannot reach — the last two — still wins.
  const jumpRef = useRef<{ id: string; until: number } | null>(null);

  useEffect(() => {
    const elements = sections
      .map((section) => document.getElementById(section.id))
      .filter((element): element is HTMLElement => element !== null);
    if (elements.length === 0) return;
    if (typeof IntersectionObserver === "undefined") return;

    const inView = new Set<string>();
    // A section holding focus wins until the reader scrolls or points somewhere else.
    let focused: string | null = null;
    const release = () => {
      focused = null;
    };

    const sync = () => {
      const jump = jumpRef.current;
      if (jump !== null && performance.now() < jump.until) return;
      jumpRef.current = null;

      const atEnd =
        document.documentElement.scrollHeight > window.innerHeight + 4 &&
        window.innerHeight + window.scrollY >= document.documentElement.scrollHeight - 4;
      const next = atEnd
        ? sections.at(-1)?.id
        : sections.find((section) => inView.has(section.id))?.id;
      if (next !== undefined) setActive(next);
    };

    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) inView.add(entry.target.id);
          else inView.delete(entry.target.id);
        }
        if (focused !== null) return;

        sync();
      },
      // The band just under the sticky header decides which section is being read.
      { rootMargin: "-88px 0px -55% 0px" },
    );

    for (const element of elements) observer.observe(element);

    const onFocus = (event: FocusEvent) => {
      let node = event.target as HTMLElement | null;
      while (node && !sections.some((section) => section.id === node?.id)) {
        node = node.parentElement;
      }
      if (node && sections.some((section) => section.id === node!.id)) {
        focused = node.id;
        setActive(node.id);
      }
    };

    // Any scroll — the wheel, a swipe, a key press or a jump link — hands the
    // highlight back to whatever the viewport is showing.
    const onScroll = () => {
      focused = null;
      sync();
    };

    window.addEventListener("focusin", onFocus);
    window.addEventListener("scroll", onScroll, { capture: true, passive: true });
    window.addEventListener("wheel", release, { passive: true });
    window.addEventListener("touchmove", release, { passive: true });
    window.addEventListener("pointerdown", release);

    return () => {
      observer.disconnect();
      window.removeEventListener("focusin", onFocus);
      window.removeEventListener("scroll", onScroll, { capture: true });
      window.removeEventListener("wheel", release);
      window.removeEventListener("touchmove", release);
      window.removeEventListener("pointerdown", release);
    };
  }, [sections]);

  return (
    <>
      <div className="sticky top-14 z-10 bg-background/95 py-1.5 backdrop-blur lg:hidden">
        <label htmlFor="settings-section" className="field-label mb-1.5 block">
          Jump to section
        </label>
        <select
          id="settings-section"
          className="field-input"
          defaultValue=""
          onChange={(event) => {
            if (event.target.value) window.location.hash = event.target.value;
          }}
        >
          <option value="">Choose a section</option>
          {sections.map((section) => (
            <option key={section.id} value={section.id}>
              {section.label}
            </option>
          ))}
        </select>
      </div>
    <nav aria-label="Settings sections" className="hidden lg:block">
      <ul className="sticky top-20 flex flex-col gap-0.5 border-l border-border">
        {sections.map((section) => (
          <li key={section.id}>
            <a
              href={`#${section.id}`}
              onClick={() => {
                jumpRef.current = { id: section.id, until: performance.now() + jumpHoldMs };
                setActive(section.id);
              }}
              aria-current={active === section.id ? "location" : undefined}
              className={cn(
                "tap-link block rounded-r-[var(--radius-control)] border-l-2 px-3 py-3 text-sm transition-colors",
                active === section.id
                  ? "border-primary bg-primary-subtle font-medium text-primary"
                  : "border-transparent text-text-secondary hover:border-primary hover:bg-primary-subtle hover:text-text-primary",
              )}
            >
              {section.label}
            </a>
          </li>
        ))}
      </ul>
    </nav>
    </>
  );
}
