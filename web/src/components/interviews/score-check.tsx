"use client";

import { useState } from "react";

import { AiUnavailableNotice } from "@/components/ai/ai-unavailable-notice";
import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import type { ScoreCheck, ScoreCheckSide } from "@/lib/interviews/types";

const reasons = [
  ["too_low", "The score is too low"],
  ["too_high", "The score is too high"],
  ["not_what_i_said", "This is not what I said"],
  ["other", "Another reason"],
] as const;

const agreementLines = {
  agree: "Both checks agree.",
  differ: "The two checks do not agree. Trust this score less.",
  not_comparable: "These checks cannot be compared.",
};

/** One second opinion on the scores of one answer: the action, or the stored result. */
export function ScoreCheckSection({
  interviewId,
  turnId,
  answer,
  scoreCheck,
  firstCheckOutdated,
  aiBlocked,
}: {
  interviewId: string;
  turnId: string;
  answer: string | null;
  scoreCheck: ScoreCheck | null;
  firstCheckOutdated: boolean;
  aiBlocked: boolean;
}) {
  const [created, setCreated] = useState<ScoreCheck | null>(null);
  const [open, setOpen] = useState(false);
  const [reason, setReason] = useState<string | null>(null);
  const [confirming, setConfirming] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const check = created ?? scoreCheck;

  if (check) {
    return (
      <ScoreCheckResult
        check={check}
        outdated={created?.firstCheckOutdated ?? firstCheckOutdated}
      />
    );
  }

  const send = async () => {
    if (!reason || busy) return;
    if (reason === "not_what_i_said" && !confirming) {
      setConfirming(true);
      return;
    }

    setBusy(true);
    setError(null);
    try {
      setCreated(
        await apiFetch<ScoreCheck>(
          `/api/v1/interviews/${interviewId}/turns/${turnId}/score-checks`,
          {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ reason }),
          },
        ),
      );
    } catch (caught) {
      setError(userMessage(caught, "Couldn't check the score."));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="mt-4 flex flex-col items-start gap-3 print:hidden">
      <Button
        type="button"
        variant="ghost"
        aria-expanded={open}
        disabled={aiBlocked}
        onClick={() => setOpen((current) => !current)}
      >
        Check this score again
      </Button>
      {aiBlocked && <AiUnavailableNotice compact feature="score-check" />}
      {open && !aiBlocked && (
        <>
          <fieldset className="flex flex-col gap-1" disabled={busy}>
            <legend className="mb-1 text-sm font-medium text-text-primary">
              Why do you want a second check?
            </legend>
            {reasons.map(([value, label]) => (
              <label
                key={value}
                className="flex min-h-11 cursor-pointer items-center gap-3 text-sm text-text-primary"
              >
                <input
                  type="radio"
                  name={`score-check-${turnId}`}
                  value={value}
                  className="radio"
                  checked={reason === value}
                  onChange={() => {
                    setReason(value);
                    setConfirming(false);
                    setError(null);
                  }}
                />
                {label}
              </label>
            ))}
          </fieldset>
          {reason === "not_what_i_said" && (
            <blockquote className="flex flex-col gap-1 rounded-tile border border-border bg-background/60 px-3 py-2.5 text-sm">
              <p className="text-text-secondary">The score uses this text.</p>
              <p className="leading-relaxed text-pretty text-text-primary">{answer}</p>
            </blockquote>
          )}
          {error && (
            <p
              role="alert"
              className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger dark:border-danger/50 dark:bg-danger/10"
            >
              {error}
            </p>
          )}
          <Button type="button" variant="outline" disabled={busy} onClick={() => void send()}>
            {busy
              ? "Checking…"
              : error
                ? "Try again"
                : confirming
                  ? "Confirm and send"
                  : "Send"}
          </Button>
        </>
      )}
    </div>
  );
}

function ScoreCheckResult({ check, outdated }: { check: ScoreCheck; outdated: boolean }) {
  const { first, second } = check;
  const rows = [
    ...first.dimensions,
    ...second.dimensions.filter(
      (dimension) => !first.dimensions.some((known) => known.key === dimension.key),
    ),
  ];

  return (
    <section className="mt-4 flex flex-col gap-2 rounded-tile border border-border px-3 py-2.5">
      <h3 className="font-heading text-sm font-semibold text-text-primary">Second check</h3>
      <p role="status" className="text-sm font-medium text-text-primary">
        {agreementLines[check.agreement]}
      </p>
      {outdated && (
        <p className="text-sm text-text-secondary">The first check used an older version.</p>
      )}
      <table className="w-full text-left text-sm">
        <thead className="text-text-muted">
          <tr>
            <th scope="col" className="py-1 font-medium">
              Dimension
            </th>
            <th scope="col" className="py-1 font-medium">
              First check
            </th>
            <th scope="col" className="py-1 font-medium">
              Second check
            </th>
          </tr>
        </thead>
        <tbody className="divide-y divide-border">
          {rows.map((row) => (
            <tr key={row.key}>
              <th scope="row" className="py-1.5 pr-2 font-normal text-text-primary">
                {row.displayName}
              </th>
              <td className="py-1.5 pr-2 tabular-nums text-text-secondary">
                {score(first, row.key)}
              </td>
              <td className="py-1.5 tabular-nums text-text-secondary">{score(second, row.key)}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <Points title="What worked" points={second.strengths} />
      <Points title="What to improve" points={second.weaknesses} />
    </section>
  );
}

function score(side: ScoreCheckSide, key: string): string {
  const found = side.dimensions.find((dimension) => dimension.key === key);
  return found?.assessed && found.score !== null ? found.score.toFixed(1) : "Not assessed";
}

function Points({ title, points }: { title: string; points: string[] }) {
  if (points.length === 0) return null;

  return (
    <>
      <h4 className="pt-1 text-sm font-medium text-text-primary">{title} (second check)</h4>
      <ul className="list-disc pl-5 text-sm text-text-secondary">
        {points.map((point, index) => (
          <li key={`${index}-${point}`} className="text-pretty">
            {point}
          </li>
        ))}
      </ul>
    </>
  );
}
