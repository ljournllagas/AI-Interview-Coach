"use client";

import { useEffect, useState } from "react";

import { apiFetch } from "@/lib/api/client";

import type { CertificateListView, CodingTrackView } from "./types";

export type TrackLoad =
  | { status: "loading" | "failed"; track: CodingTrackView | null } // track = last known one of this profile
  | { status: "ready"; track: CodingTrackView | null }
  | { status: "off"; track: null };

/** The certificate state of one Career Profile. `reload` rises after a run or an opened solution. */
export function useCertificateTrack(profileKey: string | null, reload: number): TrackLoad {
  const [answer, setAnswer] = useState<{
    profileKey: string;
    reload: number;
    failed: boolean;
    track: CodingTrackView | null;
  } | null>(null);
  const [off, setOff] = useState(false);

  useEffect(() => {
    if (off || profileKey === null) return;
    let current = true;
    apiFetch<CertificateListView>(
      `/api/v1/certificates?careerProfileKey=${encodeURIComponent(profileKey)}`,
      { signal: AbortSignal.timeout(10_000) },
    )
      .then((view) => {
        if (!current) return;
        if (!view.enabled) setOff(true);
        else setAnswer({ profileKey, reload, failed: false, track: view.track });
      })
      // Also catches an answer with no readable body.
      .catch(() => {
        if (!current) return;
        setAnswer((previous) => ({
          profileKey,
          reload,
          failed: true,
          track: previous?.profileKey === profileKey ? previous.track : null,
        }));
      });
    return () => {
      current = false;
    };
  }, [profileKey, reload, off]);

  if (off) return { status: "off", track: null };
  const known = answer?.profileKey === profileKey ? answer : null;
  if (!known || known.reload !== reload) return { status: "loading", track: known?.track ?? null };
  return { status: known.failed ? "failed" : "ready", track: known.track };
}
