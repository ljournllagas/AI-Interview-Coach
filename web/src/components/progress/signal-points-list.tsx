"use client";

import { useCallback, useEffect, useState } from "react";

import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { formatManilaDate } from "@/lib/dates";
import { getScoreEvents } from "@/lib/leaderboards/api";
import { pointsText } from "@/lib/leaderboards/format";
import type { ScoreEventPage } from "@/lib/leaderboards/types";

const sourceLabels: Record<string, string> = {
  coding_pass: "Coding Lab pass",
  rival_bonus: "Rival Challenge bonus",
};

/** R47: the user's own Score Events, newest first. */
export function SignalPointsList() {
  const [data, setData] = useState<ScoreEventPage | null>(null);
  const [failed, setFailed] = useState(false);
  const [busy, setBusy] = useState(false);

  const load = useCallback(
    (cursor?: string) =>
      getScoreEvents(cursor)
        .then((page) =>
          setData((current) => ({
            items: cursor && current ? [...current.items, ...page.items] : page.items,
            nextCursor: page.nextCursor,
          })),
        )
        .catch(() => setFailed(true))
        .finally(() => setBusy(false)),
    [],
  );

  useEffect(() => {
    void load();
  }, [load]);

  // The first page, or the page that failed.
  const request = () => {
    setBusy(true);
    setFailed(false);
    void load(data?.nextCursor ?? undefined);
  };

  return (
    <section aria-label="Signal Points">
      <Card>
        <CardHeader>
          <CardTitle>Signal Points</CardTitle>
          <p className="text-sm text-text-muted">A practice score.</p>
        </CardHeader>
        <CardContent className="flex flex-col gap-3 text-sm text-text-secondary">
          {data && data.items.length === 0 && <p>No Signal Points yet.</p>}
          {data && data.items.length > 0 && (
            <ul className="flex flex-col">
              {data.items.map((item) => (
                <li
                  key={item.id}
                  className="flex flex-wrap items-center gap-x-3 gap-y-1 border-t border-border py-2"
                >
                  <span className="font-medium text-text-primary">
                    {sourceLabels[item.source] ?? "Interview"}
                  </span>{" "}
                  <span>{item.careerProfileName}</span>{" "}
                  <span className="tabular-nums">{pointsText(item.points)}</span>{" "}
                  <span>{formatManilaDate(item.earnedAt)}</span>{" "}
                  <span>{item.counted ? "Counted" : "Not counted"}</span>
                </li>
              ))}
            </ul>
          )}
          {!data && !failed && <p>Loading…</p>}
          {failed ? (
            <div className="flex flex-wrap items-center gap-3">
              <p role="status">Signal Points could not load.</p>
              <Button type="button" variant="outline" size="sm" onClick={request}>
                Retry
              </Button>
            </div>
          ) : (
            data?.nextCursor && (
              <Button type="button" variant="outline" className="w-fit" disabled={busy} onClick={request}>
                Show more
              </Button>
            )
          )}
        </CardContent>
      </Card>
    </section>
  );
}
