"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";

import { cheerText, levelLabels } from "@/lib/leaderboards/format";
import type { LeaderboardBoard, LeaderboardRow } from "@/lib/leaderboards/types";
import { cn } from "@/lib/utils";

import { PlayerCard } from "./player-card";

function emptyText({ level, window, profileKey }: LeaderboardBoard): string {
  const when = window === "all" ? "yet" : "this week";
  if (level !== "all") {
    const label = levelLabels[level as keyof typeof levelLabels] ?? level;
    return `No one has earned Signal Points at this level ${when}. Finish ${level === "architect" ? "an" : "a"} ${label} Interview to be the first.`;
  }

  // R9: nothing but an Interview earns on Engineering Manager.
  const how =
    profileKey === "engineering-manager"
      ? "Finish an Interview"
      : "Pass a Coding Lab challenge or finish an Interview";
  return `No one has earned Signal Points on this profile ${when}. ${how} to be the first.`;
}

const settingsLink = (
  <Link href="/settings#leaderboards" className="font-medium text-primary underline underline-offset-4">
    Open leaderboard settings
  </Link>
);

export function BoardTable({ board, following = false }: { board: LeaderboardBoard; following?: boolean }) {
  const [openMember, setOpenMember] = useState<string | null>(null);
  const router = useRouter();
  const viewer = board.viewer;
  // The viewer's row is always shown, below the listed rows when it is not one of them.
  const rows =
    viewer && !board.rows.some((row) => row.isViewer) ? [...board.rows, viewer.row] : board.rows;

  const empty = following
    ? !board.rows.some((row) => !row.isViewer) && "No one you follow has points in this view."
    : board.rows.length === 0 && !viewer?.row.points && emptyText(board);

  const line = (row: LeaderboardRow) => (
    <tr key={row.memberId} className={cn("border-t border-border", row.isViewer && "bg-primary/5")}>
      <td className="py-2 pr-2 tabular-nums sm:pr-4">{row.rank ?? "—"}</td>
      <td className="py-2 pr-2 sm:pr-4">
        <button
          type="button"
          className="min-h-11 min-w-16 cursor-pointer text-left font-medium wrap-anywhere text-text-primary underline underline-offset-4 focus-visible:outline-2 focus-visible:outline-primary"
          onClick={() => setOpenMember(row.memberId)}
        >
          {row.name}
        </button>
        {row.isViewer && (
          <>
            <span aria-hidden className="ml-2 text-xs font-semibold text-primary">
              You
            </span>
            <span className="sr-only">Your row</span>
          </>
        )}
        {row.isViewer && viewer?.hidden && <span className="ml-2 text-xs text-text-muted">Hidden</span>}
        {row.isViewer && !!row.kudos && (
          <span className="block text-xs text-text-muted">{cheerText(row.kudos)}</span>
        )}
      </td>
      <td className="py-2 pr-2 sm:pr-4">{row.tier}</td>
      <td className="py-2 pr-2 tabular-nums sm:pr-4">{row.kudos ?? 0}</td>
      <td className="py-2 tabular-nums">{row.points}</td>
    </tr>
  );

  return (
    <div className="flex flex-col gap-3 text-sm text-text-secondary">
      {board.viewerState === "hidden" && <p>You are hidden from leaderboards. {settingsLink}</p>}
      {board.viewerState === "no_member" && <p>You are not on leaderboards yet. {settingsLink}</p>}
      {board.viewerState === "not_selected" && <p>Add this Career Profile to appear here.</p>}
      {empty && <p className="max-w-[60ch]">{empty}</p>}

      {rows.length > 0 && (
        <div className="overflow-x-auto">
          <table className="w-full text-left">
            <thead className="text-xs tracking-wide text-text-muted uppercase">
              <tr>
                {["Rank", "Name", "Tier", "Kudos", "Points"].map((header) => (
                  <th key={header} scope="col" className="py-2 pr-2 font-medium sm:pr-4">
                    {header}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>{rows.map(line)}</tbody>
          </table>
        </div>
      )}

      {openMember && (
        <PlayerCard
          key={openMember}
          memberId={openMember}
          onClose={() => setOpenMember(null)}
          onChanged={() => router.refresh()}
        />
      )}
    </div>
  );
}
