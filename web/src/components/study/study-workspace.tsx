"use client";

import { ArrowLeft, ChevronLeft, ChevronRight, Dumbbell, Pencil } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { type ReactNode, useEffect, useEffectEvent, useRef, useState } from "react";

import { useAiAccess } from "@/components/ai/ai-access-provider";
import { AiTierNotice, AiUnavailableNotice } from "@/components/ai/ai-unavailable-notice";
import { DeleteDialog } from "@/components/deletion/delete-dialog";
import { GroundedExplainer } from "@/components/explainer/grounded-explainer";
import { MarkdownEditor } from "@/components/markdown/markdown-editor";
import { MarkdownView } from "@/components/markdown/markdown-view";
import { StudyExplainBack } from "@/components/study/study-explain-back";
import { StudyQuiz } from "@/components/study/study-quiz";
import { StudyQuizHistory } from "@/components/study/study-quiz-history";
import { Button, LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { StatusPill } from "@/components/ui/status-pill";
import { aiAccessBlockers } from "@/lib/ai/key-state";
import { aiErrorMessage, isKeyStateError } from "@/lib/api/ai-errors";
import { apiFetch, type Bootstrap } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import { competencyHubHref } from "@/lib/career-profiles/links";
import { profilePresentation } from "@/lib/career-profiles/presentation";
import { formatManilaDate } from "@/lib/dates";
import {
  requestStudyLessonExplainer,
  requestStudyReferenceExplainer,
} from "@/lib/explainer/client";
import { lessonSections } from "@/lib/explainer/sections";
import { takeFirstLessonRequest } from "@/lib/study/first-lesson";
import type {
  StudyCitation,
  StudyLearningRecordView,
  StudyLessonStyle,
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

function quizSummary(lesson: StudyLessonView): string {
  if (lesson.latestAttempt) {
    return `Latest quiz: ${lesson.latestAttempt.correctCount}/${lesson.latestAttempt.totalCount}`;
  }
  return lesson.attemptCount > 0 ? `Quiz attempts: ${lesson.attemptCount}` : "Quiz not attempted";
}

function CitationList({ citations }: { citations: StudyCitation[] }) {
  if (citations.length === 0) {
    return <p className="text-sm text-text-muted">No citations.</p>;
  }

  return (
    <div className="flex flex-col gap-1">
      <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">Sources</p>
      <ul className="flex flex-wrap gap-2">
        {citations.map((citation) => (
          <li
            key={`${citation.kind}-${citation.sourceId}`}
            className="rounded-field border border-border bg-surface px-2.5 py-1 text-xs leading-snug text-text-secondary"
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
            className="field-input"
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
            className="field-input"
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
          className="field-input"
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
          className="field-input"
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

function sectionNavLinkClass(active: boolean): string {
  return active
    ? "inline-flex min-h-11 shrink-0 items-center gap-1.5 rounded-full border border-primary bg-primary-subtle px-3.5 text-xs font-medium whitespace-nowrap text-primary"
    : "inline-flex min-h-11 shrink-0 items-center gap-1.5 rounded-full border border-border bg-surface px-3.5 text-xs whitespace-nowrap text-text-secondary transition-colors hover:border-border-strong hover:text-text-primary focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background";
}

type ScrollCue = "none" | "left" | "right" | "both";

const scrollCueMask: Record<ScrollCue, string> = {
  none: "",
  right: "[mask-image:linear-gradient(to_right,black_85%,transparent)]",
  left: "[mask-image:linear-gradient(to_left,black_85%,transparent)]",
  both: "[mask-image:linear-gradient(to_right,transparent,black_15%,black_85%,transparent)]",
};

/**
 * A row that scrolls sideways on narrow screens. The edge that hides more links fades out and
 * shows a chevron, so the learner can see that the row scrolls (the scrollbar itself is hidden).
 */
function SideScrollRow({ children }: { children: ReactNode }) {
  const rowRef = useRef<HTMLDivElement>(null);
  const [cue, setCue] = useState<ScrollCue>("none");

  useEffect(() => {
    const row = rowRef.current;
    if (!row) return;
    const update = () => {
      const maxScroll = row.scrollWidth - row.clientWidth;
      const left = row.scrollLeft > 1;
      const right = maxScroll > 1 && row.scrollLeft < maxScroll - 1;
      setCue(left && right ? "both" : left ? "left" : right ? "right" : "none");
    };
    update();
    row.addEventListener("scroll", update, { passive: true });
    window.addEventListener("resize", update);
    return () => {
      row.removeEventListener("scroll", update);
      window.removeEventListener("resize", update);
    };
  }, []);

  const edgeCue =
    "pointer-events-none absolute inset-y-0 flex w-10 items-center from-background to-transparent text-text-secondary";

  return (
    <div className="relative">
      <div
        ref={rowRef}
        data-scroll-cue={cue}
        className={`flex flex-nowrap gap-2 overflow-x-auto scroll-px-12 px-4 py-2 [scrollbar-width:none] sm:px-6 md:px-8 lg:px-10 [&::-webkit-scrollbar]:hidden ${scrollCueMask[cue]}`}
      >
        {children}
      </div>
      {(cue === "left" || cue === "both") && (
        <span
          aria-hidden
          data-scroll-edge="left"
          className={`${edgeCue} left-0 justify-start bg-linear-to-r pl-1`}
        >
          <ChevronLeft className="size-5" />
        </span>
      )}
      {(cue === "right" || cue === "both") && (
        <span
          aria-hidden
          data-scroll-edge="right"
          className={`${edgeCue} right-0 justify-end bg-linear-to-l pr-1`}
        >
          <ChevronRight className="size-5" />
        </span>
      )}
    </div>
  );
}

export type StudyWorkspaceFocus = {
  resourceId?: string | null;
  referenceId?: string | null;
  recordId?: string | null;
};

export function StudyWorkspace({
  initial,
  aiConsentState,
  budgetExhausted,
  initialFocus,
}: {
  initial: StudyWorkspaceView;
  aiConsentState: Bootstrap["aiConsentState"];
  budgetExhausted: boolean;
  initialFocus?: StudyWorkspaceFocus;
}) {
  const [workspace, setWorkspace] = useState(initial);
  const resourceFocusId = initialFocus?.resourceId ?? null;
  const referenceFocusId = initialFocus?.referenceId ?? null;
  const recordFocusId = initialFocus?.recordId ?? null;
  const { aiAccess, refreshAiAccess } = useAiAccess();
  const aiBlocked = !aiAccess.aiAvailable;
  // Without AI, resources are the usable part of the page: first and open.
  const [resourcesOpen, setResourcesOpen] = useState(
    () =>
      aiBlocked ||
      Boolean(
        resourceFocusId && initial.resources.some((resource) => resource.id === resourceFocusId),
      ),
  );
  const [referenceOpen, setReferenceOpen] = useState(() =>
    Boolean(
      referenceFocusId && initial.referenceDocs.some((doc) => doc.id === referenceFocusId),
    ),
  );
  const [recordsOpen, setRecordsOpen] = useState(() =>
    Boolean(
      recordFocusId && initial.learningRecords.some((record) => record.id === recordFocusId),
    ),
  );
  const workspaceRef = useRef(workspace);
  const pendingFocusRef = useRef<string | null>(null);
  const router = useRouter();
  const [error, setError] = useState<string | null>(null);
  const [addingResource, setAddingResource] = useState(false);
  const [editingResourceId, setEditingResourceId] = useState<string | null>(null);
  const [deletingResourceId, setDeletingResourceId] = useState<string | null>(null);
  const [confirmingDelete, setConfirmingDelete] = useState<string | null>(null);
  const [generatingLesson, setGeneratingLesson] = useState(false);
  const [lessonStyle, setLessonStyle] = useState<StudyLessonStyle | "">("");
  const [lessonFocus, setLessonFocus] = useState("");
  const [generatingReference, setGeneratingReference] = useState(false);
  const [completingLessonId, setCompletingLessonId] = useState<string | null>(null);
  const [addingRecord, setAddingRecord] = useState(false);
  const [editingRecordId, setEditingRecordId] = useState<string | null>(null);
  const [deletingRecordId, setDeletingRecordId] = useState<string | null>(null);
  const [editingMission, setEditingMission] = useState(false);
  const [editingNotes, setEditingNotes] = useState(false);
  const [renaming, setRenaming] = useState(false);
  const [renameTopic, setRenameTopic] = useState("");
  const [savingRename, setSavingRename] = useState(false);
  const [renameError, setRenameError] = useState<string | null>(null);
  const renameTriggerRef = useRef<HTMLButtonElement>(null);
  const renameInputRef = useRef<HTMLInputElement>(null);
  const renameFocusTarget = useRef<"input" | "trigger" | null>(null);
  const [activeSection, setActiveSection] = useState(aiBlocked ? "study-resources" : "study-lessons");
  const [openLessonIds, setOpenLessonIds] = useState<Set<string>>(() => {
    const firstIncomplete = [...initial.lessons]
      .sort((left, right) => left.lessonNumber - right.lessonNumber)
      .find((lesson) => lesson.completedAt === null);
    return new Set(firstIncomplete ? [firstIncomplete.id] : []);
  });
  const pendingLessonFocusRef = useRef<string | null>(null);
  const blockers = aiAccessBlockers(aiAccess, aiConsentState);
  const aiRequirement =
    blockers.needsKey && blockers.needsConsent
      ? "a Gemini key and AI consent"
      : blockers.needsKey
        ? "a Gemini key"
        : "AI consent";

  useEffect(() => {
    workspaceRef.current = workspace;
  }, [workspace]);

  useEffect(() => {
    const targetId = pendingLessonFocusRef.current;
    if (!targetId) return;
    const lessonId = targetId.slice("study-lesson-".length);
    if (!openLessonIds.has(lessonId)) return;
    const element = document.getElementById(targetId);
    if (!element) return;
    pendingLessonFocusRef.current = null;
    element.focus({ preventScroll: true });
    element.scrollIntoView?.({ block: "start" });
  }, [openLessonIds]);

  useEffect(() => {
    const openLessonHash = () => {
      const hash = window.location.hash.slice(1);
      if (!hash.startsWith("study-lesson-")) return;
      const lessonId = hash.slice("study-lesson-".length);
      if (!workspaceRef.current.lessons.some((lesson) => lesson.id === lessonId)) return;
      pendingLessonFocusRef.current = hash;
      setOpenLessonIds((current) => new Set(current).add(lessonId));
    };
    openLessonHash();
    window.addEventListener("hashchange", openLessonHash);
    return () => window.removeEventListener("hashchange", openLessonHash);
  }, []);

  const focusLesson = (lessonId: string) => {
    pendingLessonFocusRef.current = `study-lesson-${lessonId}`;
    setOpenLessonIds((current) => new Set(current).add(lessonId));
  };

  useEffect(() => {
    const current = workspaceRef.current;
    const resource = resourceFocusId
      ? current.resources.find((item) => item.id === resourceFocusId)
      : undefined;
    const reference = referenceFocusId
      ? current.referenceDocs.find((item) => item.id === referenceFocusId)
      : undefined;
    const record = recordFocusId
      ? current.learningRecords.find((item) => item.id === recordFocusId)
      : undefined;
    if (!resource && !reference && !record) {
      pendingFocusRef.current = null;
      return;
    }

    if (resource) setResourcesOpen(true);
    if (reference) setReferenceOpen(true);
    if (record) setRecordsOpen(true);
    if (resource) {
      pendingFocusRef.current = `study-resource-${resource.id}`;
    } else if (reference) {
      pendingFocusRef.current = `study-reference-${reference.id}`;
    } else if (record) {
      pendingFocusRef.current = `study-record-${record.id}`;
    }
  }, [resourceFocusId, referenceFocusId, recordFocusId]);

  useEffect(() => {
    const targetId = pendingFocusRef.current;
    if (!targetId) return;
    const isOpen = targetId.startsWith("study-resource-")
      ? resourcesOpen
      : targetId.startsWith("study-reference-")
        ? referenceOpen
        : recordsOpen;
    if (!isOpen) return;
    const element = document.getElementById(targetId);
    if (!element) return;
    pendingFocusRef.current = null;
    element.focus({ preventScroll: true });
    element.scrollIntoView?.({ block: "start" });
  }, [resourceFocusId, referenceFocusId, recordFocusId, resourcesOpen, referenceOpen, recordsOpen]);

  useEffect(() => {
    if (typeof IntersectionObserver === "undefined") return;
    const ids = [
      "study-mission",
      "study-lessons",
      "study-resources",
      "study-reference",
      "study-records",
      "study-notes",
    ];
    const observer = new IntersectionObserver(
      (entries) => {
        const visible = entries
          .filter((entry) => entry.isIntersecting)
          .sort((left, right) => left.boundingClientRect.top - right.boundingClientRect.top)[0];
        if (visible) setActiveSection(visible.target.id);
      },
      { rootMargin: "-150px 0px -55% 0px", threshold: 0 },
    );
    for (const id of ids) {
      const element = document.getElementById(id);
      if (element) observer.observe(element);
    }
    return () => observer.disconnect();
  }, []);

  useEffect(() => {
    const target = renameFocusTarget.current;
    if (target === "input" && renaming) {
      renameFocusTarget.current = null;
      renameInputRef.current?.focus();
      return;
    }
    if (target === "trigger" && !renaming) {
      renameFocusTarget.current = null;
      renameTriggerRef.current?.focus();
    }
  }, [renaming]);

  const reload = async () => {
    const fresh = await apiFetch<StudyWorkspaceView>(`/api/v1/study-workspaces/${workspace.id}`);
    setWorkspace(fresh);
    return fresh;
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

  const openRename = () => {
    setRenameTopic(workspace.topic);
    setRenameError(null);
    renameFocusTarget.current = "input";
    setRenaming(true);
  };

  const closeRename = () => {
    renameFocusTarget.current = "trigger";
    setRenameError(null);
    setRenaming(false);
  };

  const saveRename = async () => {
    if (savingRename) return;
    setRenameError(null);
    const topic = renameTopic.trim();
    if (topic === "") {
      setRenameError("Enter a topic.");
      return;
    }
    setSavingRename(true);
    try {
      const updated = await apiFetch<StudyWorkspaceView>(
        `/api/v1/study-workspaces/${workspace.id}`,
        {
          method: "PUT",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({
            topic,
            missionMarkdown: workspace.missionMarkdown,
            notesMarkdown: workspace.notesMarkdown,
          }),
        },
      );
      setWorkspace(updated);
      closeRename();
      router.refresh();
    } catch (caught) {
      setRenameError(userMessage(caught, "Couldn't rename the workspace. Try again."));
    } finally {
      setSavingRename(false);
    }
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
      setConfirmingDelete(null);
    } catch (caught) {
      setError(userMessage(caught, "Couldn't delete the resource. Try again."));
    } finally {
      setDeletingResourceId(null);
    }
  };

  const generateLesson = async () => {
    if (generatingLesson || aiBlocked || lessonDisabledReason !== null) return;
    setError(null);
    setGeneratingLesson(true);
    try {
      const style = lessonStyle === "" ? null : lessonStyle;
      const trimmedFocus = lessonFocus.trim();
      const focus = trimmedFocus === "" ? null : trimmedFocus;
      const hasOptions = style !== null || focus !== null;
      const previousLessonIds = new Set(workspace.lessons.map((lesson) => lesson.id));
      const generated = await apiFetch<StudyLessonView>(
        `/api/v1/study-workspaces/${workspace.id}/lessons/generate`,
        hasOptions
          ? {
              method: "POST",
              headers: { "Content-Type": "application/json" },
              body: JSON.stringify({ style, focus }),
            }
          : { method: "POST" },
      );
      const fresh = await reload();
      const generatedId =
        typeof generated?.id === "string" && fresh.lessons.some((lesson) => lesson.id === generated.id)
          ? generated.id
          : (fresh.lessons.find((lesson) => !previousLessonIds.has(lesson.id))?.id ?? null);
      if (generatedId) {
        pendingLessonFocusRef.current = `study-lesson-${generatedId}`;
        setOpenLessonIds((current) => new Set(current).add(generatedId));
      }
      setLessonStyle("");
      setLessonFocus("");
    } catch (caught) {
      if (isKeyStateError(caught)) void refreshAiAccess();
      setError(aiErrorMessage(caught, "Couldn't generate a lesson. Try again."));
    } finally {
      setGeneratingLesson(false);
    }
  };

  const generateReference = async () => {
    if (generatingReference || aiBlocked || referenceDisabledReason !== null) return;
    setError(null);
    setGeneratingReference(true);
    try {
      await apiFetch(`/api/v1/study-workspaces/${workspace.id}/reference-docs/generate`, {
        method: "POST",
      });
      await reload();
    } catch (caught) {
      if (isKeyStateError(caught)) void refreshAiAccess();
      setError(aiErrorMessage(caught, "Couldn't generate a reference. Try again."));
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
      setConfirmingDelete(null);
    } catch (caught) {
      setError(userMessage(caught, "Couldn't delete the learning record. Try again."));
    } finally {
      setDeletingRecordId(null);
    }
  };

  const noResources = workspace.resources.length === 0;
  const consentBlocked = aiConsentState !== "current";
  const baseLessonDisabledReason = noResources
    ? "Add at least one resource before generating a lesson."
    : consentBlocked
      ? "AI consent is not current. Review it in Settings before generating a lesson."
      : budgetExhausted
        ? "Monthly AI budget is used up. Raise it in Settings before generating."
        : null;
  const baseReferenceDisabledReason = noResources
    ? "Add at least one resource before generating a reference."
    : consentBlocked
      ? "AI consent is not current. Review it in Settings before generating a reference."
      : budgetExhausted
        ? "Monthly AI budget is used up. Raise it in Settings before generating."
        : null;
  const lessonDisabledReason = aiBlocked ? null : baseLessonDisabledReason;
  const lessonControlsDisabled =
    aiBlocked || lessonDisabledReason !== null || generatingLesson;
  const referenceDisabledReason = aiBlocked ? null : baseReferenceDisabledReason;
  const completedLessons = workspace.lessons.filter((lesson) => lesson.completedAt !== null).length;
  const profile = workspace.careerProfileKey
    ? profilePresentation(workspace.careerProfileKey)
    : null;
  const ProfileIcon = profile?.icon;
  const drillsHref = workspace.careerProfileKey
    ? `/drills?profile=${encodeURIComponent(workspace.careerProfileKey)}`
    : "/drills";
  const sections = [
    { id: "study-mission", label: "Mission" },
    {
      id: "study-lessons",
      label: "Lessons",
      count: `${completedLessons}/${workspace.lessons.length}`,
    },
    { id: "study-resources", label: "Resources", count: String(workspace.resources.length) },
    { id: "study-reference", label: "Reference", count: String(workspace.referenceDocs.length) },
    {
      id: "study-records",
      label: "Learning records",
      shortLabel: "Records",
      count: String(workspace.learningRecords.length),
    },
    { id: "study-notes", label: "Notes" },
  ];
  if (aiBlocked) {
    // Same order as the page below.
    sections.unshift(...sections.splice(2, 1));
  }

  useEffect(() => {
    const link = document.querySelector<HTMLElement>(
      `[data-study-nav="${activeSection}"]`,
    );
    if (link && typeof link.scrollIntoView === "function") {
      link.scrollIntoView({ block: "nearest", inline: "center" });
    }
  }, [activeSection]);

  // A topic button on Study asked for this workspace's first lesson.
  const startFirstLesson = useEffectEvent(() => {
    if (!takeFirstLessonRequest(workspace.id) || workspace.lessons.length > 0) return;
    document.getElementById("study-lessons")?.scrollIntoView?.({ block: "start" });
    void generateLesson();
  });
  useEffect(() => {
    const timer = window.setTimeout(() => startFirstLesson(), 0);
    return () => window.clearTimeout(timer);
  }, []);

  const allLessonsComplete =
    workspace.lessons.length > 0 &&
    workspace.lessons.every((lesson) => lesson.completedAt !== null);
  const generateLessonIsPrimary =
    workspace.lessons.length === 0 || allLessonsComplete;
  // Without AI the generators are left out; the one notice above the sections says why.
  const lessonGeneratorControls = aiBlocked ? null : (
    <div className="flex flex-col gap-3">
      <div className="flex flex-wrap items-center gap-2">
        <Button
          type="button"
          variant={generateLessonIsPrimary ? "default" : "outline"}
          size="sm"
          disabled={lessonControlsDisabled}
          aria-busy={generatingLesson || undefined}
          aria-describedby={
            lessonDisabledReason !== null
              ? "study-lesson-disabled-reason"
              : undefined
          }
          onClick={() => void generateLesson()}
        >
          {generatingLesson
            ? "Generating."
            : workspace.lessons.length === 0
              ? "Generate lesson"
              : "Generate next lesson"}
        </Button>
      </div>
      <div className="grid gap-3 sm:grid-cols-2">
        <div className="flex flex-col gap-1.5">
          <label
            htmlFor="study-lesson-style"
            className="text-sm font-medium text-text-primary"
          >
            Lesson style
          </label>
          <select
            id="study-lesson-style"
            value={lessonStyle}
            onChange={(event) =>
              setLessonStyle(event.target.value as StudyLessonStyle | "")
            }
            disabled={lessonControlsDisabled}
            aria-describedby={
              lessonDisabledReason !== null
                ? "study-lesson-disabled-reason"
                : undefined
            }
            className="field-input"
          >
            <option value="">Standard</option>
            <option value="simpler">Simpler explanation</option>
            <option value="deeper">Deeper dive</option>
            <option value="more-examples">More examples</option>
            <option value="shorter">Shorter lesson</option>
          </select>
        </div>
        <div className="flex flex-col gap-1.5">
          <label
            htmlFor="study-lesson-focus"
            className="text-sm font-medium text-text-primary"
          >
            Focus on a sub-topic (optional)
          </label>
          <input
            id="study-lesson-focus"
            type="text"
            value={lessonFocus}
            maxLength={200}
            onChange={(event) => setLessonFocus(event.target.value)}
            disabled={lessonControlsDisabled}
            aria-describedby={
              lessonDisabledReason !== null
                ? "study-lesson-disabled-reason"
                : undefined
            }
            className="field-input"
          />
          <p className="max-w-prose text-sm text-text-muted">
            Focus guides only this lesson and must be covered by your saved resources.
          </p>
        </div>
      </div>
      {lessonDisabledReason ? (
        <p id="study-lesson-disabled-reason" className="max-w-prose text-sm text-text-secondary">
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
      ) : (
        !generatingLesson && (
          <p className="max-w-prose text-sm text-text-muted">
            Lessons use only your saved resources, learning records and outcomes.
          </p>
        )
      )}
      {generatingLesson && (
        <p role="status" className="text-sm text-text-muted">
          Generating lesson from your saved resources.
        </p>
      )}
      {/* The key's billing tier shows once per page, with the first actions that send content
          to Gemini (the lesson generator always renders before Reference). */}
      <AiTierNotice />
    </div>
  );

  const resourcesSection = (
    <section key="resources" id="study-resources" aria-label="Resources" className="scroll-mt-16">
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
          {addingResource && (
            <ResourceForm
              key="new-resource"
              onSave={addResource}
              onCancel={() => setAddingResource(false)}
              saveLabel="Add resource"
            />
          )}
          {workspace.resources.length === 0 ? (
            <p className="text-sm text-text-secondary">
              {aiBlocked
                ? "No resources yet. Add a knowledge or community source with notes; resources, notes and learning records stay available without a key."
                : "No resources yet. Add a knowledge or community source with notes before generating lessons."}
            </p>
          ) : (
            <details
              className="group/section"
              open={resourcesOpen}
              onToggle={(event) => setResourcesOpen(event.currentTarget.open)}
            >
              <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
                <ChevronRight
                  aria-hidden
                  className="size-4 transition-transform group-open/section:rotate-90"
                />
                Show resources ({workspace.resources.length})
              </summary>
              <ul className="mt-3 flex flex-col gap-3">
                {workspace.resources.map((resource) => (
                  <li
                    key={resource.id}
                    id={`study-resource-${resource.id}`}
                    tabIndex={-1}
                    className="flex scroll-mt-16 flex-col gap-2 rounded-tile border border-border p-3.5 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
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
                          {confirmingDelete === `resource:${resource.id}` ? (
                            <div
                              role="group"
                              aria-label={`Confirm delete resource ${resource.title}`}
                              className="flex flex-wrap items-center justify-end gap-2"
                            >
                              <Button
                                type="button"
                                variant="outline"
                                size="sm"
                                onClick={() => setConfirmingDelete(null)}
                              >
                                Cancel
                              </Button>
                              <Button
                                type="button"
                                variant="destructive"
                                size="sm"
                                disabled={deletingResourceId === resource.id}
                                aria-busy={deletingResourceId === resource.id || undefined}
                                aria-label="Confirm delete resource"
                                onClick={() => void deleteResource(resource.id)}
                              >
                                {deletingResourceId === resource.id
                                  ? "Deleting."
                                  : "Delete resource"}
                              </Button>
                            </div>
                          ) : (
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
                                variant="destructiveOutline"
                                size="sm"
                                onClick={() => setConfirmingDelete(`resource:${resource.id}`)}
                              >
                                Delete resource
                              </Button>
                            </div>
                          )}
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
                          <MarkdownView markdown={resource.notes} className="max-w-[68ch]" />
                        ) : (
                          <p className="text-sm text-text-muted">No resource notes.</p>
                        )}
                      </>
                    )}
                  </li>
                ))}
              </ul>
            </details>
          )}
        </CardContent>
      </Card>
    </section>
  );

  return (
    <div className="flex flex-col gap-5">
      <div className="flex flex-col gap-1.5">
        <Link
          href="/study"
          className="tap-link inline-flex min-h-11 w-fit items-center gap-1 text-sm font-medium text-primary hover:underline"
        >
          <ArrowLeft aria-hidden className="size-4" />
          Back to Study
        </Link>
        <div className="flex flex-col gap-2 sm:flex-row sm:flex-wrap sm:items-center sm:gap-x-3">
          <p className="flex flex-wrap items-center gap-x-2 gap-y-1 text-sm text-text-secondary">
            {profile && ProfileIcon ? (
              <span
                data-profile-accent={profile.accent}
                className="inline-flex items-center gap-1.5"
              >
                <span className="profile-icon grid size-6 place-items-center rounded-field">
                  <ProfileIcon aria-hidden className="size-3.5" />
                </span>
                {`Linked to ${workspace.careerProfileDisplayName}`}
              </span>
            ) : (
              <span>Topic-agnostic study workspace</span>
            )}
            {workspace.competencyDisplayName && (
              <>
                <span aria-hidden>·</span>
                <span>{workspace.competencyDisplayName}</span>
              </>
            )}
          </p>
          {workspace.careerProfileKey && workspace.competencyKey && (
            <Link
              href={competencyHubHref(workspace.careerProfileKey, workspace.competencyKey)}
              aria-label={`Open competency hub for ${workspace.competencyDisplayName ?? workspace.topic}`}
              className="tap-link inline-flex min-h-11 w-fit max-w-full items-center break-words text-sm font-medium text-primary hover:underline"
            >
              Open competency hub
            </Link>
          )}
          {!renaming && (
            <Button
              ref={renameTriggerRef}
              type="button"
              variant="outline"
              size="sm"
              className="w-fit"
              onClick={openRename}
            >
              Rename workspace
            </Button>
          )}
        </div>
        {renaming && (
          <form
            className="flex flex-wrap items-end gap-2 rounded-tile border border-border p-3"
            aria-busy={savingRename || undefined}
            onSubmit={(event) => {
              event.preventDefault();
              void saveRename();
            }}
            onKeyDown={(event) => {
              if (event.key === "Escape" && !savingRename) {
                event.preventDefault();
                closeRename();
              }
            }}
          >
            <div className="flex min-w-[16rem] flex-1 flex-col gap-1">
              <label
                htmlFor="workspace-topic"
                className="text-sm font-medium text-text-primary"
              >
                Workspace topic
              </label>
              <input
                ref={renameInputRef}
                id="workspace-topic"
                value={renameTopic}
                maxLength={200}
                disabled={savingRename}
                onChange={(event) => setRenameTopic(event.target.value)}
                className="field-input"
              />
            </div>
            <div className="flex items-center gap-2">
              <Button
                type="submit"
                size="sm"
                disabled={savingRename}
                aria-busy={savingRename || undefined}
              >
                Save topic
              </Button>
              <Button
                type="button"
                variant="outline"
                size="sm"
                disabled={savingRename}
                onClick={closeRename}
              >
                Cancel
              </Button>
            </div>
            {renameError && (
              <p role="alert" className="w-full text-sm text-danger">
                {renameError}
              </p>
            )}
          </form>
        )}
      </div>

      <nav
        aria-label="Workspace sections"
        className="sticky top-16 z-20 -mx-4 border-y border-border bg-background/95 backdrop-blur sm:-mx-6 md:-mx-8 lg:-mx-10"
      >
        <SideScrollRow>
          {sections.map((section) => {
            const active = activeSection === section.id;

            return (
              <a
                key={section.id}
                data-study-nav={section.id}
                href={`#${section.id}`}
                aria-current={active ? "location" : undefined}
                onClick={() => setActiveSection(section.id)}
                className={sectionNavLinkClass(active)}
              >
                <span className={section.shortLabel ? "sm:hidden" : undefined}>
                  {section.shortLabel ?? section.label}
                </span>
                {section.shortLabel && (
                  <span className="hidden sm:inline">{section.label}</span>
                )}
                {section.count !== undefined && (
                  <span className="rounded-full bg-background px-1.5 py-0.5 text-xs font-medium text-text-secondary tabular-nums">
                    {section.count}
                  </span>
                )}
              </a>
            );
          })}
        </SideScrollRow>
      </nav>

      {aiBlocked && (
        <AiUnavailableNotice feature="study" actionVariant="outline" compact />
      )}

      {error && (
        <p
          role="alert"
          className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger"
        >
          {error}
        </p>
      )}

      <div className="grid gap-4 xl:grid-cols-[minmax(0,1fr)_20rem] xl:items-start xl:gap-5">
        <div className="flex min-w-0 flex-col gap-4">
      {aiBlocked && resourcesSection}
      <section id="study-mission" aria-label="Mission" className="scroll-mt-16">
        <Card>
          <CardHeader>
            <div className="flex flex-wrap items-center justify-between gap-2">
              <CardTitle>Mission</CardTitle>
              {!editingMission && (
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={() => setEditingMission(true)}
                >
                  <Pencil aria-hidden className="size-4" />
                  {workspace.missionMarkdown.trim() ? "Edit mission" : "Add mission"}
                </Button>
              )}
            </div>
          </CardHeader>
          <CardContent>
            {editingMission ? (
              <MarkdownEditor
                label="Mission"
                hideLabel
                value={workspace.missionMarkdown}
                onSave={async (value) => {
                  await saveWorkspace(value, workspace.notesMarkdown);
                  setEditingMission(false);
                }}
                onCancel={() => setEditingMission(false)}
                helperText="Supports Markdown. Lessons tie back to this mission."
                rows={4}
              />
            ) : workspace.missionMarkdown.trim() ? (
              <MarkdownView markdown={workspace.missionMarkdown} className="max-w-[68ch]" />
            ) : (
              <p className="text-sm text-text-secondary">
                No mission written yet. Write why this study matters and what you want to be able to
                do.
              </p>
            )}
          </CardContent>
        </Card>
      </section>

      <section id="study-lessons" aria-label="Lessons" className="scroll-mt-16">
        <Card>
          <CardHeader>
            <div className="flex flex-col gap-0.5">
              <CardTitle>Lessons</CardTitle>
              {workspace.lessons.length > 0 && (
                <p className="text-xs text-text-muted">
                  {completedLessons} of {workspace.lessons.length} complete · quiz
                  {workspace.lessons.some((lesson) => lesson.attemptCount > 0)
                    ? " checked"
                    : " not checked yet"}
                </p>
              )}
            </div>
          </CardHeader>
          <CardContent className="flex flex-col gap-4">
            {workspace.lessons.length > 0 ? (
              <>
                {workspace.lessons.length >= 4 && (
                  <nav
                    aria-label="Lesson outline"
                    className="flex flex-col gap-2 rounded-tile border border-border bg-background/50 p-3.5"
                  >
                    <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
                      Lesson outline
                    </p>
                    <ol className="flex flex-col gap-1.5">
                      {[...workspace.lessons]
                        .sort((left, right) => left.lessonNumber - right.lessonNumber)
                        .map((lesson) => {
                          const targetId = `study-lesson-${lesson.id}`;
                          return (
                            <li
                              key={lesson.id}
                              className="flex flex-wrap items-center gap-x-3 gap-y-1"
                            >
                              <a
                                href={`#${targetId}`}
                                onClick={() => focusLesson(lesson.id)}
                                className="inline-flex min-h-11 min-w-0 items-center break-words rounded-field text-sm font-medium text-primary underline-offset-2 outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                              >
                                {`Lesson ${lesson.lessonNumber}: ${lesson.title}`}
                              </a>
                              <span className="text-xs text-text-secondary">
                                {lesson.completedAt ? "Completed" : "Not completed"}
                              </span>
                              <span className="text-xs text-text-muted">{quizSummary(lesson)}</span>
                            </li>
                          );
                        })}
                    </ol>
                  </nav>
                )}
                <ol className="flex flex-col gap-4">
                {workspace.lessons.map((lesson) => (
                  <li
                    key={lesson.id}
                    id={`study-lesson-${lesson.id}`}
                    tabIndex={-1}
                    className="flex scroll-mt-16 flex-col rounded-tile border border-border p-2 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background sm:p-5"
                  >
                    <details
                      open={openLessonIds.has(lesson.id)}
                      onToggle={(event) => {
                        const isOpen = event.currentTarget.open;
                        setOpenLessonIds((current) => {
                          if (current.has(lesson.id) === isOpen) return current;
                          const next = new Set(current);
                          if (isOpen) next.add(lesson.id);
                          else next.delete(lesson.id);
                          return next;
                        });
                      }}
                      className="group/lesson flex flex-col"
                    >
                      <summary className="flex min-h-11 cursor-pointer list-none items-start justify-between gap-3 rounded-field outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
                        <span className="flex min-w-0 flex-1 flex-col gap-1.5">
                          <span className="flex flex-wrap items-center gap-2">
                            <h3 className="font-heading text-lg leading-snug font-semibold tracking-[-0.02em] text-text-primary">
                              {`Lesson ${lesson.lessonNumber}: ${lesson.title}`}
                            </h3>
                            {lesson.completedAt ? (
                              <StatusPill tone="success">
                                {`Completed ${formatManilaDate(lesson.completedAt)}`}
                              </StatusPill>
                            ) : (
                              <StatusPill tone="neutral">Not completed</StatusPill>
                            )}
                          </span>
                          <span className="text-xs text-text-secondary">
                            {quizSummary(lesson)}
                          </span>
                        </span>
                        <ChevronRight
                          aria-hidden
                          className="mt-1 size-4 shrink-0 text-text-muted transition-transform group-open/lesson:rotate-90"
                        />
                      </summary>
                      <div className="mt-3 flex flex-col gap-3">
                        <p className="max-w-prose text-sm leading-relaxed text-text-secondary">
                          {lesson.missionTie}
                        </p>
                        <div className="flex flex-col gap-1 rounded-field border border-primary/20 bg-primary-subtle/60 px-3.5 py-3">
                          <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
                            One win
                          </p>
                          <p className="text-sm leading-relaxed font-medium text-text-primary">
                            {lesson.oneWin}
                          </p>
                        </div>
                        <MarkdownView markdown={lesson.bodyMarkdown} size="lesson" headingOffset={2} />
                        <details className="group/explain">
                          <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
                            <ChevronRight
                              aria-hidden
                              className="size-4 shrink-0 transition-transform group-open/explain:rotate-90"
                            />
                            Need another explanation?
                          </summary>
                          <div className="mt-2">
                            <GroundedExplainer
                              sourceLabel={`Lesson ${lesson.lessonNumber}: ${lesson.title}`}
                              sections={lessonSections(lesson.bodyMarkdown)}
                              request={({ mode, sectionIndex }) =>
                                requestStudyLessonExplainer(lesson.id, mode, sectionIndex)
                              }
                            />
                          </div>
                        </details>
                        <div className="flex flex-col gap-1.5 border-t border-border pt-3 text-sm leading-relaxed text-text-secondary">
                          {lesson.citations.length === 1 &&
                          lesson.primaryResourceId !== null &&
                          lesson.citations[0].kind === "resource" &&
                          lesson.citations[0].sourceId === lesson.primaryResourceId ? (
                            <p>
                              {`Source: ${
                                lesson.primaryResourceTitle ?? lesson.citations[0].label
                              }`}
                            </p>
                          ) : (
                            <>
                              <p>
                                {`Primary source: ${
                                  lesson.primaryResourceTitle ??
                                  (lesson.primaryResourceId
                                    ? "Resource unavailable"
                                    : "No primary source")
                                }`}
                              </p>
                              <CitationList citations={lesson.citations} />
                            </>
                          )}
                          <p>{`Follow-up: ${lesson.followUpReminder}`}</p>
                          {lesson.attemptCount > 0 && lesson.latestAttempt && (
                            <p className="text-text-muted">
                              {`Quiz attempts: ${lesson.attemptCount} · Latest: ${lesson.latestAttempt.correctCount}/${lesson.latestAttempt.totalCount}`}
                            </p>
                          )}
                        </div>
                        <div className="flex flex-col gap-3 rounded-tile border border-border bg-background/50 p-2 sm:p-3.5">
                          <StudyExplainBack
                            workspaceId={workspace.id}
                            lessonId={lesson.id}
                            lessonNumber={lesson.lessonNumber}
                            prompts={lesson.explainBack}
                            onSaved={() => void reload().catch(() => undefined)}
                          />
                          <StudyQuiz
                            lessonId={lesson.id}
                            quiz={lesson.quiz}
                            onAttempt={() => void reload().catch(() => undefined)}
                          />
                          {lesson.attemptCount > 0 && (
                            <StudyQuizHistory
                              lessonId={lesson.id}
                              quiz={lesson.quiz}
                              attemptCount={lesson.attemptCount}
                            />
                          )}
                        </div>
                        {!lesson.completedAt && (
                          <Button
                            type="button"
                            variant="outline"
                            size="sm"
                            className="w-fit shrink-0"
                            disabled={completingLessonId === lesson.id}
                            aria-busy={completingLessonId === lesson.id || undefined}
                            onClick={() => void completeLesson(lesson.id)}
                          >
                            {completingLessonId === lesson.id
                              ? "Completing."
                              : "Mark lesson complete"}
                          </Button>
                        )}
                      </div>
                    </details>
                  </li>
                ))}
              </ol>
                {lessonGeneratorControls}
              </>
            ) : (
              <>
                {lessonGeneratorControls}
                {aiBlocked ? (
                  <div className="flex flex-col items-start gap-2 text-sm text-text-secondary">
                    <p>
                      {`Resources, notes and learning records work without a key. Lessons, retrieval quizzes and references need ${aiRequirement}.`}
                    </p>
                    <LinkButton href={drillsHref} variant="outline" size="sm">
                      <Dumbbell aria-hidden className="size-4" />
                      Open Interview Drills
                    </LinkButton>
                  </div>
                ) : generatingLesson ? null : (
                  <p className="text-sm text-text-secondary">
                    {noResources
                      ? "No lessons yet. Add a resource, then generate your first lesson."
                      : `No lessons yet. Generate your first lesson from ${
                          workspace.resources.length === 1
                            ? "this resource"
                            : `these ${workspace.resources.length} resources`
                        }.`}
                  </p>
                )}
              </>
            )}
          </CardContent>
        </Card>
      </section>

      {!aiBlocked && resourcesSection}
        </div>

        <div className="flex min-w-0 flex-col gap-4 xl:sticky xl:top-32 xl:self-start">
      <section id="study-reference" aria-label="Reference" className="scroll-mt-16">
        <Card>
          <CardHeader>
            <div className="flex flex-wrap items-center justify-between gap-2">
              <CardTitle>Reference</CardTitle>
              {!aiBlocked && (
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  disabled={referenceDisabledReason !== null || generatingReference}
                  aria-busy={generatingReference || undefined}
                  aria-describedby={
                    referenceDisabledReason !== null
                      ? "study-reference-disabled-reason"
                      : undefined
                  }
                  onClick={() => void generateReference()}
                >
                  {generatingReference ? "Generating." : "Generate reference"}
                </Button>
              )}
            </div>
            {referenceDisabledReason && (
              <p id="study-reference-disabled-reason" className="max-w-prose text-sm text-text-secondary">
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
              <p role="status" className="text-sm text-text-muted">
                Generating reference from your saved resources.
              </p>
            )}
            {/* The key's billing tier shows once per page, beside the lesson generator. */}
          </CardHeader>
          <CardContent className="flex flex-col gap-4">
            {workspace.referenceDocs.length === 0 ? (
              <p className="text-sm text-text-secondary">No reference documents yet.</p>
            ) : (
              <details
                className="group/section"
                open={referenceOpen}
                onToggle={(event) => setReferenceOpen(event.currentTarget.open)}
              >
                <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
                  <ChevronRight
                    aria-hidden
                    className="size-4 transition-transform group-open/section:rotate-90"
                  />
                  Show reference documents ({workspace.referenceDocs.length})
                </summary>
                <ul className="mt-3 flex flex-col gap-4">
                  {workspace.referenceDocs.map((doc) => (
                    <li
                      key={doc.id}
                      id={`study-reference-${doc.id}`}
                      tabIndex={-1}
                      className="flex scroll-mt-16 flex-col gap-2 rounded-tile border border-border p-3.5 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                    >
                      <h3 className="font-heading text-lg font-semibold text-text-primary">
                        {doc.title}
                      </h3>
                      <MarkdownView markdown={doc.bodyMarkdown} size="lesson" headingOffset={2} />
                      <GroundedExplainer
                        sourceLabel={`Reference: ${doc.title}`}
                        request={({ mode }) => requestStudyReferenceExplainer(doc.id, mode)}
                      />
                      <div className="border-t border-border pt-3">
                        <CitationList citations={doc.citations} />
                      </div>
                    </li>
                  ))}
                </ul>
              </details>
            )}
          </CardContent>
        </Card>
      </section>

      <section id="study-records" aria-label="Learning records" className="scroll-mt-16">
        <Card>
          <CardHeader>
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="flex flex-col gap-0.5">
                <CardTitle>Learning records</CardTitle>
                <p className="max-w-prose text-sm text-text-muted">
                  {aiBlocked
                    ? "Write what you learned in your own words and keep it here for review."
                    : "Write what you learned in your own words so future lessons build on it."}
                </p>
              </div>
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
            {addingRecord && (
              <RecordForm
                key="new-record"
                onSave={addRecord}
                onCancel={() => setAddingRecord(false)}
                saveLabel="Add record"
                bodyLabel="New learning record body"
              />
            )}
            {workspace.learningRecords.length === 0 ? (
              <p className="text-sm text-text-secondary">
                {aiBlocked
                  ? "No learning records yet. Write what you learned in your own words to keep it for review."
                  : "No learning records yet. Write what you learned so future lessons can build on it."}
              </p>
            ) : (
              <details
                className="group/section"
                open={recordsOpen}
                onToggle={(event) => setRecordsOpen(event.currentTarget.open)}
              >
                <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
                  <ChevronRight
                    aria-hidden
                    className="size-4 transition-transform group-open/section:rotate-90"
                  />
                  Show learning records ({workspace.learningRecords.length})
                </summary>
                <ul className="mt-3 flex flex-col gap-3">
                  {workspace.learningRecords.map((record) => (
                    <li
                      key={record.id}
                      id={`study-record-${record.id}`}
                      tabIndex={-1}
                      className="flex scroll-mt-16 flex-col gap-2 rounded-tile border border-border p-3.5 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                    >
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
                            {confirmingDelete === `record:${record.id}` ? (
                              <div
                                role="group"
                                aria-label={`Confirm delete record ${record.title}`}
                                className="flex flex-wrap items-center justify-end gap-2"
                              >
                                <Button
                                  type="button"
                                  variant="outline"
                                  size="sm"
                                  onClick={() => setConfirmingDelete(null)}
                                >
                                  Cancel
                                </Button>
                                <Button
                                  type="button"
                                  variant="destructive"
                                  size="sm"
                                  disabled={deletingRecordId === record.id}
                                  aria-busy={deletingRecordId === record.id || undefined}
                                  aria-label="Confirm delete record"
                                  onClick={() => void deleteRecord(record.id)}
                                >
                                  {deletingRecordId === record.id ? "Deleting." : "Delete record"}
                                </Button>
                              </div>
                            ) : (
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
                                  variant="destructiveOutline"
                                  size="sm"
                                  onClick={() => setConfirmingDelete(`record:${record.id}`)}
                                >
                                  Delete record
                                </Button>
                              </div>
                            )}
                          </div>
                          <MarkdownView markdown={record.bodyMarkdown} className="max-w-[68ch]" />
                        </>
                      )}
                    </li>
                  ))}
                </ul>
              </details>
            )}
          </CardContent>
        </Card>
      </section>

      <section id="study-notes" aria-label="Notes" className="scroll-mt-16">
        <Card>
          <CardHeader>
            <div className="flex flex-wrap items-center justify-between gap-2">
              <CardTitle>Notes</CardTitle>
              {!editingNotes && (
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={() => setEditingNotes(true)}
                >
                  <Pencil aria-hidden className="size-4" />
                  {workspace.notesMarkdown.trim() ? "Edit notes" : "Add notes"}
                </Button>
              )}
            </div>
          </CardHeader>
          <CardContent>
            {editingNotes ? (
              <MarkdownEditor
                label="Notes"
                hideLabel
                value={workspace.notesMarkdown}
                onSave={async (value) => {
                  await saveWorkspace(workspace.missionMarkdown, value);
                  setEditingNotes(false);
                }}
                onCancel={() => setEditingNotes(false)}
                helperText="Scratchpad for open questions, reminders and context. Supports Markdown."
                rows={5}
              />
            ) : workspace.notesMarkdown.trim() ? (
              <details className="group/section">
                <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
                  <ChevronRight
                    aria-hidden
                    className="size-4 transition-transform group-open/section:rotate-90"
                  />
                  Show notes
                </summary>
                <div className="mt-2">
                  <MarkdownView markdown={workspace.notesMarkdown} className="max-w-[68ch]" />
                </div>
              </details>
            ) : (
              <p className="text-sm text-text-secondary">
                No notes yet. Keep open questions, reminders or context here.
              </p>
            )}
          </CardContent>
        </Card>
      </section>
        </div>
      </div>

      <div className="flex flex-col gap-2 rounded-panel border border-danger/30 bg-danger/5 p-4 print:hidden dark:border-danger/50 dark:bg-danger/10">
        <p className="text-xs font-semibold tracking-[0.12em] text-danger uppercase">
          Danger zone
        </p>
        <p className="text-sm text-text-secondary">
          This removes the workspace, its resources, lessons, references, learning records and quiz
          attempts. It cannot be undone.
        </p>
        <div>
          <DeleteDialog
            path={`/api/v1/study-workspaces/${workspace.id}`}
            title={`Delete "${workspace.topic}"?`}
            body="This deletes the workspace and its resources, lessons, references, learning records and quiz attempts. This cannot be undone."
            triggerLabel="Delete this workspace"
            confirmLabel="Delete workspace"
            onDeleted={() => router.push("/study")}
          />
        </div>
      </div>
    </div>
  );
}
