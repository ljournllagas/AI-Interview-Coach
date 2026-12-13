"use client";

import { SkillListEditor, StringListEditor } from "@/components/documents/list-editors";
import { Button } from "@/components/ui/button";
import type { CatalogueSkill, ResumeAnalysis, ResumeRole } from "@/lib/documents/types";

const fieldClass = "field-input";

const seniorities = ["junior", "mid", "senior", "architect", "unknown"] as const;

const MAX_ROLES = 20;
const MAX_HIGHLIGHTS = 5;

function Field({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <label className="flex flex-col gap-1">
      <span className="text-sm font-medium text-text-primary">{label}</span>
      {children}
    </label>
  );
}

/** Every R13 resume field, edited as one object. */
export function ResumeAnalysisForm({
  analysis,
  catalogue,
  onChange,
}: {
  analysis: ResumeAnalysis;
  catalogue: CatalogueSkill[];
  onChange: (next: ResumeAnalysis) => void;
}) {
  const updateRole = (index: number, next: ResumeRole) =>
    onChange({
      ...analysis,
      roles: analysis.roles.map((current, position) => (position === index ? next : current)),
    });

  return (
    <div className="flex flex-col gap-4">
      <Field label="Summary">
        <textarea
          aria-label="Summary"
          value={analysis.summary}
          maxLength={500}
          rows={4}
          onChange={(event) => onChange({ ...analysis, summary: event.target.value })}
          className="field-textarea"
        />
      </Field>

      <Field label="Seniority signal">
        <select
          aria-label="Seniority signal"
          value={analysis.senioritySignal}
          onChange={(event) => onChange({ ...analysis, senioritySignal: event.target.value })}
          className={fieldClass}
        >
          {seniorities.map((seniority) => (
            <option key={seniority} value={seniority}>
              {seniority}
            </option>
          ))}
        </select>
      </Field>

      <Field label="Years of experience">
        <input
          aria-label="Years of experience"
          type="number"
          min={0}
          max={60}
          value={analysis.yearsOfExperience ?? ""}
          onChange={(event) =>
            onChange({
              ...analysis,
              yearsOfExperience: event.target.value === "" ? null : Number(event.target.value),
            })
          }
          className={fieldClass}
        />
      </Field>

      <div className="flex flex-col gap-2">
        <span className="text-sm font-medium text-text-primary">Skills</span>
        <SkillListEditor
          label="Skill"
          skills={analysis.skills}
          catalogue={catalogue}
          onChange={(skills) => onChange({ ...analysis, skills })}
        />
      </div>

      <div className="flex flex-col gap-3">
        <span className="text-sm font-medium text-text-primary">Roles</span>
        {analysis.roles.map((role, index) => (
          <div key={index} className="flex flex-col gap-2 rounded-[var(--radius-card)] border border-border p-3">
            <div className="flex items-center justify-between gap-2">
              <p className="text-sm font-semibold text-text-primary">Role {index + 1}</p>
              <Button
                type="button"
                variant="ghost"
                className="text-danger hover:bg-danger/10"
                aria-label={`Remove role ${index + 1}`}
                onClick={() =>
                  onChange({
                    ...analysis,
                    roles: analysis.roles.filter((_, position) => position !== index),
                  })
                }
              >
                Remove role
              </Button>
            </div>
            <Field label="Title">
              <input
                aria-label={`Role ${index + 1} title`}
                value={role.title}
                maxLength={500}
                onChange={(event) => updateRole(index, { ...role, title: event.target.value })}
                className={fieldClass}
              />
            </Field>
            <Field label="Company">
              <input
                aria-label={`Role ${index + 1} company`}
                value={role.company}
                maxLength={500}
                onChange={(event) => updateRole(index, { ...role, company: event.target.value })}
                className={fieldClass}
              />
            </Field>
            <Field label="Start date">
              <input
                aria-label={`Role ${index + 1} start date`}
                value={role.startDate ?? ""}
                maxLength={7}
                placeholder="YYYY-MM"
                onChange={(event) =>
                  updateRole(index, { ...role, startDate: event.target.value || null })
                }
                className={fieldClass}
              />
            </Field>
            <Field label="End date">
              <input
                aria-label={`Role ${index + 1} end date`}
                value={role.endDate ?? ""}
                maxLength={7}
                placeholder="YYYY-MM"
                onChange={(event) =>
                  updateRole(index, { ...role, endDate: event.target.value || null })
                }
                className={fieldClass}
              />
            </Field>

            <div className="flex flex-col gap-2">
              <span className="text-sm font-medium text-text-primary">Highlights</span>
              <StringListEditor
                label="Highlight"
                items={role.highlights}
                max={MAX_HIGHLIGHTS}
                onChange={(highlights) => updateRole(index, { ...role, highlights })}
              />
            </div>

          </div>
        ))}
        {analysis.roles.length < MAX_ROLES && (
          <div>
            <Button
              type="button"
              variant="outline"
              onClick={() =>
                onChange({
                  ...analysis,
                  roles: [
                    ...analysis.roles,
                    { title: "", company: "", startDate: null, endDate: null, highlights: [] },
                  ],
                })
              }
            >
              Add role
            </Button>
          </div>
        )}
      </div>
    </div>
  );
}
