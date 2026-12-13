"use client";

import { useEffect, useState } from "react";

import { cn } from "@/lib/utils";

const sections = [
  { id: "report-score", label: "Score" },
  { id: "report-dimensions", label: "Dimensions" },
  { id: "report-language", label: "Language & delivery" },
  { id: "report-plan", label: "Improvements" },
  { id: "report-questions", label: "Per-question" },
  { id: "report-transcript", label: "Transcript" },
];

export function ReportNav() {
  const [active, setActive] = useState(sections[0].id);

  useEffect(() => {
    const update = () => {
      let current = sections[0].id;
      for (const section of sections) {
        const node = document.getElementById(section.id);
        if (node && node.getBoundingClientRect().top <= 140) current = section.id;
      }
      setActive(current);
    };

    update();
    window.addEventListener("scroll", update, { passive: true });
    const timer = setInterval(update, 750);
    return () => {
      window.removeEventListener("scroll", update);
      clearInterval(timer);
    };
  }, []);

  return (
    <>
      <div className="sm:hidden">
        <label htmlFor="report-section" className="sr-only">
          Report section
        </label>
        <select
          id="report-section"
          className="field-input h-11"
          value={active}
          onChange={(event) => {
            window.location.hash = event.target.value;
          }}
        >
          {sections.map((section) => (
            <option key={section.id} value={section.id}>
              {section.label}
            </option>
          ))}
        </select>
      </div>
      <nav
        aria-label="Report sections"
        className="hidden items-baseline gap-x-1 overflow-x-auto border-b border-border bg-background/95 px-1 py-1.5 text-xs whitespace-nowrap backdrop-blur sm:flex min-[1400px]:sticky min-[1400px]:top-14 min-[1400px]:z-10 [scrollbar-width:none]"
      >
        <span className="hidden px-1 text-xs font-medium tracking-[0.12em] text-text-muted uppercase lg:inline">
          On this page
        </span>
        {sections.map((section) => (
          <a
            key={section.id}
            href={`#${section.id}`}
            aria-current={active === section.id ? "location" : undefined}
            className={cn(
              "tap-link border-b-2 px-2 py-1 transition-colors",
              active === section.id
                ? "border-primary font-medium text-primary"
                : "border-transparent text-text-secondary hover:text-primary",
            )}
          >
            {section.label}
          </a>
        ))}
      </nav>
    </>
  );
}

