"use client";

import { CheckCircle2, ChevronDown } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useId, useState, type FormEvent } from "react";

import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { apiFetch } from "@/lib/api/client";
import { ApiError, userMessage } from "@/lib/api/errors";
import { formatManilaDate } from "@/lib/dates";
import type { SkillProgressView } from "@/lib/progress/types";

const proficiencyOptions = ["beginner", "basic", "intermediate", "advanced", "expert"] as const;

const proficiencyLabels: Record<string, string> = {
  beginner: "Beginner",
  basic: "Basic",
  intermediate: "Intermediate",
  advanced: "Advanced",
  expert: "Expert",
};

const sourceLabels: Record<string, string> = {
  ai: "AI",
  manual: "Manual",
};

const confidenceLabels: Record<string, string> = {
  low: "Low",
  medium: "Medium",
  high: "High",
};

function labelFor(labels: Record<string, string>, value: string | null): string {
  if (!value) return "—";

  return labels[value] ?? value;
}

function ManualLevelForm({
  skill,
  careerProfileKey,
}: {
  skill: SkillProgressView;
  careerProfileKey: string;
}) {
  const router = useRouter();
  const id = useId();
  const selectId = `${id}-proficiency`;
  const explanationId = `${id}-explanation`;
  const [proficiency, setProficiency] = useState("");
  const [explanation, setExplanation] = useState("");
  const [busy, setBusy] = useState(false);
  const [saved, setSaved] = useState(false);
  const [errors, setErrors] = useState<{
    proficiency?: string;
    explanation?: string;
    general?: string;
  }>({});

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setSaved(false);

    const nextErrors: { proficiency?: string; explanation?: string } = {};
    if (!proficiencyOptions.includes(proficiency as (typeof proficiencyOptions)[number])) {
      nextErrors.proficiency = "Choose a proficiency level.";
    }
    const trimmed = explanation.trim();
    if (trimmed.length < 1 || trimmed.length > 500) {
      nextErrors.explanation = "Explain this change in 1 to 500 characters.";
    }
    if (nextErrors.proficiency || nextErrors.explanation) {
      setErrors(nextErrors);
      return;
    }

    setBusy(true);
    setErrors({});
    try {
      await apiFetch<SkillProgressView>(
        `/api/v1/progress/skills/${skill.id}/manual-level`,
        {
          method: "PUT",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({
            careerProfileKey,
            proficiency,
            explanation: trimmed,
          }),
        },
      );
      setProficiency("");
      setExplanation("");
      setSaved(true);
      router.refresh();
    } catch (caught) {
      const fieldErrors = caught instanceof ApiError ? caught.fieldErrors : undefined;
      if (fieldErrors) {
        const proficiencyError = fieldErrors.proficiency?.[0];
        const explanationError = fieldErrors.explanation?.[0];
        setErrors({
          proficiency: proficiencyError,
          explanation: explanationError,
          general:
            fieldErrors.careerProfileKey?.[0] ??
            (!proficiencyError && !explanationError
              ? userMessage(caught, "Couldn't save the proficiency level. Try again.")
              : undefined),
        });
      } else {
        setErrors({
          general: userMessage(caught, "Couldn't save the proficiency level. Try again."),
        });
      }
    } finally {
      setBusy(false);
    }
  };

  return (
    <form
      noValidate
      aria-label={`Manual proficiency for ${skill.displayName}`}
      className="mt-2 flex flex-col gap-2 rounded-[var(--radius-control)] border border-border-control p-3"
      onSubmit={(event) => void submit(event)}
    >
      <p className="text-xs font-medium tracking-[0.12em] text-text-muted uppercase">
        Manual proficiency
      </p>
      <div className="flex flex-col gap-1">
        <label htmlFor={selectId} className="text-xs font-medium text-text-primary">
          Proficiency
        </label>
        <select
          id={selectId}
          required
          aria-required="true"
          aria-invalid={errors.proficiency ? true : undefined}
          value={proficiency}
          disabled={busy}
          onChange={(event) => setProficiency(event.target.value)}
          className="field-input"
        >
          <option value="">Choose a proficiency level</option>
          {proficiencyOptions.map((option) => (
            <option key={option} value={option}>
              {proficiencyLabels[option]}
            </option>
          ))}
        </select>
        {errors.proficiency && (
          <p role="alert" className="text-xs text-danger">
            {errors.proficiency}
          </p>
        )}
      </div>
      <div className="flex flex-col gap-1">
        <label htmlFor={explanationId} className="text-xs font-medium text-text-primary">
          Explanation
        </label>
        <textarea
          id={explanationId}
          rows={2}
          required
          aria-required="true"
          aria-invalid={errors.explanation ? true : undefined}
          maxLength={500}
          value={explanation}
          disabled={busy}
          onChange={(event) => setExplanation(event.target.value)}
          className="field-textarea min-h-16"
        />
        {errors.explanation && (
          <p role="alert" className="text-xs text-danger">
            {errors.explanation}
          </p>
        )}
      </div>
      {errors.general && (
        <p role="alert" className="text-xs text-danger">
          {errors.general}
        </p>
      )}
      <div className="flex flex-wrap items-center gap-2">
        <Button type="submit" variant="outline" size="sm" disabled={busy}>
          {busy ? "Saving…" : "Save proficiency"}
        </Button>
        {saved && (
          <p role="status" className="flex items-center gap-1.5 text-xs text-success">
            <CheckCircle2 aria-hidden className="size-4" />
            Saved
          </p>
        )}
      </div>
    </form>
  );
}

