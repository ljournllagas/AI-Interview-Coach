"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useId, useState } from "react";

import { Button, LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { apiFetch } from "@/lib/api/client";
import { setArrival } from "@/lib/arrival";
import { certificateTitle, challengeHref } from "@/lib/certificates/texts";
import type { CertificateListView, CertificateView, CodingTrackView } from "@/lib/certificates/types";

import { HowEarned } from "./how-earned";
import { NameForm } from "./name-form";

function TrackPart({ track }: { track: CodingTrackView }) {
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

export function CertificatesCard({
  view,
  profileName,
}: {
  view: CertificateListView;
  profileName: string;
}) {
  const id = useId();

  if ((!view.enabled || !view.track) && view.certificates.length === 0) return null;

  return (
    <section id="certificates" aria-label="Certificates" className="scroll-mt-24">
      <Card>
        <CardHeader>
          <CardTitle>Certificates</CardTitle>
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          {view.certificates.length > 0 && (
            <ul className="flex flex-col">
              {view.certificates.map((certificate) => (
                <li
                  key={certificate.id}
                  className="flex flex-wrap items-center justify-between gap-x-3 border-t border-border first:border-t-0"
                >
                  <span id={`${id}-${certificate.id}`} className="font-medium text-text-primary">
                    {certificateTitle(certificate)}
                  </span>
                  <Link
                    href={`/certificates/${certificate.id}`}
                    aria-describedby={`${id}-${certificate.id}`}
                    className="tap-link inline-flex min-h-11 items-center font-medium text-primary hover:underline"
                  >
                    Open
                  </Link>
                </li>
              ))}
            </ul>
          )}
          {view.enabled &&
            (view.track ? (
              <TrackPart track={view.track} />
            ) : (
              <p className="text-text-secondary">
                {`${profileName} has no coding track, so it has no certificate.`}
              </p>
            ))}
          <HowEarned kind="coding_track" />
        </CardContent>
      </Card>
    </section>
  );
}
