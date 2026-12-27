"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";

import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogTitle } from "@/components/ui/dialog";
import { userMessage } from "@/lib/api/errors";
import { saveLeaderboardMe } from "@/lib/leaderboards/api";
import type { LeaderboardMe, NameChoice } from "@/lib/leaderboards/types";

import { choiceFrom, LeaderboardNameFields, nameUpdate } from "./name-fields";

export const leaderboardNotice =
  "Leaderboards are optional. If you turn this on, other signed-in users can see your Leaderboard Name, Career Profiles, points, tier, rank, number of coding passes and interviews, the month you joined and your weekly kudos. Your points can reveal an interview score and its target level. You can turn this off at any time in Settings.";

type ChoiceProps = {
  me: LeaderboardMe;
  value: NameChoice;
  onChange: (value: NameChoice) => void;
  onPendingChange: (pending: boolean) => void;
};

/** The switch and the name choice that go with the notice. */
export function LeaderboardChoice({ me, value, onChange, onPendingChange }: ChoiceProps) {
  return (
    <div className="flex flex-col gap-3">
      <label className="flex min-h-11 cursor-pointer items-center gap-3 text-sm font-medium text-text-primary">
        <input
          type="checkbox"
          role="switch"
          className="size-5 shrink-0 cursor-pointer accent-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
          checked={value.visible}
          onChange={(event) => onChange({ ...value, visible: event.target.checked })}
        />
        Show me on leaderboards
      </label>
      <LeaderboardNameFields me={me} value={value} onChange={onChange} onPendingChange={onPendingChange} />
    </div>
  );
}

/** Shown to an onboarded user until they confirm a choice (R23). The switch starts off, and closing it saves nothing. */
export function LeaderboardNoticeDialog({ me }: { me: LeaderboardMe }) {
  const router = useRouter();
  const [open, setOpen] = useState(true);
  const [value, setValue] = useState(() => choiceFrom(me));
  const [pending, setPending] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const save = async () => {
    setBusy(true);
    setError(null);
    try {
      await saveLeaderboardMe(nameUpdate(value));
      setOpen(false);
      router.refresh();
    } catch (caught) {
      setError(userMessage(caught, "Couldn't save. Try again."));
    } finally {
      setBusy(false);
    }
  };

  return (
    <Dialog open={open} onOpenChange={setOpen}>
      <DialogContent className="max-h-[calc(100dvh-2rem)] overflow-y-auto sm:max-w-md">
        <DialogTitle>Choose if you want to be on leaderboards</DialogTitle>
        <DialogDescription>{leaderboardNotice}</DialogDescription>
        <LeaderboardChoice me={me} value={value} onChange={setValue} onPendingChange={setPending} />
        {error && (
          <p role="alert" className="text-sm text-danger">
            {error}
          </p>
        )}
        <DialogFooter>
          <Button type="button" disabled={busy || pending} onClick={() => void save()}>
            {busy ? "Saving…" : "Continue"}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
