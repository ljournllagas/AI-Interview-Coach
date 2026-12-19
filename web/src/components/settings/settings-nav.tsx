"use client";

import { useEffect, useRef, useState } from "react";

import { cn } from "@/lib/utils";

/** How long a clicked section owns the highlight, so the jump can settle first. */
const jumpHoldMs = 1_200;

export function SettingsNav({ sections }: { sections: { id: string; label: string }[] }) {
  const [active, setActive] = useState(sections[0]?.id ?? "");
  // A clicked section that the reading band cannot reach - the last two - still wins.
  const jumpRef = useRef<{ id: string; until: number } | null>(null);
  // An explicit or deep-linked section owns the highlight until the reader navigates elsewhere.
  const hashRef = useRef<string | null>(null);

  useEffect(() => {
    const elements = sections
      .map((section) => document.getElementById(section.id))
      .filter((element): element is HTMLElement => element !== null);
    if (elements.length === 0) return;
    if (typeof IntersectionObserver === "undefined") return;

    const initialHash = window.location.hash.slice(1);
    if (sections.some((section) => section.id === initialHash)) {
      hashRef.current = initialHash;
      // A deep link's hash is only readable in the browser, after hydration.
      // eslint-disable-next-line react-hooks/set-state-in-effect
      setActive(initialHash);
    }

    const inView = new Set<string>();
    // A section holding focus wins until the reader scrolls or points somewhere else.
    let focused: string | null = null;
    const release = () => {
      focused = null;
      hashRef.current = null;
    };

    const sync = () => {
      const jump = jumpRef.current;
      if (jump !== null && performance.now() < jump.until) return;
      jumpRef.current = null;

      const hashed = hashRef.current;
      if (hashed !== null && sections.some((section) => section.id === hashed)) {
        setActive(hashed);
        return;
      }

      const atEnd =
        document.documentElement.scrollHeight > window.innerHeight + 4 &&
        window.innerHeight + window.scrollY >= document.documentElement.scrollHeight - 4;
      // The section crossing the reading line wins even when the page is at its bottom.
      let next: string | undefined;
      for (const section of sections) {
        const node = document.getElementById(section.id);
        if (!node) continue;
        const rect = node.getBoundingClientRect();
        if (rect.top <= 140 && rect.bottom > 140) {
          next = section.id;
          break;
        }
      }
      if (next === undefined) {
        next = atEnd
          ? sections.at(-1)?.id
          : sections.find((section) => inView.has(section.id))?.id;
      }
      if (next !== undefined) setActive(next);
    };

    const onHash = () => {
      const id = window.location.hash.slice(1);
      if (!sections.some((section) => section.id === id)) return;
      hashRef.current = id;
      setActive(id);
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
    window.addEventListener("hashchange", onHash);
    window.addEventListener("wheel", release, { passive: true });
    window.addEventListener("touchmove", release, { passive: true });
    window.addEventListener("pointerdown", release);
    window.addEventListener("keydown", release);

    return () => {
      observer.disconnect();
      window.removeEventListener("focusin", onFocus);
      window.removeEventListener("scroll", onScroll, { capture: true });
      window.removeEventListener("hashchange", onHash);
      window.removeEventListener("wheel", release);
      window.removeEventListener("touchmove", release);
      window.removeEventListener("pointerdown", release);
      window.removeEventListener("keydown", release);
    };
  }, [sections]);

  return (
    <>
      <div className="sticky top-16 z-10 min-w-0 bg-background/95 py-1.5 backdrop-blur lg:hidden">
        <label htmlFor="settings-section" className="field-label mb-1.5 block">
          Jump to section
        </label>
        <select
          id="settings-section"
          className="field-input w-full min-w-0"
          value={active}
          onChange={(event) => {
            const id = event.target.value;
            if (!id) return;
            hashRef.current = id;
            setActive(id);
            if (window.location.hash === `#${id}`) {
              document.getElementById(id)?.scrollIntoView({ block: "start" });
            } else {
              window.location.hash = id;
            }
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
      <nav aria-label="Settings sections" className="hidden min-w-0 lg:block">
        <ul className="sticky top-24 flex flex-col gap-1 rounded-panel border border-border bg-surface p-2 shadow-[var(--shadow-low)]">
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
                  "flex min-h-11 items-center rounded-field px-3.5 py-2.5 text-sm transition-colors outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]",
                  active === section.id
                    ? "bg-primary-subtle font-medium text-primary shadow-[inset_0_0_0_1px_color-mix(in_srgb,var(--color-primary)_30%,transparent)]"
                    : "text-text-secondary hover:bg-background hover:text-text-primary",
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
