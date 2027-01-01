"use client";

import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import type { CertificateListView } from "@/lib/certificates/types";

import { CertificateList } from "./certificate-list";
import { CodingPart } from "./coding-part";
import { HowEarned } from "./how-earned";

export function CertificatesCard({
  view,
  profileName,
}: {
  view: CertificateListView;
  profileName: string;
}) {
  if ((!view.enabled || !view.track) && view.certificates.length === 0) return null;

  return (
    <section id="certificates" aria-label="Certificates" className="scroll-mt-24">
      <Card>
        <CardHeader>
          <CardTitle>Certificates</CardTitle>
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          {view.certificates.length > 0 && <CertificateList certificates={view.certificates} />}
          {view.enabled &&
            (view.track ? (
              <CodingPart track={view.track} />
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
