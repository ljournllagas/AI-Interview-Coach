"use client";

import Link from "next/link";
import { useState } from "react";

import { MarkdownEditor } from "@/components/markdown/markdown-editor";
import { MarkdownView } from "@/components/markdown/markdown-view";
import { StudyQuiz } from "@/components/study/study-quiz";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { apiFetch, type Bootstrap } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import { formatManilaDate } from "@/lib/dates";
import type {
  StudyCitation,
  StudyLearningRecordView,
  StudyLessonView,
  StudyResourceKind,
  StudyResourceView,
  StudyWorkspaceView,
} from "@/lib/study/types";

const resourceKindLabels: Record<string, string> = {
  knowledge: "Knowledge",
  community: "Community",
};

function kindLabel(kind: string): string {
  return resourceKindLabels[kind] ?? "Resource";
}

function CitationList({ citations }: { citations: StudyCitation[] }) {
  if (citations.length === 0) {
    return <p className="text-xs text-text-muted">No citations.</p>;
  }

  return (
    <div className="flex flex-col gap-1">
      <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">Sources</p>
      <ul className="flex flex-wrap gap-2">
        {citations.map((citation) => (
          <li
            key={`${citation.kind}-${citation.sourceId}`}
            className="rounded-full border border-border bg-surface px-2 py-0.5 text-xs text-text-secondary"
          >
            {citation.label}
          </li>
        ))}
      </ul>
    </div>
  );
}

function ResourceForm({
  initial,
  onSave,
  onCancel,
  saveLabel,
}: {
  initial?: StudyResourceView;
  onSave: (input: {
    kind: StudyResourceKind;
    title: string;
    url: string | null;
    notes: string;
  }) => Promise<void>;
  onCancel: () => void;
  saveLabel: string;
}) {
  const [kind, setKind] = useState<StudyResourceKind>(
    initial?.kind === "community" ? "community" : "knowledge",
  );
  const [title, setTitle] = useState(initial?.title ?? "");
  const [url, setUrl] = useState(initial?.url ?? "");

  return (
    <div className="flex flex-col gap-3 rounded-field border border-border-control p-3">
      <div className="grid gap-3 sm:grid-cols-2">
        <div className="flex flex-col gap-1.5">
          <label
            htmlFor={`resource-kind-${initial?.id ?? "new"}`}
            className="text-sm font-medium text-text-primary"
          >
            Resource type
          </label>
          <select
            id={`resource-kind-${initial?.id ?? "new"}`}
            value={kind}
            onChange={(event) => setKind(event.target.value as StudyResourceKind)}
            className="min-h-11 rounded-field border border-border-control bg-surface px-3 text-sm text-text-primary"
          >
            <option value="knowledge">Knowledge</option>
            <option value="community">Community</option>
          </select>
        </div>
        <div className="flex flex-col gap-1.5">
          <label htmlFor={`resource-title-${initial?.id ?? "new"}`} className="text-sm font-medium text-text-primary">
            Resource title
          </label>
          <input
            id={`resource-title-${initial?.id ?? "new"}`}
            value={title}
            maxLength={200}
            onChange={(event) => setTitle(event.target.value)}
            className="min-h-11 rounded-field border border-border-control bg-surface px-3 text-sm text-text-primary"
          />
        </div>
      </div>
      <div className="flex flex-col gap-1.5">
        <label htmlFor={`resource-url-${initial?.id ?? "new"}`} className="text-sm font-medium text-text-primary">
          Resource URL (optional)
        </label>
        <input
          id={`resource-url-${initial?.id ?? "new"}`}
          value={url}
          type="url"
          maxLength={2000}
          placeholder="https://example.com/guide"
          onChange={(event) => setUrl(event.target.value)}
          className="min-h-11 rounded-field border border-border-control bg-surface px-3 text-sm text-text-primary"
        />
      </div>
      <MarkdownEditor
        label="Resource notes"
        value={initial?.notes ?? ""}
        onSave={(draft) =>
          onSave({
            kind,
            title,
            url: url.trim() === "" ? null : url.trim(),
            notes: draft,
          })
        }
        onCancel={onCancel}
        saveLabel={saveLabel}
        fallbackError="Couldn't save the resource. Check the title and URL."
        rows={4}
      />
    </div>
  );
}

