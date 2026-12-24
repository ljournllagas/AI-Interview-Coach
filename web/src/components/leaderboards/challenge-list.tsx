"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";

import { Button, LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { userMessage } from "@/lib/api/errors";
import { codingChallengeHref } from "@/lib/career-profiles/links";
import { declineChallenge } from "@/lib/leaderboards/api";
import type { ReceivedChallenge } from "@/lib/leaderboards/types";

const reasons = {
  solution_opened: "This challenge cannot count because you have already seen its reference solution.",
  already_passed: "This challenge cannot count because you already passed it.",
} as const;

/** The open Rival Challenges that the viewer received. */
export function ChallengeList({ challenges }: { challenges: ReceivedChallenge[] }) {
  const router = useRouter();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (challenges.length === 0) return null;

  const decline = async (id: string) => {
    setBusy(true);
    setError(null);
    try {
      await declineChallenge(id);
      router.refresh();
    } catch (caught) {
      setError(userMessage(caught, "That did not work. Try again."));
    } finally {
      setBusy(false);
    }
  };

  return (
    <Card>
      <CardHeader>
        <CardTitle>Challenges</CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col gap-3 text-sm text-text-secondary">
        {error && (
          <p role="alert" className="text-danger">
            {error}
          </p>
        )}
        <ul className="flex flex-col">
          {challenges.map((item) => (
            <li key={item.id} className="flex flex-col gap-2 border-t border-border py-3">
              <p id={`rival-${item.id}`} className="font-medium break-words text-text-primary">
                {item.from} challenged you to pass {item.challengeTitle}.
              </p>
              <p>{item.profileName}</p>
              {item.cannotCount && <p>{reasons[item.cannotCount]}</p>}
              <div className="flex flex-wrap gap-2">
                {!item.cannotCount && (
                  <LinkButton
                    href={codingChallengeHref(item.challengeKey)}
                    size="sm"
                    aria-describedby={`rival-${item.id}`}
                  >
                    Open in Coding Lab
                  </LinkButton>
                )}
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  disabled={busy}
                  aria-describedby={`rival-${item.id}`}
                  onClick={() => void decline(item.id)}
                >
                  Decline
                </Button>
              </div>
            </li>
          ))}
        </ul>
      </CardContent>
    </Card>
  );
}
