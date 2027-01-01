"use client";

import { useRouter } from "next/navigation";
import { useCallback, useEffect, useRef, useState, type FormEvent } from "react";

import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { setArrival } from "@/lib/arrival";
import { inlineCodeHeadingClassName, renderInlineCode } from "@/lib/glossary/inline-code";
import type { KnowledgeCheckAttemptView } from "@/lib/knowledge-check/types";

/** The server closed the attempt under this page. */
const CLOSED = ["KNOWLEDGE_CHECK_SUBMITTED", "KNOWLEDGE_CHECK_NOT_OFFERED"];

const json = { "Content-Type": "application/json" };

/** The saves still running for each attempt, also after its form has closed. */
const running = new Map<string, Promise<unknown>>();

export function AttemptForm({ attempt }: { attempt: KnowledgeCheckAttemptView }) {
  const router = useRouter();
  const [choices, setChoices] = useState<Record<string, number>>(attempt.answers);
  const [unsaved, setUnsaved] = useState<Record<string, boolean>>({});
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);
  // The page data can be old, so Submit waits for the saved answers.
  const [loaded, setLoaded] = useState<"loading" | "ready" | "failed">("loading");
  const saves = useRef<Record<string, Promise<void>>>({});
  const path = `/api/v1/knowledge-check-attempts/${attempt.id}`;
  const answered = attempt.questions.filter(({ id }) => choices[id] !== undefined).length;
  const missing = attempt.questions.length - answered;
  const blocked = busy || missing > 0 || loaded !== "ready";

  // Browser Back shows the page data of the first load, so ask the server what it holds now.
  const load = useCallback(async () => {
    try {
      await running.get(attempt.id);
      const latest = await apiFetch<KnowledgeCheckAttemptView>(path);
      if (latest.submittedAt || !latest.offered) return router.refresh();
      setChoices((current) => ({
        ...latest.answers,
        // A choice made on this page is newer than the server's answer.
        ...Object.fromEntries(Object.keys(saves.current).map((id) => [id, current[id]!])),
      }));
      setLoaded("ready");
    } catch {
      setLoaded("failed");
    }
  }, [attempt.id, path, router]);

  useEffect(() => {
    void load();
  }, [load]);

  function reload() {
    setLoaded("loading");
    void load();
  }

  /** True if the failure means that the page must show the new state of the attempt. */
  function reloadIfClosed(error: unknown) {
    const closed = error instanceof ApiError && CLOSED.includes(error.code ?? "");
    if (closed) router.refresh();
    return closed;
  }

  async function save(questionId: string, option: number) {
    try {
      await apiFetch(`${path}/answers/${encodeURIComponent(questionId)}`, {
        method: "PUT",
        headers: json,
        body: JSON.stringify({ option }),
      });
      setUnsaved((current) => ({ ...current, [questionId]: false }));
    } catch (error) {
      if (!reloadIfClosed(error)) setUnsaved((current) => ({ ...current, [questionId]: true }));
    }
  }

  function choose(questionId: string, option: number) {
    setChoices((current) => ({ ...current, [questionId]: option }));
    // One after another for each question, so an older choice cannot land last.
    saves.current[questionId] = (saves.current[questionId] ?? Promise.resolve()).then(() =>
      save(questionId, option),
    );
    running.set(attempt.id, Promise.all([running.get(attempt.id), saves.current[questionId]]));
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (blocked) return;
    setBusy(true);
    setFailed(false);
    try {
      await apiFetch(`${path}/submit`, {
        method: "POST",
        headers: json,
        body: JSON.stringify({
          answers: attempt.questions.map(({ id }) => ({ questionId: id, option: choices[id] })),
        }),
      });
      setArrival(`/certificates/attempts/${attempt.id}`);
      // Stays busy: the result replaces this form.
      router.refresh();
    } catch (error) {
      if (!reloadIfClosed(error)) setFailed(true);
      setBusy(false);
    }
  }

  return (
    <form onSubmit={(event) => void submit(event)} className="flex flex-col gap-6">
      <p className="text-sm text-text-secondary">{`${answered} of ${attempt.questions.length} answered`}</p>
      {attempt.questions.map((question, index) => (
        <fieldset key={question.id} className="min-w-0 border-t border-border pt-4">
          <legend className="float-left mb-2 w-full text-base font-medium break-words text-text-primary">
            {`${index + 1}. `}
            {renderInlineCode(question.text, inlineCodeHeadingClassName)}
          </legend>
          <div className="clear-left flex flex-col">
            {question.options.map((option, optionIndex) => (
              <label
                key={optionIndex}
                className="flex min-h-11 cursor-pointer items-center gap-3 py-1 text-sm text-text-primary"
              >
                <input
                  type="radio"
                  name={question.id}
                  className="radio shrink-0"
                  checked={choices[question.id] === optionIndex}
                  onChange={() => choose(question.id, optionIndex)}
                />
                <span className="min-w-0 break-words">{renderInlineCode(option)}</span>
              </label>
            ))}
          </div>
          {unsaved[question.id] && (
            <p role="alert" className="text-sm text-danger">
              Your answer was not saved. Submit still sends it.
            </p>
          )}
        </fieldset>
      ))}
      <div className="flex flex-col items-start gap-2 border-t border-border pt-4">
        {missing > 0 && (
          <p className="text-sm text-text-secondary">{`Answer ${missing} more to submit.`}</p>
        )}
        {loaded === "failed" && (
          <>
            <p role="alert" className="text-sm text-danger">
              Your saved answers did not load. Try again before you submit.
            </p>
            <Button type="button" variant="outline" onClick={reload}>
              Try again
            </Button>
          </>
        )}
        {failed && (
          <p role="alert" className="text-sm text-danger">
            Your answers were not submitted. Try again.
          </p>
        )}
        {/* Not `disabled`: that would move focus to <body> after a failure. */}
        <Button type="submit" aria-disabled={blocked} className={blocked ? "opacity-50" : undefined}>
          Submit
        </Button>
      </div>
    </form>
  );
}
