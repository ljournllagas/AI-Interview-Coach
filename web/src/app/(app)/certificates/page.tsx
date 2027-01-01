import { headers } from "next/headers";
import { redirect } from "next/navigation";

import { ProfileChips } from "@/components/career-profiles/profile-chips";
import { CertificateList } from "@/components/certificates/certificate-list";
import { CodingPart } from "@/components/certificates/coding-part";
import { HowEarned } from "@/components/certificates/how-earned";
import { KnowledgeCheckPart } from "@/components/certificates/knowledge-check-part";
import { LoadFailed } from "@/components/certificates/load-failed";
import { ConnectingShell } from "@/components/connecting-shell";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { PageHeader } from "@/components/ui/page-header";
import type { Bootstrap } from "@/lib/api/client";
import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import { resolveCareerProfile } from "@/lib/career-profiles/defaults";
import type { CertificateListView } from "@/lib/certificates/types";
import type { KnowledgeCheckStatusView } from "@/lib/knowledge-check/types";
import type { CareerProfileSummary } from "@/lib/progress/types";

export const metadata = { title: "Certificates - AI Interview Coach" };

export default async function CertificatesPage(props?: {
  searchParams?: Promise<{ profile?: string | string[] }>;
}) {
  const path = (await headers()).get("x-pathname") ?? "/certificates";
  const { profile: requested } = (await props?.searchParams) ?? {};
  let profiles: CareerProfileSummary[] = [];
  let selected: CareerProfileSummary | null = null;
  let bootstrap: Bootstrap | null = null;
  let list: CertificateListView | null = null;
  let status: KnowledgeCheckStatusView | null = null;

  try {
    profiles = await serverApiJson<CareerProfileSummary[]>("/api/v1/career-profiles");
    if (profiles.length > 0) {
      bootstrap = await serverApiJson<Bootstrap>("/api/v1/bootstrap").catch(() => null);
      selected =
        resolveCareerProfile(
          profiles,
          typeof requested === "string" ? requested : null,
          bootstrap?.primaryCareerProfileKey ?? null,
        ) ?? null;
    }
    const key = selected && encodeURIComponent(selected.key);
    [list, status] = await Promise.all([
      serverApiJson<CertificateListView>(
        key ? `/api/v1/certificates?careerProfileKey=${key}` : "/api/v1/certificates",
      ).catch(() => null),
      key
        ? serverApiJson<KnowledgeCheckStatusView>(`/api/v1/knowledge-checks/${key}`).catch(() => null)
        : null,
    ]);
  } catch (error) {
    // Pages and layouts render concurrently, so this page needs the same two guards.
    if (error instanceof UnauthorizedError) {
      redirect(`/signin?returnUrl=${encodeURIComponent(path)}`);
    }
    if (error instanceof NotReadyError) return <ConnectingShell />;

    throw error;
  }

  const track = list?.enabled ? list.track : null;
  // Only when each request worked: a failed one may hide something that is offered.
  const nothing =
    list !== null &&
    (!selected || status !== null) &&
    list.certificates.length === 0 &&
    !track &&
    !status?.offered;

  return (
    <div className="flex w-full max-w-3xl flex-col gap-6">
      <PageHeader title="Certificates" description="Your certificates of practice and the ways to earn them." />
      {list === null && <LoadFailed text="Your certificates and the Coding Lab part did not load." />}
      {list && list.certificates.length > 0 && (
        <Card>
          <CardHeader>
            <CardTitle>Your certificates</CardTitle>
          </CardHeader>
          <CardContent>
            <CertificateList certificates={list.certificates} />
          </CardContent>
        </Card>
      )}
      {selected && (
        <ProfileChips
          profiles={profiles}
          selectedKey={selected.key}
          defaultKey={bootstrap?.primaryCareerProfileKey ?? null}
          learnerKeys={bootstrap?.selectedCareerProfileKeys ?? []}
          basePath="/certificates"
        />
      )}
      {selected && track && (
        <Card>
          <CardHeader>
            <CardTitle>Coding Lab</CardTitle>
          </CardHeader>
          <CardContent className="flex flex-col gap-4">
            <CodingPart key={selected.key} track={track} />
            <HowEarned kind="coding_track" />
          </CardContent>
        </Card>
      )}
      {selected &&
        (status ? (
          <KnowledgeCheckPart key={selected.key} profileKey={selected.key} status={status} />
        ) : (
          <LoadFailed text="The Knowledge Check part did not load." />
        ))}
      {nothing && <p className="text-text-secondary">No certificate is offered right now.</p>}
    </div>
  );
}
