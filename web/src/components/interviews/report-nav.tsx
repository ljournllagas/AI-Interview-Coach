"use client";

import { useEffect, useState } from "react";

import { SEARCH_NAVIGATE_EVENT } from "@/lib/search/navigation";
import { cn } from "@/lib/utils";

export const reportSections = [
  { id: "report-score", label: "Score" },
  { id: "report-plan", label: "Improvements" },
  { id: "report-questions", label: "Per-question" },
  { id: "report-dimensions", label: "Dimensions" },
  { id: "report-study", label: "Study prompt" },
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

export function focusReportScoreWhenRequested(href?: string): void {
  let url: URL;
  try {
    url = new URL(href ?? window.location.href, window.location.origin);
  } catch {
    return;
  }
  if (url.pathname !== window.location.pathname || url.hash !== "#report-score") return;

  const target = document.getElementById("report-score");
  if (!target) return;
  target.scrollIntoView?.({ block: "start" });
  target.focus({ preventScroll: true });
}

function useReportScoreFocus() {
  useEffect(() => {
    focusReportScoreWhenRequested();
    const onHashChange = () => focusReportScoreWhenRequested();
    const onPopState = () => focusReportScoreWhenRequested();
    const onSearchNavigate = (event: Event) => {
      const detail =
        event instanceof CustomEvent && typeof event.detail === "string"
          ? event.detail
          : undefined;
      focusReportScoreWhenRequested(detail);
    };
    window.addEventListener("hashchange", onHashChange);
    window.addEventListener("popstate", onPopState);
    window.addEventListener(SEARCH_NAVIGATE_EVENT, onSearchNavigate);
    return () => {
      window.removeEventListener("hashchange", onHashChange);
      window.removeEventListener("popstate", onPopState);
      window.removeEventListener(SEARCH_NAVIGATE_EVENT, onSearchNavigate);
    };
  }, []);
}

const sectionsFor = (sample: boolean) =>
  sample ? reportSections.filter((section) => section.id !== "report-transcript") : reportSections;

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
export function ReportNav({ sample = false }: { sample?: boolean }) {
  const active = useActiveSection();
  const sections = sectionsFor(sample);
  useReportScoreFocus();

  return (
    <>
      <div className="sticky top-16 z-10 bg-background/95 py-1.5 backdrop-blur lg:hidden">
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
          {sections.map((section) => (
            <option key={section.id} value={section.id}>
              {section.label}
            </option>
          ))}
        </select>
      </div>
      <nav
        aria-label="Report sections"
        className="hidden flex-nowrap items-center gap-x-1 overflow-x-auto border-b border-border bg-background/95 px-1 py-1.5 text-xs whitespace-nowrap backdrop-blur [scrollbar-width:none] lg:sticky lg:top-16 lg:z-10 lg:flex xl:hidden [&::-webkit-scrollbar]:hidden"
      >
        {sections.map((section) => (
          <a
            key={section.id}
            href={`#${section.id}`}
            onClick={() => revealSection(section.id)}
            aria-current={active === section.id ? "location" : undefined}
            className={cn(
              "inline-flex min-h-11 shrink-0 items-center border-b-2 px-2.5 py-1 transition-colors",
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
export function ReportRailNav({
  questions,
  sample = false,
}: {
  questions: { id: string; label: string }[];
  sample?: boolean;
}) {
  const active = useActiveSection();
  const sections = sectionsFor(sample);
  const current = (id: string) => (active === id ? "location" : undefined);

  return (
    <nav aria-label="Report sections" className="hidden flex-col gap-1 xl:flex">
      <p className="px-3 text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
        On this page
      </p>
      <ul className="flex flex-col gap-1 rounded-panel border border-border bg-surface p-2 shadow-[var(--shadow-low)]">
        {sections.map((section) => (
          <li key={section.id}>
            <a
              href={`#${section.id}`}
              onClick={() => revealSection(section.id)}
              aria-current={current(section.id)}
              className={cn(
                "flex min-h-11 items-center rounded-field px-3 py-2 text-sm transition-colors outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]",
                active === section.id
                  ? "bg-primary-subtle font-medium text-primary shadow-[inset_0_0_0_1px_color-mix(in_srgb,var(--color-primary)_30%,transparent)]"
                  : "text-text-secondary hover:bg-background hover:text-text-primary",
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
                className="flex min-h-11 items-center rounded-field px-3 py-1.5 pl-5 text-xs text-text-secondary transition-colors outline-none hover:bg-background hover:text-primary focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]"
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
