import Link from "next/link";

import { BrandLockup } from "@/components/app-shell/brand-mark";
import { getNotice } from "@/lib/consent/notices";

const consentVersion = "2026-12-10";
const notice = getNotice(consentVersion);

export const metadata = {
  title: "Privacy & data use - AI Interview Coach",
};

export default function PrivacyPage() {
  return (
    <main className="relative mx-auto flex min-h-screen w-full max-w-3xl flex-col gap-8 overflow-hidden px-5 py-7 sm:px-8 sm:py-10">
      <div
        aria-hidden
        className="studio-page-glow pointer-events-none absolute inset-0 -z-10"
      />
      <Link
        href="/"
        className="inline-flex min-h-11 w-fit items-center rounded-field px-1 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
      >
        <BrandLockup />
      </Link>

      <div className="flex flex-col gap-2.5">
        <p className="eyebrow flex items-center gap-2 text-text-muted">
          <span aria-hidden className="size-1.5 rounded-full bg-signal" />
          Privacy &amp; data use
        </p>
        <h1 className="font-heading text-4xl leading-[1.04] font-semibold tracking-[-0.04em] text-text-primary sm:text-4xl">
          Privacy &amp; data use
        </h1>
        <p className="text-sm text-text-muted">
          {notice?.heading ?? "AI Consent"} · notice version {consentVersion}
        </p>
      </div>

      <div className="flex flex-col gap-4 rounded-panel border border-border bg-surface p-5 text-base leading-relaxed text-text-secondary shadow-[var(--shadow-low)] sm:p-7">
        <h2 className="font-heading text-xl font-semibold tracking-[-0.03em] text-text-primary">
          {notice?.heading ?? "AI Consent"}
        </h2>
        {(notice?.paragraphs ?? []).map((paragraph) => (
          <p key={paragraph}>{paragraph}</p>
        ))}
        <p>
          Transcripts are stored as text. Audio recordings are never retained. You can delete every
          interview, job description, resume and setting from{" "}
          <Link href="/settings" className="tap-link font-medium text-primary hover:underline">
            Settings
          </Link>
          .
        </p>
      </div>

      <p className="text-sm text-text-muted">
        Change what the AI sees, or withdraw consent, in{" "}
        <Link href="/settings#privacy" className="tap-link font-medium text-primary hover:underline">
          Settings · Privacy &amp; AI
        </Link>
        .
      </p>
    </main>
  );
}
