"use client";

import Link from "next/link";
import { useEffect, useState } from "react";

import { DeleteDialog } from "@/components/deletion/delete-dialog";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { apiFetch } from "@/lib/api/client";
import { formatManilaDate } from "@/lib/dates";
import { planHref } from "@/lib/job-interviews/links";
import { isDue, isUpcoming, manilaToday, orderRows } from "@/lib/job-interviews/rows";
import type { JobInterview, JobInterviewPlan } from "@/lib/job-interviews/types";

import { JobInterviewForm, type ProfileOption } from "./job-interview-form";
import { StatusPrompt } from "./status-prompt";

const capitalize = (value: string) => value.charAt(0).toUpperCase() + value.slice(1);

/** The competencies of the current week, or of today in a short plan. */
function currentLine({ plan, today }: JobInterviewPlan): string | null {
  const week = plan.weeks[0];
  const entry = week ?? plan.days.find((day) => day.date === today);
  if (!entry || entry.competencies.length === 0) return null;
  const names = entry.competencies.map((competency) => competency.displayName).join(", ");
  return `${week ? "This week" : "Today"}: ${names}`;
}

type Loaded = {
  rows: JobInterview[];
  today: string;
  current: { id: string; line: string } | null;
};

export function RealInterviewsCard({
  jobDescriptionId,
  profiles,
  defaultProfileKey,
}: {
  /** With a job, the card holds that job's rows only. */
  jobDescriptionId?: string;
  /** The learner's selected Career Profiles. */
  profiles: ProfileOption[];
  defaultProfileKey?: string;
}) {
  const [loaded, setLoaded] = useState<Loaded | null>(null);
  const [failure, setFailure] = useState<string | null>(null);
  const [reloads, setReloads] = useState(0);
  /** "new", the id of the row in edit, or null. */
  const [editing, setEditing] = useState<string | null>(null);

  useEffect(() => {
    let stale = false;

    let failed = "Your interview dates could not be loaded.";

    async function load() {
      const list = await apiFetch<JobInterview[]>("/api/v1/job-interviews");
      const today = manilaToday();
      const rows = orderRows(
        (Array.isArray(list) ? list : []).filter(
          (row) => !jobDescriptionId || row.jobDescriptionId === jobDescriptionId,
        ),
        today,
      );
      if (stale) return;
      setLoaded({ rows, today, current: null });
      failed = "The plan of your next interview could not be loaded.";
      setFailure(null);

      const next = rows[0] && isUpcoming(rows[0], today) ? rows[0] : null;
      const line = next
        ? currentLine(await apiFetch<JobInterviewPlan>(`/api/v1/job-interviews/${next.id}/plan`))
        : null;
      if (stale) return;
      setLoaded({ rows, today, current: next && line ? { id: next.id, line } : null });
    }

    load().catch(() => {
      if (!stale) setFailure(failed);
    });
    return () => {
      stale = true;
    };
  }, [jobDescriptionId, reloads]);

  const reload = () => setReloads((count) => count + 1);
  const saved = () => {
    setEditing(null);
    reload();
  };
  const form = (interview?: JobInterview) => (
    <JobInterviewForm
      interview={interview}
      jobDescriptionId={jobDescriptionId}
      profiles={profiles}
      defaultProfileKey={defaultProfileKey}
      onSaved={saved}
      onCancel={() => setEditing(null)}
    />
  );

  return (
    <Card>
      <CardHeader>
        <CardTitle>Real interviews</CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        {failure && (
          <div className="flex flex-wrap items-center gap-3">
            <p role="alert" className="text-danger">
              {failure}
            </p>
            <Button variant="outline" onClick={reload}>
              Try again
            </Button>
          </div>
        )}
        {loaded?.rows.length === 0 && (
          <p className="text-text-secondary">No interview dates yet.</p>
        )}
        {loaded && loaded.rows.length > 0 && (
          <ul aria-label="Interview dates" className="flex flex-col divide-y divide-border">
            {loaded.rows.map((row) => (
              <li key={row.id} className="flex flex-col gap-3 py-3 first:pt-0 last:pb-0">
                <div className="flex flex-wrap items-center justify-between gap-3">
                  <div className="flex min-w-0 flex-col gap-1">
                    <Link
                      href={planHref(row.id)}
                      className="tap-link font-semibold break-words text-primary underline-offset-4 hover:underline"
                    >
                      {row.label}
                    </Link>
                    <p className="text-text-secondary">
                      {formatManilaDate(row.interviewDate)} · {capitalize(row.roundType)} ·{" "}
                      {capitalize(row.status)}
                    </p>
                  </div>
                  <div className="flex gap-2">
                    <Button variant="outline" onClick={() => setEditing(row.id)}>
                      Edit
                    </Button>
                    <DeleteDialog
                      path={`/api/v1/job-interviews/${row.id}`}
                      title="Delete this interview date?"
                      body="The date, its plan and its record (result, notes, questions and answers) are removed, with every practice drill made from those questions and its feedback. This cannot be undone."
                      onDeleted={reload}
                    />
                  </div>
                </div>
                {loaded.current?.id === row.id && (
                  <p className="break-words text-text-primary">{loaded.current.line}</p>
                )}
                <StatusPrompt interview={row} due={isDue(row, loaded.today)} onSaved={reload} />
                {editing === row.id && form(row)}
              </li>
            ))}
          </ul>
        )}
        {editing === "new" ? (
          form()
        ) : (
          <div>
            <Button variant="outline" onClick={() => setEditing("new")}>
              Add an interview date
            </Button>
          </div>
        )}
      </CardContent>
    </Card>
  );
}
