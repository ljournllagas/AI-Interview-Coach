"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";

import { Button, LinkButton } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { setArrival } from "@/lib/arrival";
import { challengeHref } from "@/lib/certificates/texts";
import type { CertificateView, CodingTrackView } from "@/lib/certificates/types";

import { NameForm } from "./name-form";

export function CodingPart({ track }: { track: CodingTrackView }) {
  const router = useRouter();
  const [naming, setNaming] = useState(false);

  async function create(holderName: string) {
    const certificate = await apiFetch<CertificateView>("/api/v1/certificates", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        kind: "coding_track",
        careerProfileKey: track.careerProfileKey,
        holderName,
      }),
    });
    const path = `/certificates/${certificate.id}`;
    setArrival(path);
    router.push(path);
  }

  // The list above holds the certificate.
  if (track.state === "created") return null;

  if (track.state === "not_possible") {
    return (
      <p className="max-w-prose text-text-secondary">
        {`You opened ${track.openedBeforePass.length} solutions before you passed, so this track has no certificate. The challenges still count as practice. Another track is open to you.`}
      </p>
    );
  }

  if (track.state === "earned") {
    return (
      <div className="flex flex-col items-start gap-3">
        <p className="text-text-secondary">{`You passed all ${track.total}.`}</p>
        {naming ? (
          <NameForm initialName="" submitLabel="Create my certificate" onSubmit={create} />
        ) : (
          <Button type="button" onClick={() => setNaming(true)}>
            Create my certificate
          </Button>
        )}
      </div>
    );
  }

  const started = track.state === "in_progress";

  return (
    <div className="flex flex-col items-start gap-3">
      <p className="max-w-prose text-text-secondary">
        {started
          ? `${track.passedKeys.length} of ${track.total} passed, ${track.ownPassed} on your own. You need ${track.ownNeeded} on your own.`
          : `Pass all ${track.total} ${track.trackName} challenges and get a certificate. No AI key needed.`}
      </p>
      <LinkButton href={challengeHref(track.nextChallengeKey)} variant="outline">
        {started ? "Next challenge" : "Open Coding Lab"}
      </LinkButton>
    </div>
  );
}
