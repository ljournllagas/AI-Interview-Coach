"use client";

import { SkillListEditor, StringListEditor } from "@/components/documents/list-editors";
import { normalizeJobDescriptionAnalysis } from "@/lib/documents/normalize-job-description-analysis";
import type { CatalogueSkill, JobDescriptionAnalysis } from "@/lib/documents/types";

const fieldClass = "field-input";

const seniorities = ["junior", "mid", "senior", "architect", "unknown"] as const;

function Field({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <label className="flex flex-col gap-1">
      <span className="text-sm font-medium text-text-primary">{label}</span>
      {children}
    </label>
  );
}

/** Every R13 job-description field, edited as one object. */
export function JobDescriptionAnalysisForm({
  analysis,
  catalogue,
  onChange,
  fallbackTitle,
  fallbackCompany,
}: {
  analysis: JobDescriptionAnalysis;
  catalogue: CatalogueSkill[];
  onChange: (next: JobDescriptionAnalysis) => void;
  fallbackTitle?: string | null;
  fallbackCompany?: string | null;
}) {
  const current = normalizeJobDescriptionAnalysis(analysis, {
    title: fallbackTitle,
    company: fallbackCompany,
  });

  return (
    <div className="flex flex-col gap-4">
      <Field label="Title">
        <input
          aria-label="Title"
          value={current.title}
          maxLength={200}
          onChange={(event) => onChange({ ...current, title: event.target.value })}
          className={fieldClass}
        />
      </Field>

      <Field label="Company">
        <input
          aria-label="Company"
          value={current.company ?? ""}
          maxLength={200}
          onChange={(event) =>
            onChange({
              ...current,
              company: event.target.value.trim() === "" ? null : event.target.value,
            })
          }
          className={fieldClass}
        />
      </Field>

      <Field label="Summary">
        <textarea
          aria-label="Summary"
          value={current.summary}
          maxLength={500}
          rows={4}
          onChange={(event) => onChange({ ...current, summary: event.target.value })}
          className="field-textarea"
        />
      </Field>

      <Field label="Seniority">
        <select
          aria-label="Seniority"
          value={current.seniority}
          onChange={(event) => onChange({ ...current, seniority: event.target.value })}
          className={fieldClass}
        >
          {seniorities.map((seniority) => (
            <option key={seniority} value={seniority}>
              {seniority}
            </option>
          ))}
        </select>
      </Field>

      <div className="flex flex-col gap-2">
        <span className="text-sm font-medium text-text-primary">Required skills</span>
        <SkillListEditor
          label="Required skill"
          skills={current.requiredSkills}
          catalogue={catalogue}
          onChange={(requiredSkills) => onChange({ ...current, requiredSkills })}
        />
      </div>

      <div className="flex flex-col gap-2">
        <span className="text-sm font-medium text-text-primary">Nice-to-have skills</span>
        <SkillListEditor
          label="Nice-to-have skill"
          skills={current.niceToHaveSkills}
          catalogue={catalogue}
          onChange={(niceToHaveSkills) => onChange({ ...current, niceToHaveSkills })}
        />
      </div>

      <div className="flex flex-col gap-2">
        <span className="text-sm font-medium text-text-primary">Responsibilities</span>
        <StringListEditor
          label="Responsibility"
          items={current.responsibilities}
          onChange={(responsibilities) => onChange({ ...current, responsibilities })}
        />
      </div>
    </div>
  );
}
