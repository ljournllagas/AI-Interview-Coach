"use client";

import { useEffect, useState } from "react";

import { apiFetch } from "@/lib/api/client";
import { selfRatedCounts, selfRatedPractice } from "@/lib/progress/weak-spot";

/** Self-rated counts for one competency; renders nothing when either request fails. */
export function HubSelfRated({
  profileKey,
  competencyKey,
}: {
  profileKey: string;
  competencyKey: string;
}) {
  const [counts, setCounts] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    Promise.all([
      apiFetch<unknown>("/api/v1/interview-drill-progress"),
      apiFetch<unknown>("/api/v1/prep-bank-progress"),
    ])
      .then(([drills, prep]) => {
        const practice = selfRatedPractice(profileKey, drills, prep);
        if (cancelled || !practice) return;
        const entry = practice.find((item) => item.competencyKey === competencyKey);
        setCounts(selfRatedCounts(entry?.practised ?? 0, entry?.needsPractice ?? 0));
      })
      .catch(() => {});
    return () => {
      cancelled = true;
    };
  }, [profileKey, competencyKey]);

  if (!counts) return null;

  return (
    <p className="max-w-prose text-sm leading-relaxed text-text-secondary">
      {`Self-rated practice: ${counts}`}
    </p>
  );
}
