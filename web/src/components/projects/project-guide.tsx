"use client";

import { ChevronRight } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useRef, useState } from "react";

import { ProjectQuestions } from "@/components/projects/project-questions";
import { Button } from "@/components/ui/button";
import { PageHeader } from "@/components/ui/page-header";
import { apiFetch } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import { prepBankQuestionHref } from "@/lib/career-profiles/links";
import { renderInlineCode } from "@/lib/glossary/inline-code";
import { projectStatus, questionsOpen, stepDoneCount } from "@/lib/projects/progress";
import type { ProjectProgress, ProjectStep } from "@/lib/projects/types";

const summaryClassName =
  "flex min-h-11 cursor-pointer list-none items-center gap-2 rounded-field outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]";
const linkClassName =
  "inline-flex min-h-11 items-center self-start text-sm font-medium break-words text-primary hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]";

export function ProjectGuide({
  profileKey,
  accountKey,
  progress,
  competencyNames,
}: {
  profileKey: string;
  accountKey: string | null;
  progress: ProjectProgress;
  competencyNames: Record<string, string> | null;
}) {
  const { project } = progress;
  const [done, setDone] = useState<ReadonlySet<string>>(() => new Set(progress.doneIds));
  // Set once, so a later tick never closes the step that the learner reads.
  const [openStepId] = useState(() => projectStatus(project, new Set(progress.doneIds)).next?.id);

  function setCheck(id: string, checked: boolean) {
    setDone((current) => {
      const next = new Set(current);
      if (checked) next.add(id);
      else next.delete(id);
      return next;
    });
  }

  return (
    <div className="flex min-w-0 flex-col gap-6 break-words">
      <div className="flex flex-col gap-2">
        <PageHeader
          title={project.title}
          description="You build it on your own computer and keep it in your own GitHub. This page keeps your place."
        />
        <p className="max-w-xl text-sm text-text-muted">The app does not look at your code. You tick what is done.</p>
      </div>
      <div className="flex max-w-prose flex-col gap-3 text-sm leading-relaxed text-text-secondary">
        <p>{renderInlineCode(project.story)}</p>
        <ol aria-label="Rules" className="list-decimal pl-5 text-text-primary">
          {project.rules.map((rule) => (
            <li key={rule}>{renderInlineCode(rule)}</li>
          ))}
        </ol>
        <p>{renderInlineCode(project.tools)}</p>
        <p>{renderInlineCode(project.aiNote)}</p>
      </div>
      <div className="flex flex-col gap-3">
        {project.steps.map((step, index) => (
          <Step
            key={step.id}
            profileKey={profileKey}
            projectKey={project.projectKey}
            step={step}
            number={index + 1}
            done={done}
            initiallyOpen={step.id === openStepId}
            competencyNames={competencyNames}
            onCheck={setCheck}
          />
        ))}
      </div>
      <ProjectQuestions
        project={project}
        accountKey={accountKey}
        open={questionsOpen(project, done)}
        initialAnswers={progress.answers}
      />
      {projectStatus(project, done).next === null && <EndBlock cvLine={project.cvLine} />}
    </div>
  );
}

function EndBlock({ cvLine }: { cvLine: string }) {
  const [copy, setCopy] = useState<"" | "copied" | "failed">("");

  async function copyLine() {
    setCopy("");
    try {
      await navigator.clipboard.writeText(cvLine);
      setCopy("copied");
    } catch {
      setCopy("failed");
    }
  }

  return (
    <section className="flex flex-col items-start gap-3">
      <h2 className="font-heading text-base font-semibold text-text-primary">
        You built it, and you can explain it. Put the link on your CV.
      </h2>
      <Button className="min-h-11" onClick={copyLine}>
        Copy a line for your CV
      </Button>
      <p role="status" className="text-sm font-medium text-success">
        {copy === "copied" ? "Copied." : ""}
      </p>
      {copy === "failed" && (
        <>
          <p role="alert" className="text-sm font-medium text-danger">
            Couldn&apos;t copy. Select the line and copy it.
          </p>
          <p className="max-w-prose select-all text-sm text-text-primary">{cvLine}</p>
        </>
      )}
    </section>
  );
}

