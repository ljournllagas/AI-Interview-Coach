"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useId, useRef, useState, type FormEvent, type ReactNode } from "react";

import { useAiAccess } from "@/components/ai/ai-access-provider";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { aiErrorMessage, isKeyStateError } from "@/lib/api/ai-errors";
import { apiFetch } from "@/lib/api/client";
import { ApiError, userMessage } from "@/lib/api/errors";
import { behavioralName, themeKeys } from "@/lib/interviews/behavioral";
import { addLines, maxQuestionLength, maxQuestions } from "@/lib/job-interviews/record";
import type { InterviewRecord, RecordQuestion } from "@/lib/job-interviews/types";

import { JobInterviewForm, type ProfileOption } from "./job-interview-form";

type Competency = { key: string; displayName: string };

const results = [
  ["waiting", "Waiting"],
  ["next_round", "Next round"],
  ["offer", "Offer"],
  ["rejected", "Rejected"],
  ["withdrew", "Withdrew"],
];

const questionTypes = [
  ["technical", "Technical"],
  ["design", "Design"],
  ["behavioral", "Behavioral"],
  ["coding", "Coding"],
];

const ratings = [
  ["", "Not rated"],
  ["went_well", "Went well"],
  ["went_badly", "Went badly"],
];

const saveMessages: Record<string, string> = {
  JOB_INTERVIEW_RECORD_CHANGED:
    "This record changed in another place. Reload to see the newest one.",
  JOB_INTERVIEW_CANCELLED: "This interview is cancelled, so its record cannot change.",
  JOB_INTERVIEW_NOT_YET: "The record opens on the interview date.",
  JOB_INTERVIEW_NOT_FOUND: "This interview date was not found.",
};

const isBehavioral = (key: string) => key === "behavioral" || key.startsWith("behavioral.");

function competencyName(key: string, competencies: Competency[]): string {
  if (key === "behavioral") return "Behavioral";
  return (
    behavioralName(key) ??
    competencies.find((competency) => competency.key === key)?.displayName ??
    key
  );
}

/** The form holds "" where the API holds null; a "behavioral" key is no theme. */
function toItem(question: RecordQuestion) {
  return {
    rowKey: question.id,
    id: question.id as string | undefined,
    question: question.question,
    myAnswer: question.myAnswer ?? "",
    selfRating: question.selfRating ?? "",
    competencyKey:
      question.competencyKey === "behavioral" ? "" : (question.competencyKey ?? ""),
    questionType: question.questionType as string,
    hasPracticeDrill: question.hasPracticeDrill,
  };
}

type Item = ReturnType<typeof toItem>;

const toDraft = (record: InterviewRecord) => ({
  result: record.result ?? "",
  notes: record.notes ?? "",
  items: record.questions.map(toItem),
});

type Draft = ReturnType<typeof toDraft>;

const toBody = (draft: Draft, recordedAt: string | null) => ({
  result: draft.result || null,
  notes: draft.notes || null,
  recordedAt,
  questions: draft.items.map((item) => ({
    id: item.id,
    question: item.question,
    myAnswer: item.myAnswer || null,
    selfRating: item.selfRating || null,
    competencyKey: item.competencyKey || null,
    questionType: item.questionType,
  })),
});

function PracticeButton({
  recordId,
  questionId,
  primary,
  disabled,
}: {
  recordId: string;
  questionId: string;
  primary: boolean;
  disabled?: boolean;
}) {
  const router = useRouter();
  const { refreshAiAccess } = useAiAccess();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function practice() {
    setBusy(true);
    setError(null);
    try {
      const drill = await apiFetch<{ id: string }>(
        `/api/v1/job-interviews/${recordId}/questions/${questionId}/practice-drills`,
        { method: "POST" },
      );
      router.push(`/practice/${drill.id}`);
    } catch (caught) {
      if (isKeyStateError(caught)) void refreshAiAccess();
      setError(aiErrorMessage(caught, "Couldn't start a practice drill. Try again."));
      setBusy(false);
    }
  }

  return (
    <div className="flex min-w-0 flex-col items-start gap-1">
      <Button
        type="button"
        variant={primary ? "default" : "outline"}
        disabled={disabled || busy}
        onClick={() => void practice()}
      >
        Practice this question
      </Button>
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}
    </div>
  );
}

function Field({ label, id, children }: { label: string; id: string; children: ReactNode }) {
  return (
    <div className="flex min-w-0 flex-col gap-1">
      <label htmlFor={id} className="field-label">
        {label}
      </label>
      {children}
    </div>
  );
}

