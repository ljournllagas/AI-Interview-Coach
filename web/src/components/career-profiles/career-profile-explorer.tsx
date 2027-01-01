"use client";

import { BookOpen, Check, ChevronRight, Dumbbell, GraduationCap, Library, Sparkles } from "lucide-react";
import Link from "next/link";
import { useRef, useState, type MouseEvent } from "react";

import { useAiAccess } from "@/components/ai/ai-access-provider";
import { SaveLearningPlanButton } from "@/components/career-profiles/save-learning-plan-button";
import { LevelPracticeList } from "@/components/progress/level-practice-list";
import { ProjectCard } from "@/components/projects/project-card";
import { ReadyCheckLink } from "@/components/ready-check/ready-check-link";
import { Button, LinkButton } from "@/components/ui/button";
import { aiAccessBlockers } from "@/lib/ai/key-state";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import type { ProjectProgress } from "@/lib/projects/types";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { StatusPill } from "@/components/ui/status-pill";
import {
  learningLevels,
  type CareerProfileCompetencies,
  type CareerProfileDetail,
  type CareerProfileRubricStudy,
  type CareerProfileSummary,
  type CompetencySkillView,
  type CompetencyView,
  type LearningLevel,
} from "@/lib/career-profiles/types";
import {
  competencyHubHref,
  prepBankQuestionHref,
  studyWorkspaceFormHref,
} from "@/lib/career-profiles/links";
import {
  difficultyLabel,
  formatWeight,
  languageLabel,
  profilePresentation,
} from "@/lib/career-profiles/presentation";
import type { CodingChallenge } from "@/lib/coding/types";
import { formatManilaDate } from "@/lib/dates";
import type { LevelPracticeRow } from "@/lib/progress/level-practice";
import type { SkillProgressView, SkillsProgressView } from "@/lib/progress/types";
import { cn } from "@/lib/utils";

const proficiencyLabels: Record<string, string> = {
  beginner: "Beginner",
  basic: "Basic",
  intermediate: "Intermediate",
  advanced: "Advanced",
  expert: "Expert",
};

const proficiencyRanks: Record<string, number> = {
  beginner: 1,
  basic: 2,
  intermediate: 3,
  advanced: 4,
  expert: 5,
};

const confidenceLabels: Record<string, string> = {
  low: "Low",
  medium: "Medium",
  high: "High",
};

export type LearningPriority = {
  competencyKey: string;
  displayName: string;
  category: string;
  coverageWeight: number;
  assessedCount: number;
  skillCount: number;
  priority: number;
};

export function proficiencyRank(value: string | null | undefined): number {
  return typeof value === "string" ? (proficiencyRanks[value] ?? 0) : 0;
}

export function learningPriorities(
  competencyViews: CompetencyView[],
  skillsProgress: SkillsProgressView | null,
): LearningPriority[] {
  const progressBySkillKey = skillsProgress
    ? new Map(skillsProgress.skills.map((skill) => [skill.skillKey, skill]))
    : null;

  return competencyViews
    .flatMap((competency, index) => {
      const skillCount = competency.skills.length;
      if (skillCount === 0) return [];

      let totalGap = 0;
      let assessedCount = 0;
      for (const skill of competency.skills) {
        const entry = progressBySkillKey?.get(skill.key);
        const rank = entry ? proficiencyRank(entry.proficiency) : 0;
        if (rank > 0) assessedCount++;
        totalGap += (5 - rank) / 5;
      }

      const averageGap = totalGap / skillCount;
      const priority =
        Math.round(competency.coverageWeight * averageGap * 1_000_000) / 1_000_000;
      if (priority <= 0) return [];

      return [
        {
          competencyKey: competency.key,
          displayName: competency.displayName,
          category: competency.category,
          coverageWeight: competency.coverageWeight,
          assessedCount,
          skillCount,
          priority,
          index,
        },
      ];
    })
    .sort(
      (left, right) =>
        right.priority - left.priority ||
        right.coverageWeight - left.coverageWeight ||
        left.index - right.index,
    )
    .map((entry) => ({
      competencyKey: entry.competencyKey,
      displayName: entry.displayName,
      category: entry.category,
      coverageWeight: entry.coverageWeight,
      assessedCount: entry.assessedCount,
      skillCount: entry.skillCount,
      priority: entry.priority,
    }));
}

