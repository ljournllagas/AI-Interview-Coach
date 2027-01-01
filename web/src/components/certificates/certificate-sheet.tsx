import { BrandTile } from "@/components/app-shell/brand-mark";
import { datesText, languagesText } from "@/lib/certificates/texts";
import type { CertificateView } from "@/lib/certificates/types";
import { formatManilaDate } from "@/lib/dates";

import { CertificateHeading } from "./certificate-heading";

/** What the learner did: the two lines that differ by kind. */
function Result({ certificate: { kind, facts } }: { certificate: CertificateView }) {
  const main = "max-w-prose text-lg";
  const detail = "max-w-prose text-sm text-[var(--palette-neutral-700)]";

  if (kind === "knowledge_check") {
    return (
      <>
        <p className={main}>
          answered {facts.correctCount} of {facts.questionCount} multiple-choice questions correctly
          in the <strong>{facts.profileName}</strong> Knowledge Check.
        </p>
        <p className={detail}>
          {`The pass mark is 24 of ${facts.questionCount}. Passed on ${formatManilaDate(facts.passedAt)}.`}
        </p>
      </>
    );
  }

  return (
    <>
      <p className={main}>
        passed all {facts.total} coding challenges of the <strong>{facts.trackName}</strong> track
        in {languagesText(facts.languages)}.
      </p>
      <p className={detail}>
        {`${facts.ownPassed} of ${facts.total} solved before opening the solution. Each solution passed all hidden tests on the app's server. ${datesText(facts)}`}
      </p>
    </>
  );
}

/**
 * The certificate itself: paper white with dark text in both themes, so the colors are
 * fixed and not theme tokens. No header, aside or nav: the print styles hide them.
 */
export function CertificateSheet({ certificate }: { certificate: CertificateView }) {
  return (
    <article className="flex w-full max-w-4xl break-inside-avoid flex-col items-center gap-4 border-4 border-double border-[var(--palette-mint-700)] bg-[var(--palette-neutral-0)] p-6 text-center text-[var(--palette-neutral-950)] [-webkit-print-color-adjust:exact] [print-color-adjust:exact] sm:p-10">
      <p className="flex items-center gap-2.5 font-heading text-sm font-semibold">
        <BrandTile size="md" />
        AI Interview Coach
      </p>
      <CertificateHeading path={`/certificates/${certificate.id}`} />
      <p className="text-sm text-[var(--palette-neutral-700)]">This records that</p>
      <p className="max-w-full font-heading text-2xl font-semibold break-words sm:text-3xl">
        {certificate.holderName}
      </p>
      <Result certificate={certificate} />
      <p className="text-sm break-words">
        {`Issued ${formatManilaDate(certificate.issuedAt)} · Code ${certificate.code}`}
      </p>
      <section className="w-full max-w-prose border border-[var(--palette-neutral-300)] p-4 text-left text-sm">
        <h2 className="font-semibold">What this does not say</h2>
        <p className="text-[var(--palette-neutral-700)]">
          This is not a professional certification, and no company or school stands behind it.
          Nobody checked who did the work or if they had help. It does not predict a job offer.
        </p>
      </section>
      <p className="text-xs text-[var(--palette-neutral-700)]">
        How this is earned: see Certificates in the app.
      </p>
    </article>
  );
}
