import Link from "next/link";

import { getNotice } from "@/lib/consent/notices";

const consentVersion = "2026-12-10";
const notice = getNotice(consentVersion);

export const metadata = {
  title: "Privacy & data use — AI Interview Coach",
};

export default function PrivacyPage() {
  return (
    <main className="mx-auto flex min-h-screen w-full max-w-2xl flex-col gap-6 px-6 py-12">
      <Link
        href="/"
        className="tap-link inline-flex min-h-11 items-center self-start text-sm font-medium text-primary hover:underline"
      >
        ← AI Interview Coach
      </Link>

      <div className="flex flex-col gap-2">
        <p className="text-xs font-semibold tracking-[0.08em] text-text-muted uppercase">
          Privacy &amp; data use
        </p>
        <h1 className="font-heading text-3xl leading-tight font-semibold text-text-primary">
          {notice?.heading ?? "AI Consent"}
        </h1>
        <p className="text-xs text-text-muted">Consent version {consentVersion}</p>
      </div>

      <div className="flex flex-col gap-4 rounded-[var(--radius-card)] border border-border bg-surface p-5 text-text-secondary">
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
          Settings → Privacy &amp; AI
        </Link>
        .
      </p>
    </main>
  );
}
