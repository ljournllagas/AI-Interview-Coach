"use client";

import { Check } from "lucide-react";
import { useRouter } from "next/navigation";
import { useState } from "react";

import { choiceFrom, LeaderboardNameFields, nameUpdate } from "@/components/leaderboards/name-fields";
import { NameResetNotice } from "@/components/leaderboards/name-reset-notice";
import { LeaderboardChoice, leaderboardNotice } from "@/components/leaderboards/notice-dialog";
import { Button } from "@/components/ui/button";
import { userMessage } from "@/lib/api/errors";
import { saveLeaderboardMe, unblock, unfollow } from "@/lib/leaderboards/api";
import type { LeaderboardMe, LeaderboardMeUpdate, MemberRef, NameChoice } from "@/lib/leaderboards/types";
import { useUnsavedChanges } from "@/lib/use-unsaved-changes";

const switchClass =
  "size-5 shrink-0 cursor-pointer accent-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary";

export function LeaderboardsSection({ initial }: { initial: LeaderboardMe | null }) {
  if (!initial) return <p className="text-sm text-text-secondary">Leaderboard settings could not load.</p>;

  return <LeaderboardsForm initial={initial} />;
}

/** R42a: one list of members with its removal action. An older API sends no list. */
function MemberList({
  title,
  empty,
  action,
  members,
  remove,
}: {
  title: string;
  empty: string;
  action: string;
  members: MemberRef[] | undefined;
  remove: (memberId: string) => Promise<void>;
}) {
  const [removed, setRemoved] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  if (!members) return null;

  const shown = members.filter((member) => !removed.includes(member.memberId));
  const run = async (memberId: string) => {
    setBusy(true);
    setError(null);
    try {
      await remove(memberId);
      setRemoved((current) => [...current, memberId]);
    } catch (caught) {
      setError(userMessage(caught, "That did not work. Try again."));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="flex flex-col gap-2 border-t border-border pt-3 text-sm">
      <h3 className="field-label">{title}</h3>
      {error && (
        <p role="alert" className="text-danger">
          {error}
        </p>
      )}
      {shown.length === 0 && <p className="text-text-secondary">{empty}</p>}
      <ul className="flex flex-col gap-2">
        {shown.map((member) => (
          <li key={member.memberId} className="flex items-center justify-between gap-3">
            <span className="min-w-0 break-words text-text-primary">{member.name}</span>
            <Button
              type="button"
              variant="outline"
              size="sm"
              aria-label={`${action} ${member.name}`}
              disabled={busy}
              onClick={() => void run(member.memberId)}
            >
              {action}
            </Button>
          </li>
        ))}
      </ul>
    </div>
  );
}

function LeaderboardsForm({ initial }: { initial: LeaderboardMe }) {
  const router = useRouter();
  const [me, setMe] = useState(initial);
  const [value, setValue] = useState(() => choiceFrom(initial));
  const [profileChoices, setProfileChoices] = useState<Record<string, boolean>>({});
  const [pending, setPending] = useState(false);
  const [busy, setBusy] = useState(false);
  const [saved, setSaved] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const changedProfiles = me.profiles.filter(
    (profile) => (profileChoices[profile.profileKey] ?? profile.visible) !== profile.visible,
  );
  const changes: LeaderboardMeUpdate = {
    ...(value.visible !== me.visible && { visible: value.visible }),
    ...(value.nameOption !== me.nameOption && { nameOption: value.nameOption }),
    ...(value.nameOption === "nickname" &&
      value.nickname !== (me.nickname ?? "") && { nickname: value.nickname }),
    ...(changedProfiles.length > 0 && {
      profileVisibility: Object.fromEntries(
        changedProfiles.map((profile) => [profile.profileKey, !profile.visible]),
      ),
    }),
  };
  const dirty = me.noticeSeen && Object.keys(changes).length > 0;
  useUnsavedChanges(dirty);

  const edit = (next: NameChoice) => {
    setValue(next);
    setSaved(false);
    setError(null);
  };

  const send = async (update: LeaderboardMeUpdate): Promise<LeaderboardMe | null> => {
    setBusy(true);
    setSaved(false);
    setError(null);
    try {
      const next = await saveLeaderboardMe(update);
      setMe(next);
      return next;
    } catch (caught) {
      setError(userMessage(caught, "Couldn't save. Try again."));
      return null;
    } finally {
      setBusy(false);
    }
  };

  const save = async (update: LeaderboardMeUpdate) => {
    const next = await send(update);
    if (!next) return;

    setValue(choiceFrom(next));
    setProfileChoices({});
    setSaved(true);
    // The layout drops the notice dialog once the notice is confirmed.
    router.refresh();
  };

  const alert = error && (
    <p role="alert" className="text-sm text-danger">
      {error}
    </p>
  );

  const lists = (
    <>
      <MemberList
        title="Blocked members"
        empty="You have not blocked anyone."
        action="Unblock"
        members={me.blocked}
        remove={unblock}
      />
      <MemberList
        title="Following"
        empty="You do not follow anyone."
        action="Unfollow"
        members={me.following}
        remove={unfollow}
      />
    </>
  );

  if (!me.noticeSeen) {
    return (
      <div className="flex flex-col gap-4">
        <p className="max-w-lg text-sm leading-relaxed text-text-secondary">{leaderboardNotice}</p>
        <LeaderboardChoice me={me} value={value} onChange={edit} onPendingChange={setPending} />
        {alert}
        <Button type="button" className="w-fit" disabled={busy || pending} onClick={() => void save(nameUpdate(value))}>
          {busy ? "Saving…" : "Continue"}
        </Button>
        {lists}
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-4">
      {me.nameResetPending && <NameResetNotice />}

      <label className="flex min-h-11 cursor-pointer items-center gap-3 text-sm font-medium text-text-primary">
        <input
          type="checkbox"
          role="switch"
          className={switchClass}
          checked={value.visible}
          onChange={(event) => edit({ ...value, visible: event.target.checked })}
        />
        Show me on leaderboards
      </label>

      {me.profiles.length > 0 && (
        <fieldset className="flex flex-col">
          <legend className="field-label">Career Profile leaderboards</legend>
          {me.profiles.map((profile) => (
            <label
              key={profile.profileKey}
              className="flex min-h-11 cursor-pointer items-center gap-3 text-sm text-text-primary"
            >
              <input
                type="checkbox"
                role="switch"
                className={switchClass}
                checked={profileChoices[profile.profileKey] ?? profile.visible}
                onChange={(event) => {
                  setProfileChoices({ ...profileChoices, [profile.profileKey]: event.target.checked });
                  setSaved(false);
                  setError(null);
                }}
              />
              {profile.displayName}
            </label>
          ))}
        </fieldset>
      )}

      <LeaderboardNameFields me={me} value={value} onChange={edit} onPendingChange={setPending} />

      {alert}
      <div className="flex flex-wrap items-center gap-3">
        <Button type="button" disabled={busy || pending || !dirty} onClick={() => void save(changes)}>
          {busy ? "Saving…" : "Save"}
        </Button>
        {saved && (
          <p role="status" className="flex items-center gap-1.5 text-sm text-success">
            <Check aria-hidden className="size-4" />
            Saved
          </p>
        )}
      </div>
      {lists}
    </div>
  );
}
