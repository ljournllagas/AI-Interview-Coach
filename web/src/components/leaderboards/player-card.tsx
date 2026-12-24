"use client";

import { useEffect, useState } from "react";

import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogTitle } from "@/components/ui/dialog";
import { ApiError, userMessage } from "@/lib/api/errors";
import {
  block,
  follow,
  getMemberCard,
  reportMemberName,
  sendChallenge,
  sendKudos,
  takeBackKudos,
  unfollow,
} from "@/lib/leaderboards/api";
import { pointsText } from "@/lib/leaderboards/format";
import type {
  ChallengeOption,
  MemberCard,
  MemberCardProfile,
  MemberCardWindow,
} from "@/lib/leaderboards/types";

const joined = (month: string) =>
  new Date(`${month}-01T00:00:00Z`).toLocaleDateString("en-US", {
    month: "long",
    year: "numeric",
    timeZone: "UTC",
  });

const standing = ({ points, rank }: MemberCardWindow) =>
  `${pointsText(points)}, ${rank === null ? "no rank" : `rank ${rank}`}`;

export function PlayerCard({
  memberId,
  onClose,
  onChanged,
}: {
  memberId: string;
  onClose: () => void;
  /** Called after an action that can change the board. */
  onChanged: () => void;
}) {
  const [card, setCard] = useState<MemberCard | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [reported, setReported] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [blocking, setBlocking] = useState(false);
  const [picked, setPicked] = useState<Record<string, string>>({});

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

  /** Runs one action on the member, then reads the card again. */
  const act = async (action: () => Promise<unknown>, done: string | null = null) => {
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await action();
    } catch (caught) {
      setError(userMessage(caught, "That did not work. Try again."));
      setBusy(false);
      return;
    }
    setNotice(done);
    onChanged();
    try {
      setCard(await getMemberCard(memberId));
    } catch (caught) {
      setError(userMessage(caught, "The card could not load."));
    }
    setBusy(false);
  };

  const blockMember = async () => {
    setBusy(true);
    setError(null);
    try {
      await block(memberId);
    } catch (caught) {
      setError(userMessage(caught, "That did not work. Try again."));
      setBusy(false);
      return;
    }
    onChanged();
    onClose();
  };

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

  const challengeRow = (view: MemberCard, profile: MemberCardProfile, options: ChallengeOption[]) => {
    // A sent challenge leaves the list, so the old choice can be gone.
    const chosen = options.find((option) => option.key === picked[profile.profileKey])?.key ?? options[0].key;
    const id = `challenge-${profile.profileKey}`;
    return (
      <div className="flex flex-wrap items-end gap-2">
        <div className="flex min-w-0 flex-1 flex-col gap-1">
          <label htmlFor={id} className="text-text-muted">
            Challenge to send
          </label>
          <select
            id={id}
            className="field-input"
            value={chosen}
            onChange={(event) => setPicked({ ...picked, [profile.profileKey]: event.target.value })}
          >
            {options.map((option) => (
              <option key={option.key} value={option.key}>
                {option.title}
              </option>
            ))}
          </select>
        </div>
        <Button
          type="button"
          variant="outline"
          disabled={busy}
          onClick={() =>
            void act(() => sendChallenge(view.memberId, profile.profileKey, chosen), "Challenge sent.")
          }
        >
          Challenge
        </Button>
      </div>
    );
  };

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="max-h-[85vh] overflow-y-auto">
        <DialogTitle className="pr-8 break-words">{card?.name ?? "Player card"}</DialogTitle>
        <DialogDescription>
          {card ? `Joined ${joined(card.joinedMonth)}` : error ? "No details to show." : "Loading…"}
        </DialogDescription>

        {card?.profiles.map((profile) => (
          <section
            key={profile.profileKey}
            aria-labelledby={`card-${profile.profileKey}`}
            className="flex flex-col gap-2 border-t border-border pt-3"
          >
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h3 id={`card-${profile.profileKey}`} className="font-semibold text-text-primary">
                {profile.displayName}
              </h3>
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
              {profile.kudos !== undefined && (
                <>
                  <dt className="text-text-muted">Kudos this week</dt>
                  <dd>{profile.kudos}</dd>
                </>
              )}
            </dl>
            {!card.isViewer && (
              <Button
                type="button"
                variant="outline"
                className="w-fit"
                disabled={busy}
                onClick={() =>
                  void act(() =>
                    (profile.kudosSent ? takeBackKudos : sendKudos)(card.memberId, profile.profileKey),
                  )
                }
              >
                {profile.kudosSent ? "Take back kudos" : "Send kudos"}
              </Button>
            )}
            {!card.isViewer && !!profile.challenges?.length && challengeRow(card, profile, profile.challenges)}
          </section>
        ))}

        {error && (
          <p role="alert" className="text-danger">
            {error}
          </p>
        )}
        {notice && <p role="status">{notice}</p>}
        {reported && <p role="status">Report sent.</p>}
        {card && !card.isViewer && (
          <div className="flex flex-wrap gap-2 border-t border-border pt-3">
            <Button
              type="button"
              variant="outline"
              disabled={busy}
              onClick={() => void act(() => (card.following ? unfollow : follow)(card.memberId))}
            >
              {card.following ? "Unfollow" : "Follow"}
            </Button>
            <Button
              type="button"
              variant="outline"
              aria-expanded={blocking}
              disabled={busy}
              onClick={() => setBlocking(!blocking)}
            >
              Block
            </Button>
            {!reported && (
              <Button type="button" variant="outline" disabled={busy} onClick={() => void report(card)}>
                Report name
              </Button>
            )}
          </div>
        )}
        {blocking && (
          <div className="flex flex-col gap-2">
            <p>You will not see each other on leaderboards. You can unblock this member in Settings.</p>
            <Button
              type="button"
              variant="destructive"
              className="w-fit"
              disabled={busy}
              onClick={() => void blockMember()}
            >
              Block member
            </Button>
          </div>
        )}
      </DialogContent>
    </Dialog>
  );
}
