import Link from "next/link";

import { BrandLockup } from "@/components/app-shell/brand-mark";
import { getNotice, getVoiceNotice, noticeUpdatedLabel } from "@/lib/consent/notices";

const consentVersion = "2026-12-24-leaderboards";
const voiceConsentVersion = "2026-12-19-user-keys";
const notice = getNotice(consentVersion);
const voiceNotice = getVoiceNotice(voiceConsentVersion);

const sectionHeading = "font-heading text-base font-semibold text-text-primary";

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
            Who runs this app
          </h2>
          <p className="text-sm text-text-muted">Updated December 31, 2026</p>
        </div>
        <p>
          Ljourn Llagas runs AI Interview Coach and decides how it uses your personal data. For a
          question or a request about your data, write to{" "}
          <a
            href="mailto:ljournllagas@gmail.com"
            className="tap-link font-medium text-primary hover:underline"
          >
            ljournllagas@gmail.com
          </a>
          .
        </p>

        <h3 className={sectionHeading}>What the app keeps</h3>
        <p>The app uses this data to run your account, your practice and your feedback:</p>
        <ul className="flex list-disc flex-col gap-2 pl-5">
          <li>Account: your Google email address, name and account ID, and when you last signed in.</li>
          <li>
            Profile and documents: your Developer Profile, resumes, job descriptions and the analysis
            of them.
          </li>
          <li>
            Practice: interviews, transcripts, reports, answers, code, study notes, interview dates,
            records of real interviews, project ticks and notes, and progress.
          </li>
          <li>
            Settings: your choices, consents and leaderboard data, and your Gemini API key in
            encrypted form.
          </li>
          <li>
            Certificates and Knowledge Check: your attempts with their answers, each certificate of
            practice and the name that you type on it. The app sends nothing of them to Google
            Gemini.
          </li>
          <li>Records of AI requests without their content, and of deletions.</li>
        </ul>
        <p>
          Cloudflare, Google Cloud and Neon host the app and its data. AI features also send content
          to Google Gemini, as the next section explains.
        </p>

        <h3 className={sectionHeading}>How long the app keeps it</h3>
        <p>
          The app keeps your data until you delete it. It does not delete inactive accounts. When you
          delete something, the app removes it from its database and file storage at once. A backup
          can still hold a copy for up to 30 days.
        </p>
        <p>
          After a deletion, the app keeps a record with internal IDs only, so that a restored backup
          cannot bring your data back. It also keeps a log entry of the deletion for 90 days.
        </p>

        <h3 className={sectionHeading}>Your rights</h3>
        <p>Under the Philippine Data Privacy Act, you have these rights, among others:</p>
        <ul className="flex list-disc flex-col gap-2 pl-5">
          <li>
            Get a copy: select Export my data under{" "}
            <Link href="/settings#account" className="tap-link font-medium text-primary hover:underline">
              Settings · Account
            </Link>
            . The file has the text of your resumes, not the original files.
          </li>
          <li>
            Correct it: edit your profile in Settings, or write to the address above about data that
            you cannot change yourself.
          </li>
          <li>
            Delete it: delete single items, all your data or your account. Delete all data keeps your
            sign-in account and some leaderboard records. Deleting your account removes those too.
          </li>
          <li>
            Object or withdraw consent: turn off AI features, voice or leaderboards in Settings, or
            write to the address above.
          </li>
          <li>
            Complain: you can lodge a complaint with the{" "}
            <a
              href="https://privacy.gov.ph/"
              target="_blank"
              rel="noreferrer noopener"
              className="tap-link font-medium text-primary hover:underline"
            >
              National Privacy Commission
            </a>
            .
          </li>
        </ul>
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

