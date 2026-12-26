"use client";

import { useId, useState, type FormEvent, type ReactNode } from "react";

import { Button } from "@/components/ui/button";
import { manilaToday } from "@/lib/job-interviews/rows";
import { saveFailure, saveJobInterview } from "@/lib/job-interviews/save";
import type { JobInterview } from "@/lib/job-interviews/types";

export type ProfileOption = { key: string; displayName: string };

const roundTypes = [
  ["screening", "Screening"],
  ["technical", "Technical"],
  ["design", "Design"],
  ["behavioral", "Behavioral"],
  ["final", "Final"],
  ["other", "Other"],
];

const targetLevels = [
  ["junior", "Junior"],
  ["mid", "Mid-level"],
  ["senior", "Senior"],
  ["architect", "Architect"],
];

export function JobInterviewForm({
  interview,
  jobDescriptionId,
  profiles,
  defaultProfileKey,
  defaultTargetLevel,
  onSaved,
  onCancel,
}: {
  /** The row to edit; without one the form adds a row. */
  interview?: JobInterview;
  jobDescriptionId?: string;
  profiles: ProfileOption[];
  defaultProfileKey?: string;
  defaultTargetLevel?: JobInterview["targetLevel"];
  onSaved: () => void;
  onCancel: () => void;
}) {
  const id = useId();
  // An edit keeps the row's own profile, also when it is no longer selected.
  const options =
    interview && !profiles.some((profile) => profile.key === interview.careerProfileKey)
      ? [...profiles, { key: interview.careerProfileKey, displayName: interview.careerProfileName }]
      : profiles;
  const [values, setValues] = useState(() => ({
    label: interview?.label ?? "",
    roundType: interview?.roundType ?? "",
    interviewDate: interview?.interviewDate ?? "",
    hoursPerWeek: String(interview?.hoursPerWeek ?? 5),
    targetLevel: interview?.targetLevel ?? defaultTargetLevel ?? "mid",
    careerProfileKey:
      interview?.careerProfileKey ??
      options.find((profile) => profile.key === defaultProfileKey)?.key ??
      options[0]?.key ??
      "",
  }));
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await saveJobInterview(interview?.id ?? null, {
        ...(interview ? {} : { jobDescriptionId: jobDescriptionId ?? null }),
        ...values,
        hoursPerWeek: Number(values.hoursPerWeek),
      });
      onSaved();
    } catch (caught) {
      setError(saveFailure(caught));
      setBusy(false);
    }
  }

  const field = (
    name: keyof typeof values,
    label: string,
    control: (props: {
      id: string;
      value: string;
      required: true;
      className: string;
      onChange: (event: { target: { value: string } }) => void;
    }) => ReactNode,
  ) => (
    <div className="flex min-w-0 flex-col gap-1">
      <label htmlFor={`${id}-${name}`} className="text-sm font-medium text-text-primary">
        {label}
      </label>
      {control({
        id: `${id}-${name}`,
        value: values[name],
        required: true,
        className: "field-input",
        onChange: (event) => setValues((current) => ({ ...current, [name]: event.target.value })),
      })}
    </div>
  );

  return (
    <form onSubmit={(event) => void submit(event)} className="grid gap-3 sm:grid-cols-2">
      {field("label", "Label", (props) => (
        <input {...props} type="text" maxLength={80} />
      ))}
      {field("roundType", "Round type", (props) => (
        <select {...props}>
          <option value="">Choose a round type</option>
          {roundTypes.map(([value, text]) => (
            <option key={value} value={value}>
              {text}
            </option>
          ))}
        </select>
      ))}
      {field("interviewDate", "Interview date", (props) => (
        <input {...props} type="date" min={interview ? undefined : manilaToday()} />
      ))}
      {field("hoursPerWeek", "Hours each week", (props) => (
        <input {...props} type="number" min={1} max={40} />
      ))}
      {field("targetLevel", "Target level", (props) => (
        <select {...props}>
          {targetLevels.map(([value, text]) => (
            <option key={value} value={value}>
              {text}
            </option>
          ))}
        </select>
      ))}
      {field("careerProfileKey", "Career Profile", (props) => (
        <select {...props}>
          {options.map((profile) => (
            <option key={profile.key} value={profile.key}>
              {profile.displayName}
            </option>
          ))}
        </select>
      ))}
      {error && (
        <p role="alert" className="text-sm text-danger sm:col-span-2">
          {error}
        </p>
      )}
      <div className="flex flex-wrap gap-2 sm:col-span-2">
        <Button type="submit" disabled={busy}>
          Save
        </Button>
        <Button type="button" variant="outline" onClick={onCancel}>
          Cancel
        </Button>
      </div>
    </form>
  );
}
