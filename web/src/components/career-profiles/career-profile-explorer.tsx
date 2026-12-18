import Link from "next/link";

import { LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { StatusPill } from "@/components/ui/status-pill";
import {
  learningLevels,
  type CareerProfileCompetencies,
  type CareerProfileDetail,
  type CareerProfileSummary,
  type CompetencySkillView,
  type CompetencyView,
  type LearningLevel,
} from "@/lib/career-profiles/types";
import { formatManilaDate } from "@/lib/dates";
import type { SkillsProgressView } from "@/lib/progress/types";
import { cn } from "@/lib/utils";

const proficiencyLabels: Record<string, string> = {
  beginner: "Beginner",
  basic: "Basic",
  intermediate: "Intermediate",
  advanced: "Advanced",
  expert: "Expert",
};

export function formatWeight(weight: number): string {
  const percent = Math.round(weight * 1000) / 10;
  return Number.isInteger(percent) ? `${percent}%` : `${percent.toFixed(1)}%`;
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
  progressBySkillKey: Map<string, string | null> | null,
) {
  return (
    <li
      key={skill.key}
      className="flex flex-wrap items-center justify-between gap-2 rounded-field border border-border bg-background/50 px-2.5 py-1.5 text-xs"
    >
      <span className="font-medium text-text-primary">{skill.displayName}</span>
      {progressBySkillKey !== null && (
        <span className="text-text-secondary">
          {proficiencyLabel(progressBySkillKey.get(skill.key))}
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
}: {
  profiles: CareerProfileSummary[];
  defaultProfileKey: string | null;
  selectedProfile: CareerProfileSummary;
  detail: CareerProfileDetail;
  competencies: CareerProfileCompetencies;
  skillsProgress: SkillsProgressView | null;
  selectedLevel: LearningLevel;
}) {
  const progressBySkillKey = skillsProgress
    ? new Map<string, string | null>(
        skillsProgress.skills.map((skill) => [skill.skillKey, skill.proficiency]),
      )
    : null;
  const capabilities = codingEntries(detail.codingCapabilities);
  const groups = groupCompetencies(competencies.competencies);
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
                  {competencies.rubricDimensions.map((dimension) => (
                    <li
                      key={dimension.key}
                      className="flex items-center justify-between gap-3 border-t border-border pt-2 text-sm first:border-t-0 first:pt-0"
                    >
                      <span className="text-text-secondary">{dimension.displayName}</span>
                      <span className="metric font-semibold text-text-primary tabular-nums">
                        {formatWeight(dimension.weight)}
                      </span>
                    </li>
                  ))}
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
        </aside>
      </div>
    </div>
  );
}
