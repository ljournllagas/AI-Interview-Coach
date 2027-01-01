"use client";

import { useEffect, useRef } from "react";

import { takeArrival } from "@/lib/arrival";

/** The certificate heading. It takes the focus when the app opens the page after "Create my certificate". */
export function CertificateHeading({ path }: { path: string }) {
  const ref = useRef<HTMLHeadingElement>(null);

  useEffect(() => {
    if (takeArrival(path)) ref.current?.focus();
  }, [path]);

  return (
    <h1
      ref={ref}
      tabIndex={-1}
      className="rounded-sm font-heading text-3xl font-semibold tracking-[-0.035em] text-[var(--palette-mint-800)] outline-none focus-visible:ring-2 focus-visible:ring-[var(--palette-mint-700)] focus-visible:ring-offset-4 focus-visible:ring-offset-[var(--palette-neutral-0)] sm:text-4xl"
    >
      Certificate of practice
    </h1>
  );
}
