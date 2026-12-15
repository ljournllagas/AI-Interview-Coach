"use client";

import { useEffect, useState } from "react";

import { cn } from "@/lib/utils";

export const reportSections = [
  { id: "report-score", label: "Score" },
  { id: "report-dimensions", label: "Dimensions" },
  { id: "report-language", label: "Language & delivery" },
  { id: "report-plan", label: "Improvements" },
  { id: "report-study", label: "Study prompt" },
  { id: "report-questions", label: "Per-question" },
  { id: "report-transcript", label: "Transcript" },
];

/**
 * The transcript and the answers are closed disclosures, so a jump must open one first.
 * A question's id sits on its row and the disclosure is inside it.
 */
export function revealSection(id: string): HTMLElement | null {
  if (!id) return null;

  const target = document.getElementById(id);
  const details =
    target instanceof HTMLDetailsElement ? target : target?.querySelector<HTMLDetailsElement>("details");
  if (details) details.open = true;

  return target;
}

function useActiveSection() {
  const [active, setActive] = useState(reportSections[0].id);

  useEffect(() => {
    const update = () => {
      let current = reportSections[0].id;
      for (const section of reportSections) {
        const node = document.getElementById(section.id);
        if (node && node.getBoundingClientRect().top <= 140) current = section.id;
      }
      setActive(current);
    };

    revealSection(window.location.hash.slice(1));
    update();
    // A hash-only jump (chips, back/forward) still opens its disclosure before scrolling.
    const jump = () => {
      const target = revealSection(window.location.hash.slice(1));
      target?.scrollIntoView?.({ block: "start" });
      update();
    };
    window.addEventListener("scroll", update, { passive: true });
    window.addEventListener("hashchange", jump);
    const timer = setInterval(update, 750);
    return () => {
      window.removeEventListener("scroll", update);
      window.removeEventListener("hashchange", jump);
      clearInterval(timer);
    };
  }, []);

  return active;
}

/** The section picker: a select on phones and a horizontal bar on tablet, both sticky. */
export function ReportNav() {
  const active = useActiveSection();

  return (
    <>
      <div className="sticky top-14 z-10 bg-background/95 py-1.5 backdrop-blur lg:hidden">
        <label htmlFor="report-section" className="sr-only">
          Report section
        </label>
        <select
          id="report-section"
          className="field-input h-11"
          value={active}
          onChange={(event) => {
            revealSection(event.target.value);
            window.location.hash = event.target.value;
          }}
        >
          {reportSections.map((section) => (
            <option key={section.id} value={section.id}>
              {section.label}
            </option>
          ))}
        </select>
      </div>
      <nav
        aria-label="Report sections"
        className="@container hidden flex-wrap items-center gap-x-1 gap-y-0.5 border-b border-border bg-background/95 px-1 py-1.5 text-xs whitespace-nowrap backdrop-blur lg:sticky lg:top-14 lg:z-10 lg:flex xl:hidden"
      >
        <span className="hidden px-1 text-xs font-medium tracking-[0.12em] text-text-muted uppercase lg:inline">
          On this page
        </span>
        {reportSections.map((section) => (
          <a
            key={section.id}
            href={`#${section.id}`}
            onClick={() => revealSection(section.id)}
            aria-current={active === section.id ? "location" : undefined}
            className={cn(
              "inline-flex min-h-11 items-center border-b-2 px-2 py-1 transition-colors @max-[42rem]:px-1",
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

/** The same sections as a vertical rail on wide screens, where the page has room for it. */
export function ReportRailNav({ questions }: { questions: { id: string; label: string }[] }) {
  const active = useActiveSection();
  const current = (id: string) => (active === id ? "location" : undefined);

  return (
    <nav aria-label="Report sections" className="hidden flex-col gap-1 xl:flex">
      <p className="px-3 text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
        On this page
      </p>
      <ul className="flex flex-col gap-0.5 border-l border-border">
        {reportSections.map((section) => (
          <li key={section.id}>
            <a
              href={`#${section.id}`}
              onClick={() => revealSection(section.id)}
              aria-current={current(section.id)}
              className={cn(
                "flex min-h-11 items-center rounded-r-[var(--radius-control)] border-l-2 px-3 py-2 text-sm transition-colors",
                active === section.id
                  ? "border-primary bg-primary-subtle font-medium text-primary"
                  : "border-transparent text-text-secondary hover:border-primary hover:bg-primary-subtle hover:text-text-primary",
              )}
            >
              {section.label}
            </a>
          </li>
        ))}
        {questions.length > 0 && (
          <li className="mt-1 flex flex-col border-t border-border pt-1">
            {questions.map((question) => (
              <a
                key={question.id}
                href={`#${question.id}`}
                onClick={() => revealSection(question.id)}
                className="flex min-h-11 items-center rounded-r-[var(--radius-control)] border-l-2 border-transparent py-1.5 pr-3 pl-6 text-xs text-text-secondary transition-colors hover:text-primary"
              >
                {question.label}
              </a>
            ))}
          </li>
        )}
      </ul>
    </nav>
  );
}
