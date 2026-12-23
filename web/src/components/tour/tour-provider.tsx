"use client";

import { usePathname } from "next/navigation";
import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ComponentType,
} from "react";

import { apiFetch } from "@/lib/api/client";
import { openInterviewStatuses, type InterviewHistoryItem } from "@/lib/interviews/types";
import type { OpenInterview } from "@/lib/tour/stops";

import type { TourOutcome } from "./tour-player";

export const tourError = "Couldn't start the tour. Reload the page and try again.";

type PlayerProps = {
  openInterview: Promise<OpenInterview>;
  onEnd: (outcome: TourOutcome) => void;
};
type StartResult = "started" | "failed" | "cancelled";

const TourContext = createContext<{ startTour: (signal: AbortSignal) => Promise<StartResult> }>({
  startTour: async () => "cancelled",
});

// Outlives a new mount of the layout, so a tour never restarts by itself in this tab.
let endedInThisTab = false;

// Loaded only when a tour starts.
const loadPlayer = () => import("./tour-player").then((module) => module.default);

/** Never rejects. The list in the layout can be out of date, so this asks again. */
function requestOpenInterview(): Promise<OpenInterview> {
  return apiFetch<InterviewHistoryItem[]>("/api/v1/interviews")
    .then((interviews) =>
      interviews.some((interview) => openInterviewStatuses.includes(interview.status))
        ? ("open" as const)
        : ("none" as const),
    )
    .catch(() => "unknown" as const);
}

export function TourProvider({
  autoStart,
  children,
}: {
  autoStart: boolean;
  children: React.ReactNode;
}) {
  const pathname = usePathname();
  const [tour, setTour] = useState<{
    Player: ComponentType<PlayerProps>;
    openInterview: Promise<OpenInterview>;
  } | null>(null);
  const running = tour !== null;

  useEffect(() => {
    if (!autoStart || running || endedInThisTab || pathname !== "/") return;

    let cancelled = false;
    const start = async () => {
      const openInterview = await requestOpenInterview();
      if (cancelled || openInterview !== "none") return;
      const Player = await loadPlayer();
      if (!cancelled) setTour({ Player, openInterview: Promise.resolve(openInterview) });
    };
    // Nobody asked for this tour, so a failed load stays silent.
    start().catch(() => {});

    return () => {
      cancelled = true;
    };
  }, [autoStart, running, pathname]);

  const startTour = useCallback(async (signal: AbortSignal): Promise<StartResult> => {
    const openInterview = requestOpenInterview();
    try {
      const Player = await loadPlayer();
      if (signal.aborted) return "cancelled";
      setTour({ Player, openInterview });
      return "started";
    } catch {
      return signal.aborted ? "cancelled" : "failed";
    }
  }, []);

  const onEnd = useCallback((outcome: TourOutcome) => {
    endedInThisTab = true;
    setTour(null);
    if (outcome === "aborted") return;

    apiFetch("/api/v1/settings", {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ tourSeen: true }),
    }).catch(() => {});
  }, []);

  const value = useMemo(() => ({ startTour }), [startTour]);

  return (
    <TourContext.Provider value={value}>
      {children}
      {tour && <tour.Player openInterview={tour.openInterview} onEnd={onEnd} />}
    </TourContext.Provider>
  );
}

export function useTour() {
  return useContext(TourContext);
}