export function RecordForm({
  initial,
  competencies,
  profiles,
}: {
  initial: InterviewRecord;
  /** The competencies of the row's profile; empty when they could not be loaded. */
  competencies: Competency[];
  /** The learner's selected Career Profiles. */
  profiles: ProfileOption[];
}) {
  const id = useId();
  const router = useRouter();
  const [saved, setSaved] = useState(initial);
  const [draft, setDraft] = useState(() => toDraft(initial));
  const [box, setBox] = useState("");
  const [notice, setNotice] = useState<{ overLimit: number; tooLong: boolean } | null>(null);
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState<{ code?: string; message: string } | null>(null);
  const [done, setDone] = useState(false);
  const [removing, setRemoving] = useState<string | null>(null);
  const [saveBlocked, setSaveBlocked] = useState(false);
  const [nextRound, setNextRound] = useState<"closed" | "open" | "added">("closed");
  const added = useRef(0);

  const dirty =
    box.trim() !== "" ||
    JSON.stringify(toBody(draft, null)) !== JSON.stringify(toBody(toDraft(saved), null));
  const wentBadly = saved.questions.filter((question) => question.selfRating === "went_badly");

  const change = (next: Partial<Draft>) => {
    setDone(false);
    setDraft((current) => ({ ...current, ...next }));
  };
  const changeItem = (rowKey: string, next: Partial<Item>) =>
    change({
      items: draft.items.map((item) => (item.rowKey === rowKey ? { ...item, ...next } : item)),
    });
  const remove = (rowKey: string) => {
    change({ items: draft.items.filter((item) => item.rowKey !== rowKey) });
    setRemoving(null);
  };

  async function askToRemove(item: Item) {
    if (item.hasPracticeDrill) return setRemoving(item.rowKey);
    if (!item.id) return remove(item.rowKey);
    // A drill can be newer than this page: Back shows a cached record, and another tab makes drills too.
    setBusy(true);
    let hasDrill = true; // when the check fails, ask
    try {
      const now = await apiFetch<InterviewRecord>(`/api/v1/job-interviews/${initial.id}/record`);
      hasDrill = now.questions.some(
        (question) => question.id === item.id && question.hasPracticeDrill,
      );
    } catch {}
    setBusy(false);
    if (hasDrill) setRemoving(item.rowKey);
    else remove(item.rowKey);
  }

  function addQuestions() {
    const lines = addLines(box, draft.items.length);
    change({
      items: [
        ...draft.items,
        ...lines.added.map((question) => ({
          rowKey: `new-${(added.current += 1)}`,
          id: undefined,
          question,
          myAnswer: "",
          selfRating: "",
          competencyKey: "",
          questionType: "technical",
          hasPracticeDrill: false,
        })),
      ],
    });
    setBox(lines.rest);
    setNotice(lines);
  }

  async function save() {
    // Only "Add questions" turns the box into questions, so a save would drop its text.
    const blocked = box.trim() !== "";
    setSaveBlocked(blocked);
    if (blocked) {
      setFailure(null);
      setDone(false);
      return;
    }
    setBusy(true);
    setFailure(null);
    setDone(false);
    try {
      const next = await apiFetch<InterviewRecord>(
        `/api/v1/job-interviews/${initial.id}/record`,
        {
          method: "PUT",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify(toBody(draft, saved.recordedAt)),
        },
      );
      setSaved(next);
      setDraft(toDraft(next));
      setDone(true);
      // Back navigation must not bring the record from before this save.
      router.refresh();
    } catch (caught) {
      const api = caught instanceof ApiError ? caught : null;
      const [field, errors] = Object.entries(api?.fieldErrors ?? {})[0] ?? [];
      const index = field?.match(/^questions\[(\d+)\]/)?.[1];
      const fieldMessage =
        errors && (index ? `Question ${Number(index) + 1}: ${errors[0]}` : errors[0]);
      setFailure({
        code: api?.code,
        message:
          saveMessages[api?.code ?? ""] ??
          fieldMessage ??
          userMessage(caught, "The record was not saved. Try again."),
      });
    } finally {
      setBusy(false);
    }
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    void save();
  }

  return (
    <div className="flex flex-col gap-6">
      <form onSubmit={submit} className="flex flex-col gap-4">
        <p className="text-sm text-text-secondary">
          Do not write names of people, or anything that you agreed to keep secret. Some companies
          ask you not to share their questions.
        </p>
        <fieldset disabled={busy} className="flex min-w-0 flex-col gap-4">
          <Field label="Result" id={`${id}-result`}>
            <select
              id={`${id}-result`}
              className="field-input sm:max-w-xs"
              value={draft.result}
              onChange={(event) => change({ result: event.target.value as Draft["result"] })}
            >
              <option value="">No result yet</option>
              {results.map(([value, text]) => (
                <option key={value} value={value}>
                  {text}
                </option>
              ))}
            </select>
          </Field>
          <Field label="Notes" id={`${id}-notes`}>
            <textarea
              id={`${id}-notes`}
              className="field-textarea"
              maxLength={2000}
              value={draft.notes}
              onChange={(event) => change({ notes: event.target.value })}
            />
          </Field>
          <Field label="Write one question on each line" id={`${id}-box`}>
            <textarea
              id={`${id}-box`}
              className="field-textarea"
              value={box}
              onChange={(event) => setBox(event.target.value)}
            />
          </Field>
          <div>
            <Button type="button" variant="outline" onClick={addQuestions}>
              Add questions
            </Button>
          </div>
          {notice && notice.overLimit > 0 && (
            <p role="alert" className="text-sm text-danger">
              {notice.overLimit} lines were not added. A record holds {maxQuestions} questions.
            </p>
          )}
          {notice?.tooLong && (
            <p role="alert" className="text-sm text-danger">
              A line is longer than 1,000 characters. Shorten it and add it again.
            </p>
          )}
          {dirty && saved.questions.length > 0 && (
            <p className="text-sm text-text-secondary">Save before you practice.</p>
          )}
          {draft.items.length > 0 && (
            <ul aria-label="Questions" className="flex flex-col gap-4">
              {draft.items.map((item, index) => {
                const field = `${id}-${item.rowKey}`;
                const behavioral = item.questionType === "behavioral";
                const stored = saved.questions.find((question) => question.id === item.id);
                const keys = behavioral
                  ? themeKeys
                  : competencies.map((competency) => competency.key).filter((key) => !isBehavioral(key));
                const storedKey = stored?.competencyKey;
                const options =
                  !behavioral && storedKey && !isBehavioral(storedKey) && !keys.includes(storedKey)
                    ? [...keys, storedKey]
                    : keys;
                return (
                  <li
                    key={item.rowKey}
                    className="flex min-w-0 flex-col gap-3 rounded-panel border border-border bg-surface p-4"
                  >
                    <Field label={`Question ${index + 1}`} id={`${field}-question`}>
                      <textarea
                        id={`${field}-question`}
                        className="field-textarea"
                        required
                        maxLength={maxQuestionLength}
                        value={item.question}
                        onChange={(event) =>
                          changeItem(item.rowKey, { question: event.target.value })
                        }
                      />
                    </Field>
                    <div className="grid gap-3 sm:grid-cols-2">
                      <Field label="Type" id={`${field}-type`}>
                        <select
                          id={`${field}-type`}
                          className="field-input"
                          value={item.questionType}
                          onChange={(event) =>
                            changeItem(item.rowKey, {
                              questionType: event.target.value,
                              competencyKey: "",
                            })
                          }
                        >
                          {questionTypes.map(([value, text]) => (
                            <option key={value} value={value}>
                              {text}
                            </option>
                          ))}
                        </select>
                      </Field>
                      <Field label={behavioral ? "Theme" : "Competency"} id={`${field}-key`}>
                        <select
                          id={`${field}-key`}
                          className="field-input"
                          value={item.competencyKey}
                          onChange={(event) =>
                            changeItem(item.rowKey, { competencyKey: event.target.value })
                          }
                        >
                          <option value="">{behavioral ? "No theme" : "Choose automatically"}</option>
                          {options.map((key) => (
                            <option key={key} value={key}>
                              {competencyName(key, competencies)}
                            </option>
                          ))}
                        </select>
                      </Field>
                    </div>
                    <Field label="Your answer" id={`${field}-answer`}>
                      <textarea
                        id={`${field}-answer`}
                        className="field-textarea"
                        maxLength={2000}
                        value={item.myAnswer}
                        onChange={(event) =>
                          changeItem(item.rowKey, { myAnswer: event.target.value })
                        }
                      />
                    </Field>
                    <fieldset className="flex flex-wrap gap-x-5">
                      <legend className="field-label">Your rating</legend>
                      {ratings.map(([value, text]) => (
                        <label key={value} className="flex min-h-11 items-center gap-2">
                          <input
                            type="radio"
                            className="radio"
                            name={`${field}-rating`}
                            checked={item.selfRating === value}
                            onChange={() => changeItem(item.rowKey, { selfRating: value })}
                          />
                          {text}
                        </label>
                      ))}
                    </fieldset>
                    <div className="flex flex-wrap items-start gap-2">
                      {stored && (
                        <PracticeButton
                          recordId={initial.id}
                          questionId={stored.id}
                          primary={stored.selfRating === "went_badly"}
                          disabled={dirty}
                        />
                      )}
                      <Button
                        type="button"
                        variant="destructiveOutline"
                        aria-label={`Remove question ${index + 1}`}
                        onClick={() => void askToRemove(item)}
                      >
                        Remove
                      </Button>
                    </div>
                  </li>
                );
              })}
            </ul>
          )}
        </fieldset>
        {failure && (
          <div role="alert" className="flex flex-wrap items-center gap-3">
            <p className="text-sm text-danger">{failure.message}</p>
            <Button type="button" variant="outline" onClick={() => void save()}>
              Try again
            </Button>
            {failure.code === "JOB_INTERVIEW_NOT_FOUND" && (
              <Link href="/progress" className="tap-link text-primary underline">
                Go to Progress
              </Link>
            )}
          </div>
        )}
        {saveBlocked && box.trim() !== "" && (
          <p role="alert" className="text-sm text-danger">
            The box still holds text that is not saved. Press Add questions or clear the box, then
            save.
          </p>
        )}
        <div className="flex flex-wrap items-center gap-3">
          <Button type="submit" disabled={busy}>
            Save
          </Button>
          <p role="status" className="text-sm text-text-secondary">
            {done && "Saved."}
          </p>
        </div>
      </form>

      {saved.result === "next_round" &&
        (nextRound === "open" ? (
          <Card>
            <CardContent>
              <JobInterviewForm
                jobDescriptionId={saved.jobDescriptionId ?? undefined}
                profiles={profiles}
                defaultProfileKey={saved.careerProfileKey}
                defaultTargetLevel={saved.targetLevel}
                onSaved={() => setNextRound("added")}
                onCancel={() => setNextRound("closed")}
              />
            </CardContent>
          </Card>
        ) : nextRound === "added" ? (
          <p role="status" className="text-text-primary">
            The next round was added.
          </p>
        ) : (
          <div>
            <Button variant="outline" onClick={() => setNextRound("open")}>
              Add the next round
            </Button>
          </div>
        ))}

      {saved.result === "rejected" && (
        <section aria-label="After a rejection" className="flex flex-col gap-3">
          <p className="text-text-primary">This result does not change your progress here.</p>
          {wentBadly.map((question) => (
            <div key={question.id} className="flex flex-col items-start gap-2">
              <p className="break-words text-text-primary">{question.question}</p>
              <PracticeButton
                recordId={initial.id}
                questionId={question.id}
                primary
                disabled={dirty}
              />
            </div>
          ))}
        </section>
      )}

      <Dialog
        open={removing !== null}
        onOpenChange={(open) => {
          if (!open) setRemoving(null);
        }}
      >
        <DialogContent showCloseButton={false}>
          <DialogHeader>
            <DialogTitle className="text-lg font-semibold">Remove this question?</DialogTitle>
          </DialogHeader>
          <DialogDescription className="text-text-secondary">
            Its practice drills are deleted when you save.
          </DialogDescription>
          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => setRemoving(null)}>
              Cancel
            </Button>
            <Button type="button" variant="destructive" onClick={() => removing && remove(removing)}>
              Remove
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}

