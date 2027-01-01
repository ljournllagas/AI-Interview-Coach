import Link from "next/link";
import { useId } from "react";

import { certificateTitle } from "@/lib/certificates/texts";
import type { CertificateView } from "@/lib/certificates/types";

export function CertificateList({ certificates }: { certificates: CertificateView[] }) {
  const id = useId();

  return (
    <ul className="flex flex-col">
      {certificates.map((certificate) => (
        <li
          key={certificate.id}
          className="flex flex-wrap items-center justify-between gap-x-3 border-t border-border first:border-t-0"
        >
          <span id={`${id}-${certificate.id}`} className="min-w-0 font-medium break-words text-text-primary">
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
  );
}
