"use client";

import { useEffect, useState } from "react";

import { cn } from "@/lib/utils";

export function SettingsNav({ sections }: { sections: { id: string; label: string }[] }) {
  const [active, setActive] = useState(sections[0]?.id ?? "");

  useEffect(() => {
    const update = () => {
      let current = sections[0]?.id ?? "";
      for (const section of sections) {
        const element = document.getElementById(section.id);
        if (element && element.getBoundingClientRect().top <= 120) current = section.id;
      }
      setActive(current);
    };

    update();
    const onFocus = (event: FocusEvent) => {
      let node = event.target as HTMLElement | null;
      while (node && !sections.some((section) => section.id === node?.id)) {
        node = node.parentElement;
      }
      if (node && sections.some((section) => section.id === node!.id)) setActive(node.id);
    };

    window.addEventListener("scroll", update, { passive: true });
    window.addEventListener("focusin", onFocus);
    const timer = setInterval(update, 750);
    return () => {
      window.removeEventListener("scroll", update);
      window.removeEventListener("focusin", onFocus);
      clearInterval(timer);
    };
  }, [sections]);

  return (
    <>
      <div className="lg:hidden">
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