/** A saved record of a cancelled interview: text and practice actions only. */
export function RecordReadOnly({
  record,
  competencies,
}: {
  record: InterviewRecord;
  competencies: Competency[];
}) {
  const result = results.find(([value]) => value === record.result)?.[1];

  return (
    <div className="flex flex-col gap-4 break-words">
      <dl className="flex flex-col gap-2">
        <div>
          <dt className="field-label">Result</dt>
          <dd>{result ?? "No result yet"}</dd>
        </div>
        {record.notes && (
          <div>
            <dt className="field-label">Notes</dt>
            <dd className="whitespace-pre-wrap">{record.notes}</dd>
          </div>
        )}
      </dl>
      {record.questions.length > 0 && (
        <ul aria-label="Questions" className="flex flex-col gap-4">
          {record.questions.map((question) => (
            <li
              key={question.id}
              className="flex min-w-0 flex-col items-start gap-2 rounded-panel border border-border bg-surface p-4"
            >
              <p className="whitespace-pre-wrap text-text-primary">{question.question}</p>
              <p className="text-sm text-text-secondary">
                {[
                  questionTypes.find(([value]) => value === question.questionType)?.[1],
                  question.competencyKey && competencyName(question.competencyKey, competencies),
                  ratings.find(([value]) => value === (question.selfRating ?? ""))?.[1],
                ]
                  .filter(Boolean)
                  .join(" · ")}
              </p>
              {question.myAnswer && <p className="whitespace-pre-wrap">{question.myAnswer}</p>}
              <PracticeButton
                recordId={record.id}
                questionId={question.id}
                primary={question.selfRating === "went_badly"}
              />
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
