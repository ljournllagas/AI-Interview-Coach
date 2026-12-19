import Link from "next/link";

import { SaveLearningPlanButton } from "@/components/career-profiles/save-learning-plan-button";
import { LinkButton } from "@/components/ui/button";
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
import type { CodingChallenge } from "@/lib/coding/types";
import { formatManilaDate } from "@/lib/dates";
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

export function formatWeight(weight: number): string {
  const percent = Math.round(weight * 1000) / 10;
  return Number.isInteger(percent) ? `${percent}%` : `${percent.toFixed(1)}%`;
}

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

export function languageLabel(value: string): string {
  if (value === "csharp") return "C#";
  if (value === "python") return "Python";
  return value;
}

export function difficultyLabel(value: string): string {
  if (value === "easy") return "Easy";
  if (value === "medium") return "Medium";
  if (value === "hard") return "Hard";
  return value;
}

function codingEntries(raw: unknown): { language: string; editorMode: string; execution: boolean }[] {
  if (!Array.isArray(raw)) return [];

  return raw.flatMap((entry) => {
    if (!entry || typeof entry !== "object" || Array.isArray(entry)) return [];
    const record = entry as Record<string, unknown>;
    return [
      {
        language: typeof record.language === "string" ? record.language.trim() : "",
        editorMode: typeof record.editorMode === "string" ? record.editorMode.trim() : "",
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

function proficiencyLabel(proficiency: string | null | undefined): string {
  if (!proficiency) return "Not yet assessed";
  return proficiencyLabels[proficiency] ?? "Not yet assessed";
}

function skillRow(
  skill: CompetencySkillView,
  progressBySkillKey: Map<string, SkillProgressView> | null,
) {
  const entry = progressBySkillKey?.get(skill.key) ?? null;

  return (
    <li
      key={skill.key}
      className="flex flex-wrap items-center justify-between gap-2 rounded-field border border-border bg-background/50 px-2.5 py-1.5 text-xs"
    >
      <span className="font-medium text-text-primary">{skill.displayName}</span>
      {progressBySkillKey !== null && (
        <span className="flex flex-wrap items-center gap-x-2.5 gap-y-1 text-text-secondary">
          <span>{entry ? proficiencyLabel(entry.proficiency) : "Not yet assessed"}</span>
          {entry && (
            <>
              <span>Evidence: {entry.evidenceCount}</span>
              {entry.confidence && confidenceLabels[entry.confidence] && (
                <span>Confidence: {confidenceLabels[entry.confidence]}</span>
              )}
              {entry.lastAssessedAt && (
                <span>Last assessed {formatManilaDate(entry.lastAssessedAt)}</span>
              )}
            </>
          )}
        </span>
      )}
    </li>
  );
}

export function CareerProfileExplorer({
  profiles,
  defaultProfileKey,
  selectedProfile,
  detail,
  competencies,
  skillsProgress,
  selectedLevel,
  codingChallenges,
  rubricStudy,
}: {
  profiles: CareerProfileSummary[];
  defaultProfileKey: string | null;
  selectedProfile: CareerProfileSummary;
  detail: CareerProfileDetail;
  competencies: CareerProfileCompetencies;
  skillsProgress: SkillsProgressView | null;
  selectedLevel: LearningLevel;
  codingChallenges: CodingChallenge[];
  rubricStudy: CareerProfileRubricStudy | null;
}) {
  const progressBySkillKey = skillsProgress
    ? new Map(skillsProgress.skills.map((skill) => [skill.skillKey, skill]))
    : null;
  const capabilities = codingEntries(detail.codingCapabilities);
  const groups = groupCompetencies(competencies.competencies);
  const priorities = learningPriorities(competencies.competencies, skillsProgress).slice(0, 3);
  const profileChallenges = codingChallenges.filter(
    (challenge) => challenge.careerProfileKey === selectedProfile.key,
  );
  const isDefault = selectedProfile.key === defaultProfileKey;
  const profileQuery = `profile=${encodeURIComponent(selectedProfile.key)}`;
  const levelQuery = `level=${encodeURIComponent(selectedLevel)}`;

  return (
    <div className="flex flex-col gap-6">
      <section aria-label="Career Profile picker" className="flex flex-col gap-3">
        <h2 className="font-heading text-xl font-semibold tracking-[-0.03em] text-text-primary">
          Choose a Career Profile
        </h2>
        <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-4">
          {profiles.map((profile) => {
            const selected = profile.key === selectedProfile.key;

            return (
              <Link
                key={profile.key}
                href={`/career-profiles?profile=${encodeURIComponent(profile.key)}&level=${encodeURIComponent(selectedLevel)}`}
                aria-current={selected ? "page" : undefined}
                className={cn(
                  "flex flex-col gap-1.5 rounded-tile border p-4 transition-colors focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background",
                  selected
                    ? "border-primary bg-primary-subtle shadow-[inset_0_0_0_1px_var(--color-primary)]"
                    : "border-border bg-surface hover:border-border-strong hover:bg-background",
                )}
              >
                <span className="flex flex-wrap items-center justify-between gap-2">
                  <span className="font-medium text-text-primary">{profile.displayName}</span>
                  {profile.key === defaultProfileKey && <StatusPill tone="primary">Default</StatusPill>}
                </span>
                <span className="text-xs leading-relaxed text-text-secondary">
                  {profile.description}
                </span>
                <span className="text-xs text-text-muted">Version {profile.currentVersion}</span>
              </Link>
            );
          })}
        </div>
      </section>

      <Card>
        <CardHeader>
          <div className="flex flex-wrap items-center gap-2">
            <CardTitle className="text-2xl">{detail.displayName}</CardTitle>
            {isDefault && <StatusPill tone="primary">Default</StatusPill>}
          </div>
          <p className="max-w-3xl text-sm leading-relaxed text-text-secondary">
            {detail.description}
          </p>
          <p className="text-xs text-text-muted">
            Version {detail.currentVersion} · Rubric {detail.rubricVersion} · Published{" "}
            {formatManilaDate(detail.publishedAt)}
          </p>
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          <div className="flex flex-wrap items-center gap-2.5">
            <LinkButton href={`/interviews/new?${profileQuery}&${levelQuery}`}>
              Start interview
            </LinkButton>
            <LinkButton href={`/progress?${profileQuery}`} variant="outline">
              View progress
            </LinkButton>
            <LinkButton href="/settings#developer-profile" variant="ghost">
              Change default
            </LinkButton>
          </div>
          <nav aria-label="Learning level" className="flex flex-col gap-2">
            <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
              Learning level
            </p>
            <div className="flex flex-wrap gap-2">
              {learningLevels.map((level) => {
                const selected = level.value === selectedLevel;

                return (
                  <Link
                    key={level.value}
                    href={`/career-profiles?${profileQuery}&level=${encodeURIComponent(level.value)}`}
                    aria-current={selected ? "page" : undefined}
                    className={cn(
                      "inline-flex min-h-11 items-center rounded-full border px-3.5 text-sm transition-colors focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background",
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
          </nav>
        </CardContent>
      </Card>

      <div className="grid items-start gap-4 xl:grid-cols-[minmax(0,1.6fr)_minmax(18rem,0.9fr)] xl:gap-5">
        <section aria-label="Competencies" className="flex flex-col gap-4">
          <h2 className="font-heading text-xl font-semibold tracking-[-0.03em] text-text-primary">
            Learning Map
          </h2>
          <Card>
            <CardHeader>
              <CardTitle>Suggested learning order</CardTitle>
              <p className="text-xs text-text-muted">
                Highest coverage weight first where linked skills are not yet assessed or still
                developing.
              </p>
            </CardHeader>
            <CardContent>
              {priorities.length === 0 ? (
                <p className="text-sm text-text-secondary">
                  No learning priorities identified from the current skill profile.
                </p>
              ) : (
                <ol className="flex flex-col gap-2">
                  {priorities.map((priority, index) => (
                    <li
                      key={priority.competencyKey}
                      className="flex gap-2.5 border-t border-border pt-2 text-sm first:border-t-0 first:pt-0"
                    >
                      <span className="metric pt-0.5 text-xs font-semibold text-primary">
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
                      <Link
                        href={`/interviews/new?${profileQuery}&${levelQuery}&mode=learning&competency=${encodeURIComponent(priority.competencyKey)}`}
                        aria-label={`Practice ${priority.displayName} with a learning interview`}
                        className="tap-link ml-auto inline-flex min-h-11 shrink-0 items-center self-center text-sm font-medium text-primary hover:underline"
                      >
                        Practice
                      </Link>
                      <Link
                        href={`/study?profile=${encodeURIComponent(detail.key)}&competency=${encodeURIComponent(priority.competencyKey)}`}
                        aria-label={`Open or create study workspace for ${priority.displayName}`}
                        className="tap-link inline-flex min-h-11 shrink-0 items-center self-center text-sm font-medium text-primary hover:underline"
                      >
                        Study
                      </Link>
                    </li>
                  ))}
                </ol>
              )}
              {priorities.length > 0 && (
                <div className="mt-3">
                  <SaveLearningPlanButton careerProfileKey={detail.key} />
                </div>
              )}
            </CardContent>
          </Card>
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
              <section key={group.category} className="flex flex-col gap-2.5">
                <div className="flex flex-wrap items-baseline justify-between gap-2">
                  <h3 className="font-heading text-lg font-semibold tracking-[-0.02em] text-text-primary">
                    {group.category}
                  </h3>
                  <span className="metric text-xs font-semibold text-primary">
                    {formatWeight(group.weight)} coverage
                  </span>
                </div>
                <div className="grid gap-3">
                  {group.competencies.map((competency) => {
                    const expectation = competency.levelExpectations?.[selectedLevel]?.trim();

                    return (
                      <Card key={competency.key}>
                        <CardHeader>
                          <div className="flex flex-wrap items-start justify-between gap-2">
                            <h4 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                              {competency.displayName}
                            </h4>
                            <StatusPill tone="neutral">
                              {formatWeight(competency.coverageWeight)}
                            </StatusPill>
                          </div>
                          <p className="text-sm leading-relaxed text-text-secondary">
                            {competency.description}
                          </p>
                          <Link
                            href={`/interviews/new?${profileQuery}&${levelQuery}&mode=learning&competency=${encodeURIComponent(competency.key)}`}
                            aria-label={`Practice ${competency.displayName} with a learning interview`}
                            className="tap-link inline-flex min-h-11 w-fit items-center text-sm font-medium text-primary hover:underline"
                          >
                            Practice
                          </Link>
                          <Link
                            href={`/study?profile=${encodeURIComponent(detail.key)}&competency=${encodeURIComponent(competency.key)}`}
                            aria-label={`Open or create study workspace for ${competency.displayName}`}
                            className="tap-link inline-flex min-h-11 w-fit items-center text-sm font-medium text-primary hover:underline"
                          >
                            Study
                          </Link>
                        </CardHeader>
                        <CardContent className="flex flex-col gap-3">
                          <div className="flex flex-col gap-1">
                            <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
                              At {learningLevels.find((level) => level.value === selectedLevel)?.label}
                            </p>
                            <p className="text-sm leading-relaxed text-text-primary">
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
                          <details className="text-xs text-text-secondary">
                            <summary className="min-h-11 cursor-pointer py-1 text-sm font-medium text-primary">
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
                    <span className="flex flex-wrap items-center gap-2">
                      {capability.language && (
                        <span className="font-medium text-text-primary">{capability.language}</span>
                      )}
                      {capability.editorMode && (
                        <span className="text-text-secondary">{capability.editorMode}</span>
                      )}
                    </span>
                    <StatusPill tone={capability.execution ? "success" : "neutral"}>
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
            </CardHeader>
            <CardContent>
              {profileChallenges.length === 0 ? (
                <p className="text-sm text-text-secondary">
                  No Coding Lab challenges are published for this profile yet.
                </p>
              ) : (
                <ul className="flex flex-col gap-2">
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
              )}
            </CardContent>
          </Card>
        </aside>
      </div>
    </div>
  );
}