function codingEntries(raw: unknown): { language: string; execution: boolean }[] {
  if (!Array.isArray(raw)) return [];

  return raw.flatMap((entry) => {
    if (!entry || typeof entry !== "object" || Array.isArray(entry)) return [];
    const record = entry as Record<string, unknown>;
    return [
      {
        language: typeof record.language === "string" ? record.language.trim() : "",
        execution: record.execution === true,
      },
    ];
  });
}

function groupCompetencies(competencies: CompetencyView[]) {
  const groups = new Map<string, { category: string; weight: number; competencies: CompetencyView[] }>();
  for (const competency of competencies) {
    const group = groups.get(competency.category);
    if (group) {
      group.weight += competency.coverageWeight;
      group.competencies.push(competency);
    } else {
      groups.set(competency.category, {
        category: competency.category,
        weight: competency.coverageWeight,
        competencies: [competency],
      });
    }
  }

  return [...groups.values()];
}

function categoryAnchor(category: string): string {
  return `category-${category.toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-|-$/g, "")}`;
}

function proficiencyLabel(proficiency: string | null | undefined): string {
  if (!proficiency) return "Not yet assessed";
  return proficiencyLabels[proficiency] ?? "Not yet assessed";
}

function skillRow(
  skill: CompetencySkillView,
  progressBySkillKey: Map<string, SkillProgressView> | null,
) {
  const entry = progressBySkillKey?.get(skill.key) ?? null;
  const hasDetails = entry !== null && entry.evidenceCount > 0;

  return (
    <li
      key={skill.key}
      className="rounded-field border border-border bg-background/50 px-3 py-2 text-xs"
    >
      <div className="flex flex-wrap items-center justify-between gap-x-3 gap-y-1">
        <span className="font-medium text-text-primary">{skill.displayName}</span>
        {progressBySkillKey !== null && (
          <span className="text-text-secondary">
            {entry ? proficiencyLabel(entry.proficiency) : "Not yet assessed"}
          </span>
        )}
      </div>
      {hasDetails && (
        <details className="group/skill mt-1 text-text-secondary">
          <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1 text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
            <ChevronRight
              aria-hidden
              className="size-3.5 transition-transform group-open/skill:rotate-90"
            />
            Evidence details
          </summary>
          <div className="mt-1 flex flex-wrap gap-x-2.5 gap-y-1 pb-1">
            <span>{`Evidence: ${entry.evidenceCount}`}</span>
            {entry.confidence && confidenceLabels[entry.confidence] && (
              <span>{`Confidence: ${confidenceLabels[entry.confidence]}`}</span>
            )}
            {entry.lastAssessedAt && (
              <span>{`Last assessed ${formatManilaDate(entry.lastAssessedAt)}`}</span>
            )}
          </div>
        </details>
      )}
    </li>
  );
}

