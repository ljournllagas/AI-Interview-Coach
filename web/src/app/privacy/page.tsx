import Link from "next/link";

import { BrandLockup } from "@/components/app-shell/brand-mark";
import { getNotice, getVoiceNotice, noticeUpdatedLabel } from "@/lib/consent/notices";

const consentVersion = "2026-12-24-leaderboards";
const voiceConsentVersion = "2026-12-19-user-keys";
const notice = getNotice(consentVersion);
const voiceNotice = getVoiceNotice(voiceConsentVersion);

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
        <h1 className="font-heading text-4xl leading-[1.04] font-semibold tracking-[-0.04em] text-text-primary sm:text-4xl">
          Privacy &amp; data use
        </h1>
        <p className="text-sm text-text-muted">
          AI features and voice sessions have separate notices and consent versions.
        </p>
      </div>

      <div className="flex flex-col gap-4 rounded-panel border border-border bg-surface p-5 text-base leading-relaxed text-text-secondary shadow-[var(--shadow-low)] sm:p-7">
        <div className="flex flex-col gap-1">
          <h2 className="font-heading text-xl font-semibold tracking-[-0.03em] text-text-primary">
            {notice?.heading ?? "AI Consent"}
          </h2>
          <p className="text-sm text-text-muted">
            Updated {noticeUpdatedLabel(consentVersion)}
          </p>
        </div>
        {(notice?.paragraphs ?? []).map((paragraph) => (
          <p key={paragraph}>{paragraph}</p>
        ))}
        <p>
          Transcripts are stored as text. The app stores only the text transcript and does not
          retain audio recordings; while session resumption is enabled, Google may temporarily keep
          Live session context, including audio prompts and model outputs, on its systems. You can
          delete every interview, job description, resume and setting from{" "}
          <Link href="/settings" className="tap-link font-medium text-primary hover:underline">
            Settings
          </Link>
          .
        </p>
        <p>
          Leaderboards are optional, and nobody sees you there until you turn them on. Other
          signed-in users can see these details of a leaderboard member: Leaderboard Name, the
          Career Profiles where you are visible, points, tier and rank, counts of counted coding
          passes and interviews, the month you joined, and the number of kudos you received this
          week. Your points can reveal an interview score and its target level. They see your email
          or Google name only if you choose it as your Leaderboard Name. A member that you challenge
          sees your Leaderboard Name and the challenge. You can hide yourself in Settings.
        </p>
      </div>

      <div
        id="voice"
        className="flex scroll-mt-8 flex-col gap-4 rounded-panel border border-border bg-surface p-5 text-base leading-relaxed text-text-secondary shadow-[var(--shadow-low)] sm:p-7"
      >
        <div className="flex flex-col gap-1">
          <h2 className="font-heading text-xl font-semibold tracking-[-0.03em] text-text-primary">
            {voiceNotice?.heading ?? "Voice sessions"}
          </h2>
          <p className="text-sm text-text-muted">
            Updated {noticeUpdatedLabel(voiceConsentVersion)}
          </p>
        </div>
        {(voiceNotice?.paragraphs ?? []).map((paragraph) => (
          <p key={paragraph}>{paragraph}</p>
        ))}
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

