"use client";

import { useEffect, useState } from "react";

import { apiFetch } from "@/lib/api/client";
import {
  loadSelfRatedSources,
  selfRatedCounts,
  selfRatedPractice,
} from "@/lib/progress/weak-spot";

/** Self-rated counts for one competency; renders nothing when any request fails. */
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
    loadSelfRatedSources((path) => apiFetch<unknown>(path))
      .then((sources) => {
        const practice = selfRatedPractice(profileKey, sources);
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
