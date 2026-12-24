"use client";

import { useEffect, useState } from "react";

import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogTitle } from "@/components/ui/dialog";
import { ApiError, userMessage } from "@/lib/api/errors";
import { getMemberCard, reportMemberName } from "@/lib/leaderboards/api";
import { pointsText } from "@/lib/leaderboards/format";
import type { MemberCard, MemberCardWindow } from "@/lib/leaderboards/types";

const joined = (month: string) =>
  new Date(`${month}-01T00:00:00Z`).toLocaleDateString("en-US", {
    month: "long",
    year: "numeric",
    timeZone: "UTC",
  });

const standing = ({ points, rank }: MemberCardWindow) =>
  `${pointsText(points)}, ${rank === null ? "no rank" : `rank ${rank}`}`;

export function PlayerCard({ memberId, onClose }: { memberId: string; onClose: () => void }) {
  const [card, setCard] = useState<MemberCard | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [reported, setReported] = useState(false);

  useEffect(() => {
    let current = true;
    getMemberCard(memberId).then(
      (view) => current && setCard(view),
      (caught) => current && setError(userMessage(caught, "The card could not load.")),
    );
    return () => {
      current = false;
    };
  }, [memberId]);

  const report = async (view: MemberCard) => {
    setBusy(true);
    setError(null);
    try {
      await reportMemberName(view.memberId, view.name);
      setReported(true);
    } catch (caught) {
      setError(
        caught instanceof ApiError && caught.code === "NAME_CHANGED"
          ? "This name changed. Close the card and try again."
          : userMessage(caught, "Couldn't send the report. Try again."),
      );
    } finally {
      setBusy(false);
    }
  };

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="max-h-[85vh] overflow-y-auto">
        <DialogTitle className="pr-8 break-words">{card?.name ?? "Player card"}</DialogTitle>
        <DialogDescription>
          {card ? `Joined ${joined(card.joinedMonth)}` : error ? "No details to show." : "Loading…"}
        </DialogDescription>

        {card?.profiles.map((profile) => (
          <section key={profile.profileKey} className="flex flex-col gap-2 border-t border-border pt-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h3 className="font-semibold text-text-primary">{profile.displayName}</h3>
              <span className="rounded-full border border-border px-2 py-0.5 text-xs font-medium">
                {profile.tier}
              </span>
            </div>
            {profile.nextTier && profile.pointsToNextTier !== null && (
              <p className="text-text-secondary">
                {pointsText(profile.pointsToNextTier)} to {profile.nextTier}
              </p>
            )}
            <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1">
              <dt className="text-text-muted">Coding Lab passes</dt>
              <dd>{profile.codingPasses}</dd>
              <dt className="text-text-muted">Interviews</dt>
              <dd>{profile.interviews}</dd>
              <dt className="text-text-muted">This week</dt>
              <dd>{standing(profile.week)}</dd>
              <dt className="text-text-muted">All time</dt>
              <dd>{standing(profile.all)}</dd>
            </dl>
          </section>
        ))}

        {error && (
          <p role="alert" className="text-danger">
            {error}
          </p>
        )}
        {reported && <p role="status">Report sent.</p>}
        {card && !card.isViewer && !reported && (
          <Button type="button" variant="outline" className="w-fit" disabled={busy} onClick={() => void report(card)}>
            Report name
          </Button>
        )}
      </DialogContent>
    </Dialog>
  );
}
