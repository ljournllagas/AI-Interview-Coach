"use client";

import { Clock3, Plus } from "lucide-react";
import { useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";

import { Button, LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { apiFetch } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import { profilePresentation } from "@/lib/career-profiles/presentation";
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
  defaultProfileKey = null,
  suggestedTopics = [],
}: {
  workspaces: StudyWorkspaceSummary[];
  profiles: StudyProfileOption[];
  competenciesByProfile: Record<string, StudyCompetencyOption[]>;
  initialProfileKey: string | null;
  initialCompetencyKey: string | null;
  defaultProfileKey?: string | null;
  suggestedTopics?: { competencyKey: string; displayName: string }[];
}) {
  const router = useRouter();
  const validInitialProfile = profiles.some((profile) => profile.key === initialProfileKey)
    ? (initialProfileKey ?? "")
    : profiles.some((profile) => profile.key === defaultProfileKey)
      ? (defaultProfileKey ?? "")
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
  const [formOpen, setFormOpen] = useState(
    initialProfileKey !== null || initialCompetencyKey !== null,
  );
  const [error, setError] = useState<string | null>(null);
  const [formFocusToken, setFormFocusToken] = useState(0);
  const pendingFormFocusRef = useRef(false);
  const competencies = competenciesByProfile[profileKey] ?? [];
  const matchingWorkspaces =
    (initialProfileKey === null && initialCompetencyKey === null) || validInitialProfile === ""
      ? []
      : workspaces.filter(
          (workspace) =>
            workspace.careerProfileKey === validInitialProfile &&
            (validInitialCompetency === "" ||
              workspace.competencyKey === validInitialCompetency),
        );

  const competencySelected = profileKey !== "" && competencyKey !== "";
  const selectedCompetency = competencies.find(
    (competency) => competency.key === competencyKey,
  );

  const openSuggestedTopic = (suggestedTopic: {
    competencyKey: string;
    displayName: string;
  }) => {
    const chosenProfileKey =
      defaultProfileKey && profiles.some((profile) => profile.key === defaultProfileKey)
        ? defaultProfileKey
        : profileKey;
    const chosenName =
      (competenciesByProfile[chosenProfileKey] ?? []).find(
        (competency) => competency.key === suggestedTopic.competencyKey,
      )?.displayName ??
      suggestedTopics.find((topic) => topic.competencyKey === suggestedTopic.competencyKey)
        ?.displayName ??
      suggestedTopic.displayName;
    const knownCompetencyNames = new Set(
      [
        ...Object.values(competenciesByProfile).flatMap((list) =>
          list.map((competency) => competency.displayName.trim()),
        ),
        ...suggestedTopics.map((competency) => competency.displayName.trim()),
      ],
    );
    const typedTopic = topic.trim();
    if (typedTopic !== "" && knownCompetencyNames.has(typedTopic) && typedTopic !== chosenName) {
      setTopic("");
    }
    if (chosenProfileKey) {
      setProfileKey(chosenProfileKey);
    }
    setCompetencyKey(suggestedTopic.competencyKey);
    pendingFormFocusRef.current = true;
    setFormOpen(true);
    setFormFocusToken((token) => token + 1);
  };

  useEffect(() => {
    if (!formOpen || !pendingFormFocusRef.current) return;
    pendingFormFocusRef.current = false;
    const input = document.getElementById("study-topic");
    if (!input) return;
    input.scrollIntoView?.({ block: "start" });
    input.focus({ preventScroll: true });
  }, [formOpen, formFocusToken]);

  const create = async () => {
    if (creating) return;
    if (!topic.trim() && !competencySelected) {
      setError("Enter a topic or choose a competency.");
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
          competencyKey: competencySelected ? competencyKey : null,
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
        <Card className="border-primary/25 bg-primary-subtle/50">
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
                  className="flex flex-wrap items-center justify-between gap-2 rounded-field border border-border bg-surface px-3 py-2"
                >
                  <span className="text-sm font-medium text-text-primary">{workspace.topic}</span>
                  <LinkButton
                    href={`/study/${workspace.id}`}
                    size="sm"
                    variant="outline"
                    aria-label={`Open existing workspace: ${workspace.topic}`}
                  >
                    Open workspace
                  </LinkButton>
                </li>
              ))}
            </ul>
          </CardContent>
        </Card>
      )}

      <Card>
        <CardHeader>
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="flex flex-col gap-0.5">
              <CardTitle>Your study workspaces</CardTitle>
              {workspaces.length > 0 && (
                <p className="text-xs text-text-muted">
                  {workspaces.length} {workspaces.length === 1 ? "workspace" : "workspaces"}
                </p>
              )}
            </div>
            {!formOpen && (
              <Button
                type="button"
                variant={workspaces.length === 0 ? "default" : "outline"}
                size="sm"
                onClick={() => setFormOpen(true)}
              >
                <Plus aria-hidden className="size-4" />
                New study workspace
              </Button>
            )}
          </div>
        </CardHeader>
        <CardContent>
          {workspaces.length === 0 ? (
            <div className="flex flex-col gap-3">
              <p className="max-w-prose text-sm text-text-secondary">
                No study workspaces yet. Create one to keep resources, notes and learning records.
              </p>
              {suggestedTopics.length > 0 && (
                <div className="flex flex-col gap-2">
                  <p className="text-sm font-medium text-text-primary">Suggested topics</p>
                  <ul
                    aria-label="Suggested study topics"
                    className="flex flex-wrap gap-2"
                  >
                    {suggestedTopics.slice(0, 3).map((topic) => (
                      <li key={topic.competencyKey}>
                        <Button
                          type="button"
                          variant="outline"
                          size="sm"
                          onClick={() => openSuggestedTopic(topic)}
                        >
                          {topic.displayName}
                        </Button>
                      </li>
                    ))}
                  </ul>
                </div>
              )}
            </div>
          ) : (
            <ul className="flex flex-col gap-2.5">
              {workspaces.map((workspace) => {
                const presentation = workspace.careerProfileKey
                  ? profilePresentation(workspace.careerProfileKey)
                  : null;
                const Icon = presentation?.icon;

                return (
                  <li
                    key={workspace.id}
                    data-profile-accent={presentation?.accent}
                    className="flex flex-wrap items-start justify-between gap-3 rounded-tile border border-border p-3.5"
                  >
                    <div className="flex min-w-0 items-start gap-3">
                      {presentation && Icon && (
                        <span className="profile-icon grid size-9 shrink-0 place-items-center rounded-field">
                          <Icon aria-hidden className="size-4" />
                        </span>
                      )}
                      <div className="flex min-w-0 flex-col gap-1">
                        <h3 className="font-heading text-base font-semibold text-text-primary">
                          {workspace.topic}
                        </h3>
                        <p className="flex items-center gap-1.5 text-xs text-text-secondary">
                          <Clock3 aria-hidden className="size-3.5" />
                          Updated {formatManilaDate(workspace.updatedAt)}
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
                          }`}
                        </p>
                      </div>
                    </div>
                    <LinkButton
                      href={`/study/${workspace.id}`}
                      aria-label={`Open workspace: ${workspace.topic}`}
                      size="sm"
                      variant={workspaces.length === 1 ? "default" : "outline"}
                    >
                      Open workspace
                    </LinkButton>
                  </li>
                );
              })}
            </ul>
          )}
        </CardContent>
      </Card>

      {formOpen && (
        <Card>
          <CardHeader>
            <CardTitle>Create a study workspace</CardTitle>
            <p className="max-w-prose text-sm leading-relaxed text-text-muted">
              Choose a Career Profile and competency to start with curated resources already attached;
              the topic defaults to the competency name. Without a competency, add a topic and at least
              one resource before generating a lesson. Resources, notes and learning records work
              without a key; lessons, retrieval quizzes and references need a Gemini key and
              current AI consent.
            </p>
          </CardHeader>
          <CardContent className="flex flex-col gap-4">
            <div className="flex flex-col gap-1.5">
              <label htmlFor="study-topic" className="text-sm font-medium text-text-primary">
                Topic
              </label>
              <input
                id="study-topic"
                aria-describedby="study-topic-hint"
                value={topic}
                maxLength={200}
                disabled={creating}
                onChange={(event) => setTopic(event.target.value)}
                className="field-input"
                placeholder={
                  competencySelected
                    ? `${selectedCompetency?.displayName ?? "Selected competency"} (default)`
                    : "e.g. Distributed systems"
                }
              />
              <p id="study-topic-hint" className="max-w-prose text-sm text-text-muted">
                {competencySelected
                  ? "Optional: leave blank to use the selected competency name."
                  : "Required unless you choose a competency."}
              </p>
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
                  className="field-input"
                >
                  <option value="">No Career Profile</option>
                  {[...profiles]
                    .sort(
                      (left, right) =>
                        Number(right.key === defaultProfileKey) -
                        Number(left.key === defaultProfileKey),
                    )
                    .map((profile) => (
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
                  className="field-input"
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

            <details className="rounded-field border border-border px-3 py-2">
              <summary className="flex min-h-11 cursor-pointer items-center text-sm font-medium text-text-primary">
                More options: mission and notes
              </summary>
              <div className="flex flex-col gap-3 pb-2">
                <div className="flex flex-col gap-1.5">
                  <label htmlFor="study-mission" className="text-sm font-medium text-text-primary">
                    Mission
                  </label>
                  <textarea
                    id="study-mission"
                    value={mission}
                    rows={3}
                    disabled={creating}
                    onChange={(event) => setMission(event.target.value)}
                    className="field-textarea font-mono text-sm"
                    placeholder="What are you trying to be able to do? Supports Markdown."
                  />
                </div>
                <div className="flex flex-col gap-1.5">
                  <label htmlFor="study-notes" className="text-sm font-medium text-text-primary">
                    Notes
                  </label>
                  <textarea
                    id="study-notes"
                    value={notes}
                    rows={3}
                    disabled={creating}
                    onChange={(event) => setNotes(event.target.value)}
                    className="field-textarea font-mono text-sm"
                    placeholder="Open questions, reminders or context. Supports Markdown."
                  />
                </div>
              </div>
            </details>

            <div className="flex flex-wrap items-center gap-2">
              <Button
                type="button"
                disabled={creating}
                aria-busy={creating || undefined}
                onClick={() => void create()}
              >
                {creating ? "Creating." : "Create workspace"}
              </Button>
              {!(initialProfileKey !== null || initialCompetencyKey !== null) && (
                <Button
                  type="button"
                  variant="outline"
                  disabled={creating}
                  onClick={() => setFormOpen(false)}
                >
                  Cancel
                </Button>
              )}
            </div>
          </CardContent>
        </Card>
      )}
    </div>
  );
}
