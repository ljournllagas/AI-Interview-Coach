import Link from "next/link";

import { getNotice } from "@/lib/consent/notices";

const notice = getNotice("2026-12-10");

export const metadata = {
  title: "Privacy & data use — AI Interview Coach",
};

export default function PrivacyPage() {
  return (
    <main className="mx-auto flex min-h-screen w-full max-w-2xl flex-col gap-6 px-6 py-12">
      <Link href="/" className="text-sm font-medium text-primary hover:underline">
        ← AI Interview Coach
      </Link>

      <div className="flex flex-col gap-2">
        <p className="text-xs font-semibold tracking-[0.08em] text-text-muted uppercase">
          Privacy &amp; data use
        </p>
        <h1 className="font-heading text-3xl leading-tight font-semibold text-text-primary">
          {notice?.heading ?? "AI Consent"}
        </h1>
      </div>

      <div className="flex flex-col gap-4 text-text-secondary">
        {(notice?.paragraphs ?? []).map((paragraph) => (
          <p key={paragraph}>{paragraph}</p>
        ))}
        <p>
          Transcripts are stored as text. Audio recordings are never retained. You can delete every
          interview, job description, resume and setting from Settings.
        </p>
      </div>
    </main>
  );
}