function RecordForm({
  initial,
  onSave,
  onCancel,
  saveLabel,
  bodyLabel,
}: {
  initial?: StudyLearningRecordView;
  onSave: (title: string, bodyMarkdown: string) => Promise<void>;
  onCancel: () => void;
  saveLabel: string;
  bodyLabel: string;
}) {
  const [title, setTitle] = useState(initial?.title ?? "");
  const titleId = `record-title-${initial?.id ?? "new"}`;

  return (
    <div className="flex flex-col gap-3 rounded-field border border-border-control p-3">
      <div className="flex flex-col gap-1.5">
        <label htmlFor={titleId} className="text-sm font-medium text-text-primary">
          Record title
        </label>
        <input
          id={titleId}
          value={title}
          maxLength={200}
          onChange={(event) => setTitle(event.target.value)}
          className="min-h-11 rounded-field border border-border-control bg-surface px-3 text-sm text-text-primary"
        />
      </div>
      <MarkdownEditor
        label={bodyLabel}
        value={initial?.bodyMarkdown ?? ""}
        onSave={(draft) => onSave(title, draft)}
        onCancel={onCancel}
        saveLabel={saveLabel}
        fallbackError="Couldn't save the learning record. Add a title and try again."
        rows={4}
      />
    </div>
  );
}