export function SkillCatalogue({
  careerProfileKey,
  skills,
}: {
  careerProfileKey: string;
  skills: SkillProgressView[];
}) {
  return (
    <Card>
      <details className="group">
        <summary className="flex min-h-11 cursor-pointer list-none items-start justify-between gap-3 rounded-[var(--radius-control)] px-(--card-spacing) outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]">
          <span className="flex flex-col gap-1">
            <span className="font-heading text-base leading-snug font-semibold text-text-primary">
              Skill catalogue
            </span>
            <span className="text-xs text-text-muted">
              {skills.length === 0
                ? "The skill catalogue for this profile is not available right now."
                : `${skills.length} ${skills.length === 1 ? "skill" : "skills"} in this Career Profile. Open to see proficiency, history and manual adjustments.`}
            </span>
          </span>
          <ChevronDown
            aria-hidden
            className="mt-0.5 size-4 shrink-0 text-text-muted transition-transform group-open:rotate-180"
          />
        </summary>
        <CardContent className="pt-4">
          {skills.length === 0 ? (
            <p className="text-sm text-text-secondary">No skills are mapped to this profile yet.</p>
          ) : (
            <ul className="flex flex-col">
              {skills.map((skill) => (
                <li
                  key={skill.id}
                  className="flex flex-col gap-1 border-t border-border py-3 first:border-t-0 first:pt-0"
                >
                  <div className="flex flex-wrap items-start justify-between gap-x-3 gap-y-1">
                    <div className="flex min-w-0 flex-col">
                      <h3 className="text-sm font-medium text-text-primary">
                        {skill.displayName}
                      </h3>
                      <span className="text-xs text-text-muted">{skill.category}</span>
                    </div>
                    <span className="rounded-[var(--radius-pill)] bg-primary-subtle px-2 py-0.5 text-xs font-medium text-primary">
                      {skill.proficiency
                        ? labelFor(proficiencyLabels, skill.proficiency)
                        : "Not yet assessed"}
                    </span>
                  </div>
                  <p className="text-xs text-text-secondary">
                    Source: {labelFor(sourceLabels, skill.source)} · Confidence:{" "}
                    {labelFor(confidenceLabels, skill.confidence)}
                  </p>
                  <p className="text-xs text-text-muted">
                    Evidence: {skill.evidenceCount} · Qualifying: {skill.qualifyingCount}
                  </p>
                  <p className="text-xs text-text-muted">
                    Last assessed:{" "}
                    {skill.lastAssessedAt ? formatManilaDate(skill.lastAssessedAt) : "Never"}
                  </p>
                  {skill.manualExplanation && (
                    <p className="text-xs text-text-secondary">
                      Manual explanation: {skill.manualExplanation}
                    </p>
                  )}
                  <details className="mt-1">
                    <summary className="flex min-h-11 cursor-pointer items-center text-xs font-medium text-primary">
                      History ({skill.history.length})
                    </summary>
                    {skill.history.length === 0 ? (
                      <p className="pb-1 text-xs text-text-secondary">No assessments yet.</p>
                    ) : (
                      <ul className="flex flex-col gap-2 pb-1">
                        {skill.history.map((entry) => (
                          <li
                            key={entry.id}
                            className="flex flex-col gap-0.5 border-l-2 border-border-strong pl-2 text-xs text-text-secondary"
                          >
                            <span>
                              {formatManilaDate(entry.assessedAt)} ·{" "}
                              {labelFor(sourceLabels, entry.source)} ·{" "}
                              {labelFor(proficiencyLabels, entry.proficiency)} · Confidence:{" "}
                              {labelFor(confidenceLabels, entry.confidence)}
                            </span>
                            {(entry.evidence ?? entry.explanation) && (
                              <span className="text-text-primary">
                                {entry.evidence ?? entry.explanation}
                              </span>
                            )}
                            {entry.interviewId && (
                              <Link
                                href={`/interviews/${entry.interviewId}`}
                                className="tap-link inline-flex min-h-11 items-center font-medium text-primary hover:underline"
                              >
                                View interview
                              </Link>
                            )}
                          </li>
                        ))}
                      </ul>
                    )}
                  </details>
                  <ManualLevelForm skill={skill} careerProfileKey={careerProfileKey} />
                </li>
              ))}
            </ul>
          )}
        </CardContent>
      </details>
    </Card>
  );
}