export function CareerProfileExplorer({
  profiles,
  primaryProfileKey,
  selectedProfileKeys,
  selectedProfile,
  detail,
  competencies,
  skillsProgress,
  selectedLevel,
  codingChallenges,
  rubricStudy,
  levelRows = null,
  project = null,
  showReadyCheck = false,
}: {
  profiles: CareerProfileSummary[];
  primaryProfileKey: string | null;
  selectedProfileKeys: string[];
  selectedProfile: CareerProfileSummary;
  detail: CareerProfileDetail;
  competencies: CareerProfileCompetencies;
  skillsProgress: SkillsProgressView | null;
  selectedLevel: LearningLevel;
  codingChallenges: CodingChallenge[];
  rubricStudy: CareerProfileRubricStudy | null;
  /** The self-rated list for the selected level; null keeps the suggested learning order. */
  levelRows?: LevelPracticeRow[] | null;
  project?: ProjectProgress | null;
  /** True for Junior, or when the learner saved no level (F12 R15). */
  showReadyCheck?: boolean;
}) {
  const { aiAccess, aiConsentState } = useAiAccess();
  const aiBlocked = !aiAccess.aiAvailable;
  const blockers = aiAccessBlockers(aiAccess, aiConsentState);
  const unlockHref = blockers.needsKey ? "/settings#gemini-key" : "/settings#privacy";
  const unlockLabel = blockers.needsKey ? "Add Gemini API key" : "Review AI consent";
  const progressBySkillKey = skillsProgress
    ? new Map(skillsProgress.skills.map((skill) => [skill.skillKey, skill]))
    : null;
  const capabilities = codingEntries(detail.codingCapabilities);
  const groups = groupCompetencies(competencies.competencies);
  const priorities = learningPriorities(competencies.competencies, skillsProgress).slice(0, 3);
  const profileChallenges = codingChallenges.filter(
    (challenge) => challenge.careerProfileKey === selectedProfile.key,
  );
  const [selectedKeys, setSelectedKeys] = useState(selectedProfileKeys);
  const [addingKey, setAddingKey] = useState<string | null>(null);
  const [selectionMessage, setSelectionMessage] = useState<string | null>(null);
  const [selectionError, setSelectionError] = useState<string | null>(null);
  const isPrimarySelected = selectedProfile.key === primaryProfileKey;
  const profileQuery = `profile=${encodeURIComponent(selectedProfile.key)}`;
  const levelQuery = `level=${encodeURIComponent(selectedLevel)}`;
  // Without AI a learning interview cannot run, so Practice opens the key-free Prep Bank.
  const practiceHref = (competencyKey: string) => {
    if (!aiBlocked) {
      return `/interviews/new?${profileQuery}&${levelQuery}&mode=learning&competency=${encodeURIComponent(competencyKey)}`;
    }
    const questionId = levelRows?.find((row) => row.competencyKey === competencyKey)?.questionId;
    return questionId
      ? prepBankQuestionHref(selectedProfile.key, competencyKey, questionId)
      : `/drills?view=prep-bank&${profileQuery}&competency=${encodeURIComponent(competencyKey)}`;
  };
  const practiceLabel = (name: string) =>
    `Practice ${name} with ${aiBlocked ? "Prep Bank questions" : "a learning interview"}`;
  const pickerRef = useRef<HTMLDetailsElement>(null);
  // Picking a profile navigates in place, so close the chooser and keep focus on its summary.
  const closePicker = (event: MouseEvent) => {
    if (event.metaKey || event.ctrlKey || event.shiftKey) return;
    const picker = pickerRef.current;
    if (!picker) return;
    picker.open = false;
    picker.querySelector("summary")?.focus();
  };
  const orderedProfiles =
    primaryProfileKey === null
      ? profiles
      : [...profiles].sort(
          (left, right) =>
            Number(right.key === primaryProfileKey) - Number(left.key === primaryProfileKey),
        );

  const addToProfiles = async (profile: CareerProfileSummary) => {
    if (addingKey !== null || selectedKeys.includes(profile.key)) return;
    setAddingKey(profile.key);
    setSelectionMessage(null);
    setSelectionError(null);
    try {
      const primaryKey =
        primaryProfileKey && selectedKeys.includes(primaryProfileKey)
          ? primaryProfileKey
          : profile.key;
      await apiFetch("/api/v1/career-profile-selections", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          profileKeys: [...selectedKeys, profile.key],
          primaryProfileKey: primaryKey,
        }),
      });
      setSelectedKeys((current) => [...current, profile.key]);
      invalidateBootstrap();
      setSelectionMessage(`${profile.displayName} added to your Career Profiles.`);
    } catch (caught) {
      setSelectionError(userMessage(caught, "Couldn't add this Career Profile. Try again."));
    } finally {
      setAddingKey(null);
    }
  };
  const selectedPresentation = profilePresentation(selectedProfile.key);
  const SelectedIcon = selectedPresentation.icon;
  const levelLabel =
    learningLevels.find((level) => level.value === selectedLevel)?.label ?? "Mid-level";
  const linkedSkillCount = competencies.competencies.reduce(
    (total, competency) => total + competency.skills.length,
    0,
  );

  const studyLink = (competencyKey: string, name: string) => (
    <LinkButton
      href={studyWorkspaceFormHref(detail.key, competencyKey)}
      aria-label={`Open or create study workspace for ${name}`}
      variant="outline"
      size="sm"
    >
      <BookOpen aria-hidden className="size-4" />
      Study
    </LinkButton>
  );

  return (
    <div className="flex flex-col gap-6">
      <section aria-label="Career Profile picker" className="flex flex-col gap-3">
        <details ref={pickerRef} className="group/picker">
          <summary className="flex min-h-11 cursor-pointer list-none flex-wrap items-center justify-between gap-x-4 gap-y-1 rounded-tile border border-border bg-surface px-4 py-2 text-sm outline-none hover:border-border-strong focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
            <span className="min-w-0 text-text-secondary">
              Profile:{" "}
              <span className="font-medium text-text-primary">{selectedProfile.displayName}</span>
            </span>
            <span className="inline-flex items-center gap-1 font-medium text-primary">
              <ChevronRight
                aria-hidden
                className="size-4 transition-transform group-open/picker:rotate-90"
              />
              Change profile
            </span>
          </summary>
          <div className="mt-3 flex flex-col gap-3">
            <div className="flex flex-wrap items-baseline justify-between gap-2">
              <h2 className="font-heading text-xl font-semibold tracking-[-0.03em] text-text-primary">
                Choose a Career Profile
              </h2>
              <p className="max-w-prose text-sm text-text-muted">
                {profiles.length} tracks · switch any time
              </p>
            </div>
            <div className="grid grid-cols-2 gap-2.5 sm:gap-3 lg:grid-cols-4">
              {orderedProfiles.map((profile) => {
                const selected = profile.key === selectedProfile.key;
                const presentation = profilePresentation(profile.key);
                const Icon = presentation.icon;
                const inMyProfiles = selectedKeys.includes(profile.key);

                return (
                  // The tile holds its "Add to my profiles" action, so every action sits inside a tile
                  // and lines up at the tile's bottom edge.
                  <div
                    key={profile.key}
                    data-profile-tile
                    data-profile-accent={presentation.accent}
                    className={cn(
                      "flex min-w-0 flex-col gap-2 rounded-tile border p-3 transition-colors sm:p-4",
                      selected
                        ? "border-primary bg-primary-subtle shadow-[inset_0_0_0_1px_var(--color-primary)]"
                        : "border-border bg-surface has-[a:hover]:border-border-strong has-[a:hover]:bg-background",
                    )}
                  >
                    <Link
                      href={`/career-profiles?profile=${encodeURIComponent(profile.key)}&level=${encodeURIComponent(selectedLevel)}`}
                      aria-current={selected ? "page" : undefined}
                      onClick={closePicker}
                      className="group flex min-w-0 flex-1 flex-col gap-2 rounded-field outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                    >
                      <span className="flex items-start justify-between gap-2">
                        <span className="profile-icon grid size-9 shrink-0 place-items-center rounded-field">
                          <Icon aria-hidden className="size-4" />
                        </span>
                        <span className="flex items-center gap-1.5">
                          {profile.key === primaryProfileKey && (
                            <StatusPill tone="primary">Default</StatusPill>
                          )}
                          {selected && (
                            <span className="grid size-5 place-items-center rounded-full bg-primary text-primary-foreground">
                              <Check aria-hidden className="size-3" />
                              <span className="sr-only">Selected</span>
                            </span>
                          )}
                        </span>
                      </span>
                      <span className="flex min-w-0 flex-col gap-1">
                        <span className="text-sm leading-snug font-medium text-text-primary">
                          {profile.displayName}
                        </span>
                        <span className="max-w-prose text-sm leading-snug text-text-secondary">
                          {presentation.hook}
                        </span>
                      </span>
                    </Link>
                    {!inMyProfiles && (
                      <Button
                        type="button"
                        variant="outline"
                        size="sm"
                        disabled={addingKey !== null}
                        onClick={() => void addToProfiles(profile)}
                        className="mt-auto w-full justify-center"
                      >
                        {addingKey === profile.key ? "Adding…" : "Add to my profiles"}
                      </Button>
                    )}
                  </div>
                );
              })}
            </div>
          </div>
        </details>
        {showReadyCheck && <ReadyCheckLink />}
        {selectionMessage && (
          <p role="status" className="text-sm text-success">
            {selectionMessage}
          </p>
        )}
        {selectionError && (
          <p role="alert" className="text-sm text-danger">
            {selectionError}
          </p>
        )}
      </section>

      <Card data-profile-accent={selectedPresentation.accent} className="overflow-hidden">
        <div className="flex flex-col gap-4 p-5 sm:p-6">
          <div className="flex flex-wrap items-start justify-between gap-4">
            <div className="flex min-w-0 items-start gap-3.5">
              <span className="profile-icon grid size-12 shrink-0 place-items-center rounded-tile">
                <SelectedIcon aria-hidden className="size-6" />
              </span>
              <div className="flex min-w-0 flex-col gap-1">
                <div className="flex flex-wrap items-center gap-2">
                  <h2 className="font-heading text-2xl font-semibold tracking-[-0.03em] text-text-primary">
                    {detail.displayName}
                  </h2>
                  {isPrimarySelected && <StatusPill tone="primary">Your default</StatusPill>}
                </div>
                <p className="text-sm font-medium text-text-secondary">
                  {selectedPresentation.hook}
                </p>
              </div>
            </div>
            <dl className="flex flex-wrap gap-x-5 gap-y-2 text-xs">
              <div className="flex flex-col">
                <dt className="text-text-muted">Competencies</dt>
                <dd className="metric text-base font-semibold text-text-primary">
                  {competencies.competencies.length}
                </dd>
              </div>
              <div className="flex flex-col">
                <dt className="text-text-muted">Linked skills</dt>
                <dd className="metric text-base font-semibold text-text-primary">
                  {linkedSkillCount}
                </dd>
              </div>
              <div className="flex flex-col">
                <dt className="text-text-muted">Rubric dimensions</dt>
                <dd className="metric text-base font-semibold text-text-primary">
                  {competencies.rubricDimensions.length}
                </dd>
              </div>
            </dl>
          </div>

          <p className="max-w-lg text-sm leading-relaxed text-text-secondary">
            {detail.description}
          </p>

          <div className="grid grid-cols-2 gap-2.5 sm:flex sm:flex-wrap sm:items-center">
            {aiBlocked ? (
              <>
                <LinkButton
                  href={`/drills?profile=${encodeURIComponent(selectedProfile.key)}`}
                  className="w-full justify-center sm:w-auto"
                >
                  <Dumbbell aria-hidden />
                  Interview Drills
                </LinkButton>
                <LinkButton
                  href={unlockHref}
                  variant="outline"
                  // Half of a 390px screen is narrower than this label, so it wraps.
                  className="h-auto min-h-11 w-full justify-center px-3 text-center whitespace-normal sm:w-auto"
                >
                  <Sparkles aria-hidden />
                  {unlockLabel}
                </LinkButton>
              </>
            ) : (
              <>
                <LinkButton
                  href={`/interviews/new?${profileQuery}&${levelQuery}`}
                  className="w-full justify-center sm:w-auto"
                >
                  Start interview
                </LinkButton>
                <LinkButton
                  href={`/drills?profile=${encodeURIComponent(selectedProfile.key)}`}
                  variant="outline"
                  className="w-full justify-center sm:w-auto"
                >
                  <Dumbbell aria-hidden />
                  Interview Drills
                </LinkButton>
              </>
            )}
            <LinkButton
              href={`/progress?${profileQuery}`}
              variant="outline"
              className="w-full justify-center sm:w-auto"
            >
              View progress
            </LinkButton>
            <LinkButton
              href="/settings#career-profiles"
              variant="ghost"
              className="w-full justify-center sm:w-auto"
            >
              Manage profiles
            </LinkButton>
          </div>

          <nav aria-label="Learning level" className="flex flex-col gap-2">
            <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
              Learning level
            </p>
            <div className="grid grid-cols-2 gap-2 sm:flex sm:flex-wrap sm:items-center">
              {learningLevels.map((level) => {
                const selected = level.value === selectedLevel;

                return (
                  <Link
                    key={level.value}
                    href={`/career-profiles?${profileQuery}&level=${encodeURIComponent(level.value)}`}
                    aria-current={selected ? "page" : undefined}
                    className={cn(
                      "inline-flex min-h-11 items-center justify-center rounded-full border px-3.5 text-sm transition-colors focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background sm:justify-start",
                      selected
                        ? "border-primary bg-primary-subtle font-medium text-primary shadow-[inset_0_0_0_1px_var(--color-primary)]"
                        : "border-border bg-background/40 text-text-secondary hover:border-border-strong hover:bg-background hover:text-text-primary",
                    )}
                  >
                    {level.label}
                  </Link>
                );
              })}
            </div>
            <p className="max-w-prose text-sm leading-relaxed text-text-secondary">
              Expectations below reflect the {levelLabel} level. Pick another level to compare what
              interviewers expect.
            </p>
          </nav>

          <details className="group/details text-sm text-text-muted">
            <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 text-sm font-medium text-text-secondary outline-none hover:text-text-primary focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
              <ChevronRight
                aria-hidden
                className="size-4 shrink-0 transition-transform group-open/details:rotate-90"
              />
              Profile details
            </summary>
            <p className="pb-1">
              Version {detail.currentVersion} · Rubric {detail.rubricVersion} · Published{" "}
              {formatManilaDate(detail.publishedAt)}
            </p>
          </details>
        </div>
      </Card>

      <div className="grid items-start gap-4 xl:grid-cols-[minmax(0,1.6fr)_minmax(18rem,0.9fr)] xl:gap-5">
        <section aria-label="Competencies" className="flex min-w-0 flex-col gap-4">
          <div className="flex flex-wrap items-baseline justify-between gap-2">
            <h2 className="font-heading text-xl font-semibold tracking-[-0.03em] text-text-primary">
              Learning Map
            </h2>
            {groups.length > 0 && (
              <p className="text-xs text-text-muted">
                {groups.length} areas · {competencies.competencies.length} competencies ·{" "}
                {formatWeight(groups.reduce((total, group) => total + group.weight, 0))} coverage
              </p>
            )}
          </div>

          {groups.length > 0 && (
            <nav aria-label="Competency categories" className="flex flex-wrap gap-2">
              {groups.map((group) => (
                <a
                  key={group.category}
                  href={`#${categoryAnchor(group.category)}`}
                  className="inline-flex min-h-11 items-center gap-1.5 rounded-full border border-border bg-surface px-3.5 text-xs text-text-secondary transition-colors hover:border-border-strong hover:text-text-primary focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                >
                  <span>{group.category}</span>
                  <span className="text-text-muted">{formatWeight(group.weight)}</span>
                </a>
              ))}
            </nav>
          )}

          {levelRows ? (
            <LevelPracticeList
              level={selectedLevel}
              rows={levelRows}
              primary={false}
              rowAction={(row) => studyLink(row.competencyKey, row.displayName)}
            >
              {priorities.length > 0 && (
                <div className="mt-3 flex flex-col gap-2 border-t border-border pt-3">
                  <p className="max-w-prose text-sm text-text-secondary">
                    Your learning plan ranks by assessed evidence and exam weight.
                  </p>
                  <SaveLearningPlanButton careerProfileKey={detail.key} />
                </div>
              )}
            </LevelPracticeList>
          ) : (
            <Card>
              <CardHeader>
                <CardTitle>Suggested learning order</CardTitle>
                <p className="max-w-prose text-sm leading-relaxed text-text-secondary">
                  Start here: the topics that carry the most weight for {detail.displayName} and
                  still need evidence.
                </p>
              </CardHeader>
              <CardContent>
                {priorities.length === 0 ? (
                  <p className="text-sm text-text-secondary">
                    No learning priorities identified from the current skill profile.
                  </p>
                ) : (
                  <ol className="flex flex-col divide-y divide-border">
                    {priorities.map((priority, index) => (
                      <li
                        key={priority.competencyKey}
                        className="flex flex-col gap-2.5 py-3 first:pt-0 last:pb-0 sm:flex-row sm:items-center sm:gap-3"
                      >
                        <span className="flex min-w-0 flex-1 items-start gap-2.5">
                          <span className="metric mt-0.5 grid size-6 shrink-0 place-items-center rounded-full border border-primary/20 bg-primary-subtle text-xs font-semibold text-primary">
                            {index + 1}
                          </span>
                          <span className="flex min-w-0 flex-col gap-0.5">
                            <span className="font-medium text-text-primary">
                              {priority.displayName}
                            </span>
                            <span className="text-xs text-text-secondary">
                              {priority.category} · {formatWeight(priority.coverageWeight)} coverage ·{" "}
                              {priority.assessedCount} of {priority.skillCount} linked skills assessed
                            </span>
                          </span>
                        </span>
                        <span className="flex shrink-0 flex-wrap items-center gap-2 pl-9 sm:justify-end sm:pl-0">
                          <LinkButton
                            href={practiceHref(priority.competencyKey)}
                            aria-label={practiceLabel(priority.displayName)}
                            variant="outline"
                            size="sm"
                          >
                            <GraduationCap aria-hidden className="size-4" />
                            Practice
                          </LinkButton>
                          {studyLink(priority.competencyKey, priority.displayName)}
                        </span>
                      </li>
                    ))}
                  </ol>
                )}
                {priorities.length > 0 && (
                  <div className="mt-3 border-t border-border pt-3">
                    <SaveLearningPlanButton careerProfileKey={detail.key} />
                  </div>
                )}
              </CardContent>
            </Card>
          )}

          {project && <ProjectCard progress={project} />}

          {groups.length === 0 ? (
            <Card>
              <CardContent>
                <p className="text-sm text-text-secondary">
                  No competencies are published for this profile.
                </p>
              </CardContent>
            </Card>
          ) : (
            groups.map((group) => (
              <section
                key={group.category}
                id={categoryAnchor(group.category)}
                className="flex scroll-mt-4 flex-col gap-2.5"
              >
                <div className="flex flex-wrap items-baseline justify-between gap-2">
                  <h3 className="font-heading text-lg font-semibold tracking-[-0.02em] text-text-primary">
                    {group.category}
                  </h3>
                  <span className="metric text-xs font-semibold text-primary">
                    {formatWeight(group.weight)} coverage
                  </span>
                </div>
                <div className="grid gap-2.5">
                  {group.competencies.map((competency, index) => {
                    const expectation = competency.levelExpectations?.[selectedLevel]?.trim();

                    return (
                      <Card key={competency.key} className="gap-0 py-0">
                        <details
                          name={`competency-${detail.key}`}
                          open={group.category === groups[0]?.category && index === 0}
                          className="group/competency"
                        >
                          <summary className="flex min-h-14 cursor-pointer list-none items-center justify-between gap-3 px-(--card-spacing) py-3 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
                            <span className="flex min-w-0 items-center gap-2.5">
                              <ChevronRight
                                aria-hidden
                                className="size-4 shrink-0 text-text-muted transition-transform group-open/competency:rotate-90"
                              />
                              <h4 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                                {competency.displayName}
                              </h4>
                            </span>
                            <StatusPill tone="neutral">
                              {formatWeight(competency.coverageWeight)}
                            </StatusPill>
                          </summary>
                          <CardContent className="flex flex-col gap-3 pb-(--card-spacing)">
                            <p className="max-w-lg text-sm leading-relaxed text-text-secondary">
                              {competency.description}
                            </p>
                            <div className="flex flex-wrap items-center gap-2">
                              <LinkButton
                                href={practiceHref(competency.key)}
                                aria-label={practiceLabel(competency.displayName)}
                                variant="outline"
                                size="sm"
                              >
                                <GraduationCap aria-hidden className="size-4" />
                                Practice
                              </LinkButton>
                              {studyLink(competency.key, competency.displayName)}
                              <LinkButton
                                href={competencyHubHref(detail.key, competency.key)}
                                aria-label={`Open competency hub for ${competency.displayName}`}
                                variant="outline"
                                size="sm"
                              >
                                <Library aria-hidden className="size-4" />
                                Open competency hub
                              </LinkButton>
                            </div>
                            <div className="flex flex-col gap-1 rounded-field bg-background/60 p-3">
                              <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
                                At {levelLabel}
                              </p>
                              <p className="max-w-lg text-sm leading-relaxed text-text-primary">
                                {expectation || "No expectation published for this level."}
                              </p>
                            </div>
                            <div className="flex flex-col gap-1.5">
                              <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
                                Linked skills
                              </p>
                              {competency.skills.length === 0 ? (
                                <p className="text-sm text-text-secondary">
                                  No linked skills are published.
                                </p>
                              ) : (
                                <ul className="flex flex-col gap-1.5">
                                  {competency.skills.map((skill) =>
                                    skillRow(skill, progressBySkillKey),
                                  )}
                                </ul>
                              )}
                            </div>
                          </CardContent>
                        </details>
                      </Card>
                    );
                  })}
                </div>
              </section>
            ))
          )}
        </section>

        <aside className="flex flex-col gap-4" aria-label="Scoring and practice">
          <Card>
            <CardHeader>
              <CardTitle>Rubric dimensions</CardTitle>
              <p className="max-w-prose text-sm text-text-muted">How your answers are scored overall.</p>
            </CardHeader>
            <CardContent>
              {competencies.rubricDimensions.length === 0 ? (
                <p className="text-sm text-text-secondary">
                  No rubric dimensions are published for this profile.
                </p>
              ) : (
                <ul className="flex flex-col gap-2">
                  {competencies.rubricDimensions.map((dimension) => {
                    const guide = rubricStudy?.dimensions.find(
                      (item) => item.key === dimension.key,
                    );
                    const evidence = guide?.evidenceRequirement.trim() ?? "";
                    const anchors = guide?.anchors ?? [];
                    const showGuide = guide !== undefined && (evidence !== "" || anchors.length > 0);

                    return (
                      <li
                        key={dimension.key}
                        className="flex flex-col gap-2 border-t border-border pt-2 text-sm first:border-t-0 first:pt-0"
                      >
                        <div className="flex items-center justify-between gap-3">
                          <span className="text-text-secondary">{dimension.displayName}</span>
                          <span className="metric font-semibold text-text-primary tabular-nums">
                            {formatWeight(dimension.weight)}
                          </span>
                        </div>
                        {showGuide && (
                          <details className="group/guide text-sm text-text-secondary">
                            <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 rounded-field text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]">
                              <ChevronRight
                                aria-hidden
                                className="size-4 shrink-0 transition-transform group-open/guide:rotate-90"
                              />
                              Scoring guide for {dimension.displayName}
                            </summary>
                            {evidence !== "" && <p className="mb-1.5">Evidence: {evidence}</p>}
                            {anchors.length > 0 && (
                              <ul className="flex flex-col gap-1">
                                {anchors.map((anchor) => (
                                  <li key={anchor.band}>
                                    {anchor.band}: {anchor.description}
                                  </li>
                                ))}
                              </ul>
                            )}
                          </details>
                        )}
                      </li>
                    );
                  })}
                </ul>
              )}
            </CardContent>
          </Card>

          {capabilities.length > 0 && (
            <Card>
              <CardHeader>
                <CardTitle>Coding capability</CardTitle>
              </CardHeader>
              <CardContent className="flex flex-col gap-2">
                {capabilities.map((capability, index) => (
                  <div
                    key={index}
                    className="flex flex-col gap-1 border-t border-border pt-2 text-sm first:border-t-0 first:pt-0"
                  >
                    <span className="font-medium text-text-primary">
                      {capability.language
                        ? languageLabel(capability.language)
                        : "Language not specified"}
                    </span>
                    <StatusPill
                      tone={capability.execution ? "success" : "neutral"}
                      className="w-fit"
                    >
                      {capability.execution ? "Verified test execution" : "Static review only"}
                    </StatusPill>
                  </div>
                ))}
              </CardContent>
            </Card>
          )}

          <Card>
            <CardHeader>
              <CardTitle>Hands-on practice</CardTitle>
              {profileChallenges.length > 0 && (
                <p className="text-xs text-text-muted">
                  {profileChallenges.length}{" "}
                  {profileChallenges.length === 1 ? "challenge" : "challenges"} with real tests
                </p>
              )}
            </CardHeader>
            <CardContent>
              {profileChallenges.length === 0 ? (
                <p className="text-sm text-text-secondary">
                  No Coding Lab challenges are published for this profile yet.
                </p>
              ) : (
                <details className="group/practice">
                  <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
                    <ChevronRight
                      aria-hidden
                      className="size-4 transition-transform group-open/practice:rotate-90"
                    />
                    Show coding practice for this profile
                  </summary>
                  <ul className="mt-2 flex flex-col gap-2">
                    {profileChallenges.map((challenge) => (
                      <li
                        key={challenge.key}
                        className="flex flex-col gap-1 border-t border-border pt-2 text-sm first:border-t-0 first:pt-0"
                      >
                        <span className="font-medium text-text-primary">{challenge.title}</span>
                        <span className="text-xs text-text-muted">
                          {languageLabel(challenge.language)} · {difficultyLabel(challenge.difficulty)}
                        </span>
                        <Link
                          href={`/coding?challenge=${encodeURIComponent(challenge.key)}#challenge-${challenge.key}`}
                          className="tap-link inline-flex min-h-11 w-fit items-center text-sm font-medium text-primary hover:underline"
                        >
                          Practice: {challenge.title}
                        </Link>
                      </li>
                    ))}
                  </ul>
                </details>
              )}
            </CardContent>
          </Card>
        </aside>
      </div>
    </div>
  );
}
