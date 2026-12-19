"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";

import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { apiFetch } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import { formatManilaDate } from "@/lib/dates";
import type {
  StudyCompetencyOption,
  StudyProfileOption,
  StudyWorkspaceSummary,
  StudyWorkspaceView,
} from "@/lib/study/types";

export function StudyWorkspaceIndex({
  workspaces,
  profiles,
  competenciesByProfile,
  initialProfileKey,
  initialCompetencyKey,
}: {
  workspaces: StudyWorkspaceSummary[];
  profiles: StudyProfileOption[];
  competenciesByProfile: Record<string, StudyCompetencyOption[]>;
  initialProfileKey: string | null;
  initialCompetencyKey: string | null;
}) {
  const router = useRouter();
  const validInitialProfile = profiles.some((profile) => profile.key === initialProfileKey)
    ? (initialProfileKey ?? "")
    : "";
  const initialCompetencies = competenciesByProfile[validInitialProfile] ?? [];
  const validInitialCompetency = initialCompetencies.some(
    (competency) => competency.key === initialCompetencyKey,
  )
    ? (initialCompetencyKey ?? "")
    : "";
  const [topic, setTopic] = useState("");
  const [mission, setMission] = useState("");
  const [notes, setNotes] = useState("");
  const [profileKey, setProfileKey] = useState(validInitialProfile);
  const [competencyKey, setCompetencyKey] = useState(validInitialCompetency);
  const [creating, setCreating] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const competencies = competenciesByProfile[profileKey] ?? [];
  const matchingWorkspaces =
    validInitialProfile === ""
      ? []
      : workspaces.filter(
          (workspace) =>
            workspace.careerProfileKey === validInitialProfile &&
            (validInitialCompetency === "" ||
              workspace.competencyKey === validInitialCompetency),
        );

  const create = async () => {
    if (creating) return;
    if (!topic.trim()) {
      setError("Enter a topic.");
      return;
    }

    setError(null);
    setCreating(true);
    try {
      const created = await apiFetch<StudyWorkspaceView>("/api/v1/study-workspaces", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          topic,
          missionMarkdown: mission,
          notesMarkdown: notes,
          careerProfileKey: profileKey === "" ? null : profileKey,
          competencyKey:
            profileKey !== "" && competencyKey !== "" ? competencyKey : null,
        }),
      });
      router.push(`/study/${created.id}`);
    } catch (caught) {
      setError(userMessage(caught, "Couldn't create the study workspace. Try again."));
    } finally {
      setCreating(false);
    }
  };

  return (
    <div className="flex flex-col gap-6">
      {error && (
        <p
          role="alert"
          className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger"
        >
          {error}
        </p>
      )}

      {matchingWorkspaces.length > 0 && (
        <Card>
          <CardHeader>
            <CardTitle>
              {validInitialCompetency !== ""
                ? "Existing study workspaces for this competency"
                : "Existing study workspaces for this Career Profile"}
            </CardTitle>
          </CardHeader>
          <CardContent>
            <ul className="flex flex-col gap-2">
              {matchingWorkspaces.map((workspace) => (
                <li
                  key={workspace.id}
                  className="flex flex-wrap items-center justify-between gap-2 rounded-field border border-border px-3 py-2"
                >
                  <span className="text-sm font-medium text-text-primary">{workspace.topic}</span>
                  <Link
                    href={`/study/${workspace.id}`}
                    className="tap-link inline-flex min-h-11 items-center text-sm font-medium text-primary hover:underline"
                  >
                    {`Open existing workspace: ${workspace.topic}`}
                  </Link>
                </li>
              ))}
            </ul>
          </CardContent>
        </Card>
      )}

      <Card>
        <CardHeader>
          <CardTitle>Create a study workspace</CardTitle>
          <p className="text-xs text-text-muted">
            Add a topic and at least one resource before generating a lesson. Lessons stay grounded
            in the resources and learning records you add.
          </p>
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          <div className="flex flex-col gap-1.5">
            <label htmlFor="study-topic" className="text-sm font-medium text-text-primary">
              Topic
            </label>
            <input
              id="study-topic"
              value={topic}
              maxLength={200}
              disabled={creating}
              onChange={(event) => setTopic(event.target.value)}
              className="field-input min-h-11 rounded-field border border-border-control bg-surface px-3 text-sm text-text-primary"
              placeholder="e.g. Distributed systems"
            />
          </div>

          <div className="grid gap-4 sm:grid-cols-2">
            <div className="flex flex-col gap-1.5">
              <label
                htmlFor="study-profile"
                className="text-sm font-medium text-text-primary"
              >
                Career Profile (optional)
              </label>
              <select
                id="study-profile"
                value={profileKey}
                disabled={creating}
                onChange={(event) => {
                  setProfileKey(event.target.value);
                  setCompetencyKey("");
                }}
                className="field-input min-h-11 rounded-field border border-border-control bg-surface px-3 text-sm text-text-primary"
              >
                <option value="">No Career Profile</option>
                {profiles.map((profile) => (
                  <option key={profile.key} value={profile.key}>
                    {profile.displayName}
                  </option>
                ))}
              </select>
            </div>
            <div className="flex flex-col gap-1.5">
              <label
                htmlFor="study-competency"
                className="text-sm font-medium text-text-primary"
              >
                Competency (optional)
              </label>
              <select
                id="study-competency"
                value={competencyKey}
                disabled={creating || profileKey === ""}
                onChange={(event) => setCompetencyKey(event.target.value)}
                className="field-input min-h-11 rounded-field border border-border-control bg-surface px-3 text-sm text-text-primary"
              >
                <option value="">No competency</option>
                {competencies.map((competency) => (
                  <option key={competency.key} value={competency.key}>
                    {competency.displayName}
                  </option>
                ))}
              </select>
            </div>
          </div>

          <div className="flex flex-col gap-1.5">
            <label htmlFor="study-mission" className="text-sm font-medium text-text-primary">
              Mission (Markdown)
            </label>
            <textarea
              id="study-mission"
              value={mission}
              rows={3}
              disabled={creating}
              onChange={(event) => setMission(event.target.value)}
              className="w-full rounded-field border border-border-control bg-surface px-3 py-2 font-mono text-sm text-text-primary"
              placeholder="What are you trying to be able to do?"
            />
          </div>

          <div className="flex flex-col gap-1.5">
            <label htmlFor="study-notes" className="text-sm font-medium text-text-primary">
              Notes (Markdown)
            </label>
            <textarea
              id="study-notes"
              value={notes}
              rows={3}
              disabled={creating}
              onChange={(event) => setNotes(event.target.value)}
              className="w-full rounded-field border border-border-control bg-surface px-3 py-2 font-mono text-sm text-text-primary"
              placeholder="Open questions, reminders or context"
            />
          </div>

          <div>
            <Button
              type="button"
              disabled={creating}
              aria-busy={creating || undefined}
              onClick={() => void create()}
            >
              {creating ? "Creating." : "Create workspace"}
            </Button>
          </div>
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Your study workspaces</CardTitle>
        </CardHeader>
        <CardContent>
          {workspaces.length === 0 ? (
            <p className="text-sm text-text-secondary">
              No study workspaces yet. Create one above to start a guided study.
            </p>
          ) : (
            <ul className="flex flex-col gap-3">
              {workspaces.map((workspace) => (
                <li
                  key={workspace.id}
                  className="flex flex-col gap-1 rounded-field border border-border p-3"
                >
                  <div className="flex flex-wrap items-start justify-between gap-2">
                    <h3 className="font-heading text-base font-semibold text-text-primary">
                      {workspace.topic}
                    </h3>
                    <Link
                      href={`/study/${workspace.id}`}
                      aria-label={`Open workspace: ${workspace.topic}`}
                      className="tap-link inline-flex min-h-11 items-center text-sm font-medium text-primary hover:underline"
                    >
                      Open workspace
                    </Link>
                  </div>
                  <p className="text-xs text-text-secondary">
                    {workspace.careerProfileDisplayName
                      ? workspace.careerProfileDisplayName
                      : "No Career Profile linked"}
                  </p>
                  <p className="text-xs text-text-muted">
                    {`${workspace.resourceCount} ${
                      workspace.resourceCount === 1 ? "resource" : "resources"
                    } · ${workspace.lessonCount} ${
                      workspace.lessonCount === 1 ? "lesson" : "lessons"
                    } · ${workspace.referenceDocCount} ${
                      workspace.referenceDocCount === 1 ? "reference" : "references"
                    } · ${workspace.learningRecordCount} ${
                      workspace.learningRecordCount === 1 ? "record" : "records"
                    } · Updated ${formatManilaDate(workspace.updatedAt)}`}
                  </p>
                </li>
              ))}
            </ul>
          )}
        </CardContent>
      </Card>
    </div>
  );
}