function Step({
  profileKey,
  projectKey,
  step,
  number,
  done,
  initiallyOpen,
  competencyNames,
  onCheck,
}: {
  profileKey: string;
  projectKey: string;
  step: ProjectStep;
  number: number;
  done: ReadonlySet<string>;
  initiallyOpen: boolean;
  competencyNames: Record<string, string> | null;
  onCheck: (id: string, checked: boolean) => void;
}) {
  const router = useRouter();
  const savingRef = useRef(new Set<string>());
  const [saving, setSaving] = useState<ReadonlySet<string>>(new Set());
  const [saved, setSaved] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const count = stepDoneCount(step, done);
  const allDone = count === step.checks.length;
  const readings = [...step.readFirst, ...(allDone && step.readAfter ? [step.readAfter] : [])];

  async function toggle(id: string, checked: boolean) {
    if (savingRef.current.has(id)) return;
    savingRef.current.add(id);
    setSaving(new Set(savingRef.current));
    setSaved(false);
    setError(null);
    onCheck(id, checked);
    try {
      await apiFetch(`/api/v1/projects/${projectKey}/checks/${id}`, {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ done: checked }),
      });
      setSaved(true);
      // Back restores the page as first loaded; this drops that copy.
      router.refresh();
    } catch (caught) {
      onCheck(id, !checked);
      setError(userMessage(caught, "Couldn't save your tick. Try again."));
    } finally {
      savingRef.current.delete(id);
      setSaving(new Set(savingRef.current));
    }
  }

  return (
    <details open={initiallyOpen} className="group/step min-w-0 rounded-panel border border-border bg-card px-4 py-1">
      <summary className={summaryClassName}>
        <ChevronRight aria-hidden className="size-4 shrink-0 transition-transform group-open/step:rotate-90" />
        <h2 className="min-w-0 font-heading text-base font-semibold text-text-primary">
          {`Step ${number} · ${step.title} · ${allDone ? "Done" : `${count} of ${step.checks.length}`}`}
        </h2>
      </summary>
      <div className="flex max-w-prose flex-col gap-3 pb-3 text-sm leading-relaxed text-text-secondary">
        <p>{renderInlineCode(step.build)}</p>
        {step.safety && <p className="font-medium text-text-primary">{renderInlineCode(step.safety)}</p>}
        <ul className="flex flex-col">
          {step.checks.map((check) => (
            <li key={check.id}>
              <label className="flex min-h-11 cursor-pointer items-center gap-2 text-text-primary">
                <input
                  type="checkbox"
                  checked={done.has(check.id)}
                  aria-disabled={saving.has(check.id) || undefined}
                  onChange={(event) => toggle(check.id, event.target.checked)}
                  className="size-4 shrink-0 accent-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
                />
                <span className="min-w-0">{renderInlineCode(check.text)}</span>
              </label>
            </li>
          ))}
        </ul>
        <p role="status" className="min-h-5 text-xs font-medium text-text-muted">
          {saving.size > 0 ? "Saving…" : saved && !error ? "Saved" : ""}
        </p>
        {error && (
          <p role="alert" className="text-sm font-medium text-danger">
            {error}
          </p>
        )}
        <details className="group/hint">
          <summary className={`${summaryClassName} font-medium text-primary`}>
            <ChevronRight aria-hidden className="size-3.5 shrink-0 transition-transform group-open/hint:rotate-90" />
            I am stuck, show me a hint
          </summary>
          <p>{renderInlineCode(step.hint)}</p>
        </details>
        <div className="flex flex-col">
          {step.links?.map((link) => (
            <a key={link.url} href={link.url} target="_blank" rel="noreferrer" className={linkClassName}>
              {link.title} (opens in a new tab)
            </a>
          ))}
          {readings.map((reading, index) => {
            const name = competencyNames?.[reading.competencyKey];
            return (
              <Link
                key={reading.questionId}
                href={prepBankQuestionHref(profileKey, reading.competencyKey, reading.questionId)}
                className={linkClassName}
              >
                {name ? `Read first: ${name}` : `Read first, question ${index + 1}`}
              </Link>
            );
          })}
        </div>
      </div>
    </details>
  );
}
