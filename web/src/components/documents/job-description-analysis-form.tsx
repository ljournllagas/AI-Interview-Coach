"use client";

import { SkillListEditor, StringListEditor } from "@/components/documents/list-editors";
import type { CatalogueSkill, JobDescriptionAnalysis } from "@/lib/documents/types";

const fieldClass =
  "rounded-control border border-border bg-background px-2 py-1 text-sm text-text-primary";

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
}: {
  analysis: JobDescriptionAnalysis;
  catalogue: CatalogueSkill[];
  onChange: (next: JobDescriptionAnalysis) => void;
}) {
  return (
    <div className="flex flex-col gap-4">
      <Field label="Title">
        <input
          aria-label="Title"
          value={analysis.title}
          maxLength={200}
          onChange={(event) => onChange({ ...analysis, title: event.target.value })}
          className={fieldClass}
        />
      </Field>

      <Field label="Company">
        <input
          aria-label="Company"
          value={analysis.company ?? ""}
          maxLength={200}
          onChange={(event) =>
            onChange({ ...analysis, company: event.target.value.trim() === "" ? null : event.target.value })
          }
          className={fieldClass}
        />
      </Field>

      <Field label="Summary">
        <textarea
          aria-label="Summary"
          value={analysis.summary}
          maxLength={500}
          rows={4}
          onChange={(event) => onChange({ ...analysis, summary: event.target.value })}
          className={fieldClass}
        />
      </Field>

      <Field label="Seniority">
        <select
          aria-label="Seniority"
          value={analysis.seniority}
          onChange={(event) => onChange({ ...analysis, seniority: event.target.value })}
          className={`h-10 ${fieldClass}`}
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
          skills={analysis.requiredSkills}
          catalogue={catalogue}
          onChange={(requiredSkills) => onChange({ ...analysis, requiredSkills })}
        />
      </div>

      <div className="flex flex-col gap-2">
        <span className="text-sm font-medium text-text-primary">Nice-to-have skills</span>
        <SkillListEditor
          label="Nice-to-have skill"
          skills={analysis.niceToHaveSkills}
          catalogue={catalogue}
          onChange={(niceToHaveSkills) => onChange({ ...analysis, niceToHaveSkills })}
        />
      </div>

      <div className="flex flex-col gap-2">
        <span className="text-sm font-medium text-text-primary">Responsibilities</span>
        <StringListEditor
          label="Responsibility"
          items={analysis.responsibilities}
          onChange={(responsibilities) => onChange({ ...analysis, responsibilities })}
        />
      </div>
    </div>
  );
}
