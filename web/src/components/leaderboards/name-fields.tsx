"use client";

import { useId, useState } from "react";

import { Button } from "@/components/ui/button";
import type { LeaderboardMe, LeaderboardMeUpdate, NameChoice, NameOption } from "@/lib/leaderboards/types";

export function choiceFrom(me: LeaderboardMe): NameChoice {
  return { visible: me.visible, nameOption: me.nameOption, nickname: me.nickname ?? "" };
}

/** The first save of a choice. It also confirms the leaderboard notice. */
export function nameUpdate({ visible, nameOption, nickname }: NameChoice): LeaderboardMeUpdate {
  return { visible, nameOption, ...(nameOption === "nickname" ? { nickname } : {}), confirmNotice: true };
}

/** These options show the user's real identity, so they need a warning first. */
const warned: Partial<Record<NameOption, string>> = { google_name: "Google name", email: "email address" };

export function LeaderboardNameFields({
  me,
  value,
  onChange,
  onPendingChange,
}: {
  me: LeaderboardMe;
  value: NameChoice;
  onChange: (value: NameChoice) => void;
  onPendingChange: (pending: boolean) => void;
}) {
  const id = useId();
  const [pending, setPending] = useState<NameOption | null>(null);
  const options: { option: NameOption; label: string; detail?: string | null; disabled?: string | null }[] = [
    { option: "generated", label: "Generated name", detail: me.generatedName },
    { option: "nickname", label: "Nickname" },
    { option: "google_name", label: "Google name", detail: me.googleName, disabled: me.googleNameDisabledReason },
    { option: "email", label: "Email address", detail: me.email, disabled: me.emailDisabledReason },
  ];

  const ask = (option: NameOption | null) => {
    setPending(option);
    onPendingChange(option !== null);
  };

  const pick = (option: NameOption) => {
    if (warned[option]) return ask(option);
    ask(null);
    onChange({ ...value, nameOption: option });
  };

  return (
    <fieldset className="flex flex-col gap-2">
      <legend className="field-label">Leaderboard Name</legend>
      {options.map(({ option, label, detail, disabled }) => {
        const note = disabled || detail;

        return (
          <label
            key={option}
            className="flex min-h-11 items-center gap-2.5 text-sm text-text-primary has-[:disabled]:text-text-muted"
          >
            <input
              type="radio"
              name={`${id}-name`}
              className="radio disabled:cursor-not-allowed disabled:opacity-60"
              aria-label={label}
              aria-describedby={note ? `${id}-${option}` : undefined}
              checked={value.nameOption === option}
              disabled={Boolean(disabled)}
              onChange={() => pick(option)}
            />
            <span className="flex min-w-0 flex-col">
              <span className="font-medium">{label}</span>
              {note && (
                <span id={`${id}-${option}`} className="field-hint break-words">
                  {note}
                </span>
              )}
            </span>
          </label>
        );
      })}

      {value.nameOption === "nickname" && (
        <div className="flex flex-col gap-1.5">
          <label htmlFor={`${id}-nickname`} className="field-label">
            Your nickname
          </label>
          <input
            id={`${id}-nickname`}
            type="text"
            className="field-input"
            maxLength={24}
            value={value.nickname}
            aria-describedby={`${id}-rule`}
            onChange={(event) => onChange({ ...value, nickname: event.target.value })}
          />
          <span id={`${id}-rule`} className="field-hint">
            3 to 24 letters, digits, spaces, - or _.
          </span>
        </div>
      )}

      {pending && (
        <div role="alert" className="flex flex-col gap-2 rounded-field border border-warning/30 bg-warning/5 p-3">
          <p className="text-sm leading-relaxed text-text-secondary">
            Every signed-in user of the app will see your {warned[pending]} on the leaderboards and your player
            card. Other users could use your email address to contact you outside the app.
          </p>
          <div className="flex flex-wrap gap-2">
            <Button
              type="button"
              onClick={() => {
                onChange({ ...value, nameOption: pending });
                ask(null);
              }}
            >
              Show it
            </Button>
            <Button type="button" variant="outline" onClick={() => ask(null)}>
              Cancel
            </Button>
          </div>
        </div>
      )}

      {me.nameValueMissing && value.nameOption === me.nameOption && (
        <p className="field-hint">We show your generated name because this option has no value.</p>
      )}
    </fieldset>
  );
}