export function StudyWorkspace({
  initial,
  aiConsentState,
  budgetExhausted,
}: {
  initial: StudyWorkspaceView;
  aiConsentState: Bootstrap["aiConsentState"];
  budgetExhausted: boolean;
}) {
  const [workspace, setWorkspace] = useState(initial);
  const [error, setError] = useState<string | null>(null);
  const [addingResource, setAddingResource] = useState(false);
  const [editingResourceId, setEditingResourceId] = useState<string | null>(null);
  const [deletingResourceId, setDeletingResourceId] = useState<string | null>(null);
  const [generatingLesson, setGeneratingLesson] = useState(false);
  const [generatingReference, setGeneratingReference] = useState(false);
  const [completingLessonId, setCompletingLessonId] = useState<string | null>(null);
  const [addingRecord, setAddingRecord] = useState(false);
  const [editingRecordId, setEditingRecordId] = useState<string | null>(null);
  const [deletingRecordId, setDeletingRecordId] = useState<string | null>(null);

  const reload = async () => {
    const fresh = await apiFetch<StudyWorkspaceView>(`/api/v1/study-workspaces/${workspace.id}`);
    setWorkspace(fresh);
  };

  const saveWorkspace = async (missionMarkdown: string, notesMarkdown: string) => {
    setError(null);
    const updated = await apiFetch<StudyWorkspaceView>(
      `/api/v1/study-workspaces/${workspace.id}`,
      {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          topic: workspace.topic,
          missionMarkdown,
          notesMarkdown,
        }),
      },
    );
    setWorkspace(updated);
  };

  const addResource = async (input: {
    kind: StudyResourceKind;
    title: string;
    url: string | null;
    notes: string;
  }) => {
    setError(null);
    await apiFetch<StudyResourceView>(
      `/api/v1/study-workspaces/${workspace.id}/resources`,
      {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(input),
      },
    );
    await reload();
    setAddingResource(false);
  };

  const updateResource = async (
    resourceId: string,
    input: { kind: StudyResourceKind; title: string; url: string | null; notes: string },
  ) => {
    setError(null);
    await apiFetch<StudyResourceView>(
      `/api/v1/study-workspaces/${workspace.id}/resources/${resourceId}`,
      {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(input),
      },
    );
    await reload();
    setEditingResourceId(null);
  };

  const deleteResource = async (resourceId: string) => {
    if (deletingResourceId) return;
    setError(null);
    setDeletingResourceId(resourceId);
    try {
      await apiFetch<void>(
        `/api/v1/study-workspaces/${workspace.id}/resources/${resourceId}`,
        { method: "DELETE" },
      );
      await reload();
    } catch (caught) {
      setError(userMessage(caught, "Couldn't delete the resource. Try again."));
    } finally {
      setDeletingResourceId(null);
    }
  };

  const generateLesson = async () => {
    if (generatingLesson || lessonDisabledReason !== null) return;
    setError(null);
    setGeneratingLesson(true);
    try {
      await apiFetch<StudyLessonView>(
        `/api/v1/study-workspaces/${workspace.id}/lessons/generate`,
        { method: "POST" },
      );
      await reload();
    } catch (caught) {
      setError(userMessage(caught, "Couldn't generate a lesson. Try again."));
    } finally {
      setGeneratingLesson(false);
    }
  };

  const generateReference = async () => {
    if (generatingReference || referenceDisabledReason !== null) return;
    setError(null);
    setGeneratingReference(true);
    try {
      await apiFetch(`/api/v1/study-workspaces/${workspace.id}/reference-docs/generate`, {
        method: "POST",
      });
      await reload();
    } catch (caught) {
      setError(userMessage(caught, "Couldn't generate a reference. Try again."));
    } finally {
      setGeneratingReference(false);
    }
  };

  const completeLesson = async (lessonId: string) => {
    if (completingLessonId) return;
    setError(null);
    setCompletingLessonId(lessonId);
    try {
      const completed = await apiFetch<StudyLessonView>(
        `/api/v1/study-lessons/${lessonId}/complete`,
        { method: "POST" },
      );
      setWorkspace((current) => ({
        ...current,
        lessons: current.lessons.map((lesson) =>
          lesson.id === completed.id ? completed : lesson,
        ),
      }));
    } catch (caught) {
      setError(userMessage(caught, "Couldn't complete the lesson. Try again."));
    } finally {
      setCompletingLessonId(null);
    }
  };

  const addRecord = async (title: string, bodyMarkdown: string) => {
    setError(null);
    await apiFetch<StudyLearningRecordView>(
      `/api/v1/study-workspaces/${workspace.id}/learning-records`,
      {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ title, bodyMarkdown }),
      },
    );
    await reload();
    setAddingRecord(false);
  };

  const updateRecord = async (recordId: string, title: string, bodyMarkdown: string) => {
    setError(null);
    await apiFetch<StudyLearningRecordView>(
      `/api/v1/study-workspaces/${workspace.id}/learning-records/${recordId}`,
      {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ title, bodyMarkdown }),
      },
    );
    await reload();
    setEditingRecordId(null);
  };

  const deleteRecord = async (recordId: string) => {
    if (deletingRecordId) return;
    setError(null);
    setDeletingRecordId(recordId);
    try {
      await apiFetch<void>(
        `/api/v1/study-workspaces/${workspace.id}/learning-records/${recordId}`,
        { method: "DELETE" },
      );
      await reload();
    } catch (caught) {
      setError(userMessage(caught, "Couldn't delete the learning record. Try again."));
    } finally {
      setDeletingRecordId(null);
    }
  };

  const noResources = workspace.resources.length === 0;
  const consentBlocked = aiConsentState !== "current";
  const lessonDisabledReason = noResources
    ? "Add at least one resource before generating a lesson."
    : consentBlocked
      ? "AI consent is not current. Review it in Settings before generating a lesson."
      : budgetExhausted
        ? "Monthly AI budget is used up. Raise it in Settings before generating."
        : null;
  const referenceDisabledReason = noResources
    ? "Add at least one resource before generating a reference."
    : consentBlocked
      ? "AI consent is not current. Review it in Settings before generating a reference."
      : budgetExhausted
        ? "Monthly AI budget is used up. Raise it in Settings before generating."
        : null;

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-1">
        <Link
          href="/study"
          className="tap-link inline-flex min-h-11 w-fit items-center text-sm font-medium text-primary hover:underline"
        >
          Back to Study
        </Link>
        <p className="text-sm text-text-secondary">
          {workspace.careerProfileDisplayName
            ? `Linked to ${workspace.careerProfileDisplayName}`
            : "Topic-agnostic study workspace"}
          {workspace.competencyDisplayName ? ` · ${workspace.competencyDisplayName}` : ""}
        </p>
      </div>

      {error && (
        <p
          role="alert"
          className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger"
        >
          {error}
        </p>
      )}

      <section aria-label="Mission">
        <Card>
          <CardHeader>
            <CardTitle>Mission</CardTitle>
          </CardHeader>
          <CardContent>
            {workspace.missionMarkdown.trim() ? (
              <MarkdownView markdown={workspace.missionMarkdown} className="mb-4" />
            ) : (
              <p className="mb-3 text-sm text-text-secondary">
                No mission written yet. Write why this study matters and what you want to be able to
                do.
              </p>
            )}
            <MarkdownEditor
              label="Mission"
              value={workspace.missionMarkdown}
              onSave={(value) => saveWorkspace(value, workspace.notesMarkdown)}
              helperText="Saved as Markdown. Generation ties each lesson to this mission."
              rows={4}
            />
          </CardContent>
        </Card>
      </section>

      <section aria-label="Resources">
        <Card>
          <CardHeader>
            <div className="flex flex-wrap items-center justify-between gap-2">
              <CardTitle>Resources</CardTitle>
              {!addingResource && (
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={() => {
                    setAddingResource(true);
                    setEditingResourceId(null);
                  }}
                >
                  Add resource
                </Button>
              )}
            </div>
          </CardHeader>
          <CardContent className="flex flex-col gap-3">
            {workspace.resources.length === 0 ? (
              <p className="text-sm text-text-secondary">
                No resources yet. Add a knowledge or community source with notes before generating
                lessons.
              </p>
            ) : (
              <ul className="flex flex-col gap-3">
                {workspace.resources.map((resource) => (
                  <li
                    key={resource.id}
                    className="flex flex-col gap-2 rounded-field border border-border p-3"
                  >
                    {editingResourceId === resource.id ? (
                      <ResourceForm
                        key={resource.id}
                        initial={resource}
                        onSave={(input) => updateResource(resource.id, input)}
                        onCancel={() => setEditingResourceId(null)}
                        saveLabel="Save resource"
                      />
                    ) : (
                      <>
                        <div className="flex flex-wrap items-start justify-between gap-2">
                          <div className="flex min-w-0 flex-col gap-0.5">
                            <span className="text-xs font-medium text-text-muted">
                              {kindLabel(resource.kind)}
                            </span>
                            <h3 className="font-heading text-base font-semibold text-text-primary">
                              {resource.title}
                            </h3>
                          </div>
                          <div className="flex flex-wrap items-center gap-2">
                            <Button
                              type="button"
                              variant="outline"
                              size="sm"
                              onClick={() => {
                                setEditingResourceId(resource.id);
                                setAddingResource(false);
                              }}
                            >
                              Edit resource
                            </Button>
                            <Button
                              type="button"
                              variant="ghost"
                              size="sm"
                              disabled={deletingResourceId === resource.id}
                              aria-busy={deletingResourceId === resource.id || undefined}
                              onClick={() => void deleteResource(resource.id)}
                            >
                              {deletingResourceId === resource.id ? "Deleting." : "Delete resource"}
                            </Button>
                          </div>
                        </div>
                        {resource.url && (
                          <a
                            href={resource.url}
                            target="_blank"
                            rel="noopener noreferrer"
                            className="tap-link w-fit break-all text-sm text-primary underline underline-offset-2"
                          >
                            {resource.url}
                          </a>
                        )}
                        {resource.notes.trim() ? (
                          <MarkdownView markdown={resource.notes} />
                        ) : (
                          <p className="text-xs text-text-muted">No resource notes.</p>
                        )}
                      </>
                    )}
                  </li>
                ))}
              </ul>
            )}
            {addingResource && (
              <ResourceForm
                key="new-resource"
                onSave={addResource}
                onCancel={() => setAddingResource(false)}
                saveLabel="Add resource"
              />
            )}
          </CardContent>
        </Card>
      </section>

      <section aria-label="Lessons">
        <Card>
          <CardHeader>
            <div className="flex flex-wrap items-center justify-between gap-2">
              <CardTitle>Lessons</CardTitle>
              <Button
                type="button"
                size="sm"
                disabled={lessonDisabledReason !== null || generatingLesson}
                aria-busy={generatingLesson || undefined}
                onClick={() => void generateLesson()}
              >
                {generatingLesson
                  ? "Generating."
                  : workspace.lessons.length === 0
                    ? "Generate lesson"
                    : "Generate next lesson"}
              </Button>
            </div>
            {lessonDisabledReason && (
              <p className="text-xs text-text-secondary">
                {lessonDisabledReason}
                {consentBlocked && (
                  <>
                    {" "}
                    <Link href="/settings#privacy" className="text-primary underline">
                      Review AI consent
                    </Link>
                  </>
                )}
              </p>
            )}
            {!lessonDisabledReason && !generatingLesson && (
              <p className="text-xs text-text-muted">
                Lessons use only your saved resources, learning records and outcomes.
              </p>
            )}
            {generatingLesson && (
              <p role="status" className="text-xs text-text-muted">
                Generating lesson from your saved resources.
              </p>
            )}
          </CardHeader>
          <CardContent className="flex flex-col gap-4">
            {workspace.lessons.length === 0 ? (
              <p className="text-sm text-text-secondary">
                No lessons yet. Add a resource, then generate your first lesson.
              </p>
            ) : (
              <ol className="flex flex-col gap-4">
                {workspace.lessons.map((lesson) => (
                  <li key={lesson.id} className="flex flex-col gap-3 rounded-field border border-border p-3">
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div className="flex min-w-0 flex-col gap-1">
                        <h3 className="font-heading text-base font-semibold text-text-primary">
                          {`Lesson ${lesson.lessonNumber}: ${lesson.title}`}
                        </h3>
                        <p className="text-xs text-text-secondary">{lesson.missionTie}</p>
                      </div>
                      {lesson.completedAt ? (
                        <span className="rounded-full border border-primary/30 bg-primary-subtle px-2 py-0.5 text-xs font-medium text-primary">
                          {`Completed ${formatManilaDate(lesson.completedAt)}`}
                        </span>
                      ) : (
                        <Button
                          type="button"
                          variant="outline"
                          size="sm"
                          disabled={completingLessonId === lesson.id}
                          aria-busy={completingLessonId === lesson.id || undefined}
                          onClick={() => void completeLesson(lesson.id)}
                        >
                          {completingLessonId === lesson.id ? "Completing." : "Mark lesson complete"}
                        </Button>
                      )}
                    </div>
                    <div className="rounded-field bg-background/60 p-2.5">
                      <h4 className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
                        One win
                      </h4>
                      <p className="mt-1 text-sm text-text-primary">{lesson.oneWin}</p>
                    </div>
                    <MarkdownView markdown={lesson.bodyMarkdown} />
                    <p className="text-xs text-text-secondary">
                      {`Primary source: ${
                        lesson.primaryResourceTitle ??
                        (lesson.primaryResourceId ? "Resource unavailable" : "No primary source")
                      }`}
                    </p>
                    <CitationList citations={lesson.citations} />
                    <p className="text-xs text-text-secondary">
                      {`Follow-up: ${lesson.followUpReminder}`}
                    </p>
                    {lesson.attemptCount > 0 && lesson.latestAttempt && (
                      <p className="text-xs text-text-muted">
                        {`Quiz attempts: ${lesson.attemptCount} · Latest: ${lesson.latestAttempt.correctCount}/${lesson.latestAttempt.totalCount}`}
                      </p>
                    )}
                    <StudyQuiz
                      lessonId={lesson.id}
                      quiz={lesson.quiz}
                      onAttempt={() => void reload().catch(() => undefined)}
                    />
                  </li>
                ))}
              </ol>
            )}
          </CardContent>
        </Card>
      </section>

      <section aria-label="Reference">
        <Card>
          <CardHeader>
            <div className="flex flex-wrap items-center justify-between gap-2">
              <CardTitle>Reference</CardTitle>
              <Button
                type="button"
                size="sm"
                disabled={referenceDisabledReason !== null || generatingReference}
                aria-busy={generatingReference || undefined}
                onClick={() => void generateReference()}
              >
                {generatingReference ? "Generating." : "Generate reference"}
              </Button>
            </div>
            {referenceDisabledReason && (
              <p className="text-xs text-text-secondary">
                {referenceDisabledReason}
                {consentBlocked && (
                  <>
                    {" "}
                    <Link href="/settings#privacy" className="text-primary underline">
                      Review AI consent
                    </Link>
                  </>
                )}
              </p>
            )}
            {generatingReference && (
              <p role="status" className="text-xs text-text-muted">
                Generating reference from your saved resources.
              </p>
            )}
          </CardHeader>
          <CardContent className="flex flex-col gap-4">
            {workspace.referenceDocs.length === 0 ? (
              <p className="text-sm text-text-secondary">No reference documents yet.</p>
            ) : (
              <ul className="flex flex-col gap-4">
                {workspace.referenceDocs.map((doc) => (
                  <li key={doc.id} className="flex flex-col gap-2 rounded-field border border-border p-3">
                    <h3 className="font-heading text-base font-semibold text-text-primary">
                      {doc.title}
                    </h3>
                    <MarkdownView markdown={doc.bodyMarkdown} />
                    <CitationList citations={doc.citations} />
                  </li>
                ))}
              </ul>
            )}
          </CardContent>
        </Card>
      </section>

      <section aria-label="Learning records">
        <Card>
          <CardHeader>
            <div className="flex flex-wrap items-center justify-between gap-2">
              <CardTitle>Learning records</CardTitle>
              {!addingRecord && (
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={() => {
                    setAddingRecord(true);
                    setEditingRecordId(null);
                  }}
                >
                  Add learning record
                </Button>
              )}
            </div>
          </CardHeader>
          <CardContent className="flex flex-col gap-3">
            {workspace.learningRecords.length === 0 ? (
              <p className="text-sm text-text-secondary">
                No learning records yet. Write what you learned so future lessons can build on it.
              </p>
            ) : (
              <ul className="flex flex-col gap-3">
                {workspace.learningRecords.map((record) => (
                  <li key={record.id} className="flex flex-col gap-2 rounded-field border border-border p-3">
                    {editingRecordId === record.id ? (
                      <RecordForm
                        key={record.id}
                        initial={record}
                        onSave={(title, body) => updateRecord(record.id, title, body)}
                        onCancel={() => setEditingRecordId(null)}
                        saveLabel="Save record"
                        bodyLabel="Learning record body"
                      />
                    ) : (
                      <>
                        <div className="flex flex-wrap items-start justify-between gap-2">
                          <h3 className="font-heading text-base font-semibold text-text-primary">
                            {record.title}
                          </h3>
                          <div className="flex flex-wrap items-center gap-2">
                            <Button
                              type="button"
                              variant="outline"
                              size="sm"
                              onClick={() => {
                                setEditingRecordId(record.id);
                                setAddingRecord(false);
                              }}
                            >
                              Edit record
                            </Button>
                            <Button
                              type="button"
                              variant="ghost"
                              size="sm"
                              disabled={deletingRecordId === record.id}
                              aria-busy={deletingRecordId === record.id || undefined}
                              onClick={() => void deleteRecord(record.id)}
                            >
                              {deletingRecordId === record.id ? "Deleting." : "Delete record"}
                            </Button>
                          </div>
                        </div>
                        <MarkdownView markdown={record.bodyMarkdown} />
                      </>
                    )}
                  </li>
                ))}
              </ul>
            )}
            {addingRecord && (
              <RecordForm
                key="new-record"
                onSave={addRecord}
                onCancel={() => setAddingRecord(false)}
                saveLabel="Add record"
                bodyLabel="New learning record body"
              />
            )}
          </CardContent>
        </Card>
      </section>

      <section aria-label="Notes">
        <Card>
          <CardHeader>
            <CardTitle>Notes</CardTitle>
          </CardHeader>
          <CardContent>
            <MarkdownEditor
              label="Notes"
              value={workspace.notesMarkdown}
              onSave={(value) => saveWorkspace(workspace.missionMarkdown, value)}
              helperText="Saved as Markdown in this workspace."
              rows={5}
            />
          </CardContent>
        </Card>
      </section>
    </div>
  );
}
