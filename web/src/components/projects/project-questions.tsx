"use client";

import { useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";

import {
  EMPTY_CHECKLIST,
  KeyPointsChecklist,
  toggleChecklist,
} from "@/components/drills/key-points-checklist";
import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import { renderInlineCode } from "@/lib/glossary/inline-code";
import type { Project, ProjectQuestion } from "@/lib/projects/types";
import { clearDraft, readDraft, writeDraft } from "@/lib/unsaved-drafts";
import { useUnsavedChanges } from "@/lib/use-unsaved-changes";

export function ProjectQuestions({
  project,
  accountKey,
  open,
  initialAnswers,
}: {
  project: Project;
  accountKey: string | null;
  open: boolean;
  initialAnswers: Record<string, string>;
}) {
  return (
    <section className="flex min-w-0 flex-col gap-3">
      <h2 className="font-heading text-base font-semibold text-text-primary">
        {open
          ? "Explain your project. Ten questions that an interviewer can ask."
          : "These open when step 5 is done. You need something to talk about first."}
      </h2>
      <ul className="flex flex-col gap-3 empty:hidden">
        {project.questions.map((question, index) => {
          const stepIndex = project.steps.findIndex((step) => step.id === question.stepId);
          return (
            <Question
              key={question.id}
              projectKey={project.projectKey}
              accountKey={accountKey}
              question={question}
              number={index + 1}
              stepLine={stepIndex < 0 ? null : `Needs step ${stepIndex + 1}: ${project.steps[stepIndex].title}`}
              open={open}
              initialAnswer={initialAnswers[question.id] ?? ""}
            />
          );
        })}
      </ul>
    </section>
  );
}

function Question({
  projectKey,
  accountKey,
  question,
  number,
  stepLine,
  open,
  initialAnswer,
}: {
  projectKey: string;
  accountKey: string | null;
  question: ProjectQuestion;
  number: number;
  stepLine: string | null;
  open: boolean;
  initialAnswer: string;
}) {
  const [text, setText] = useState(initialAnswer);
  const [saved, setSaved] = useState(initialAnswer);
  const [status, setStatus] = useState<"" | "saving" | "saved">("");
  const [error, setError] = useState<string | null>(null);
  const [checklist, setChecklist] = useState(EMPTY_CHECKLIST);
  const saving = useRef(false);
  const router = useRouter();
  const dirty = text.trim() !== saved;
  useUnsavedChanges(dirty);

  // A new load of the page can fail, so unsaved notes also stay in the tab.
  const draftKey = accountKey ? `project-note:${accountKey}:${projectKey}:${question.id}` : null;
  const [restored, setRestored] = useState(false);
  // The saved note that a restored draft started from; null when nothing was restored.
  const [restoredFrom, setRestoredFrom] = useState<string | null>(null);

  /* eslint-disable react-hooks/set-state-in-effect -- one-time restore of a saved draft */
  useEffect(() => {
    const draft = draftKey ? readDraft<{ text: string; base: string }>(draftKey) : null;
    if (typeof draft?.text === "string") {
      setText(draft.text);
      setRestoredFrom(draft.base);
    }
    setRestored(true);
  }, [draftKey]);
  /* eslint-enable react-hooks/set-state-in-effect */

  useEffect(() => {
    if (!restored || !draftKey) return;
    if (dirty) writeDraft(draftKey, { text, base: restoredFrom ?? saved });
    else clearDraft(draftKey);
  }, [restored, draftKey, dirty, text, restoredFrom, saved]);

  // A locked question stays on the page while it holds a saved or an unsaved answer.
  if (!open && !dirty && !saved) return null;

  async function save() {
    if (saving.current) return;
    saving.current = true;
    const answer = text.trim();
    setStatus("saving");
    setError(null);
    try {
      await apiFetch(`/api/v1/projects/${projectKey}/answers/${question.id}`, {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ answer }),
      });
      setSaved(answer);
      setRestoredFrom(null);
      setStatus("saved");
      // Back restores the page as first loaded, and a save from there would overwrite newer notes.
      router.refresh();
    } catch (caught) {
      setStatus("");
      setError(userMessage(caught, "Couldn't save your notes. Try again."));
    } finally {
      saving.current = false;
    }
  }

  const headingId = `project-question-${question.id}`;
  const helpId = `${headingId}-help`;
  const covered = question.points.filter((_, index) => checklist.checked[index]).length;

  return (
    <li className="flex min-w-0 flex-col gap-2 rounded-panel border border-border bg-card p-4">
      <p className="text-xs text-text-muted">{`Question ${number}`}</p>
      <h3 id={headingId} className="font-heading text-sm font-semibold text-text-primary">
        {renderInlineCode(question.text)}
      </h3>
      {stepLine && <p className="text-xs text-text-muted">{stepLine}</p>}
      {open || dirty ? (
        <>
          <p id={helpId} className="max-w-prose text-sm text-text-secondary">
            Say it out loud first. You can write notes here. Only you can see them.
          </p>
          {dirty && restoredFrom !== null && (
            <div className="flex max-w-prose flex-col gap-1 text-sm text-text-secondary">
              <p role="status">
                {restoredFrom === saved
                  ? "Restored your unsaved notes. They are not saved yet."
                  : "Restored your unsaved notes. The saved note changed after you typed them. Save notes replaces it with the text in the box."}
              </p>
              {restoredFrom !== saved && <p className="border-l-2 border-border pl-3 whitespace-pre-wrap">{saved}</p>}
            </div>
          )}
          <textarea
            aria-labelledby={headingId}
            aria-describedby={helpId}
            value={text}
            onChange={(event) => {
              setText(event.target.value);
              setStatus((current) => (current === "saved" ? "" : current));
            }}
            maxLength={2000}
            rows={4}
            className="field-textarea"
          />
          <Button
            variant="outline"
            className="min-h-11 self-start"
            aria-disabled={status === "saving" || undefined}
            onClick={save}
          >
            Save notes
          </Button>
          <p role="status" className="min-h-5 text-xs font-medium text-text-muted">
            {status === "saving" ? "Saving…" : status === "saved" && !dirty ? "Notes saved." : ""}
          </p>
          {error && (
            <p role="alert" className="text-sm font-medium text-danger">
              {error}
            </p>
          )}
          <details>
            <summary className="flex min-h-11 cursor-pointer items-center text-sm font-medium text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]">
              Show what a strong answer covers
            </summary>
            <KeyPointsChecklist
              idPrefix={headingId}
              legend="Tick each point your answer covered."
              points={question.points.map((point) => renderInlineCode(point))}
              checked={checklist.checked}
              onCheckedChange={(index, value) =>
                setChecklist((current) => toggleChecklist(current, index, value))
              }
              ratingLabels={[]}
              touched={checklist.touched}
              summary={
                !checklist.touched
                  ? ""
                  : covered === question.points.length
                    ? "You covered all three. Now say it again without your notes."
                    : `You covered ${covered} of ${question.points.length}.`
              }
            />
          </details>
        </>
      ) : (
        <p className="max-w-prose text-sm whitespace-pre-wrap text-text-secondary">{saved}</p>
      )}
    </li>
  );
}
