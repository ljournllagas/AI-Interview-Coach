import { ExternalLink } from "lucide-react";

import { GEMINI_KEY_URL } from "@/lib/ai/key-state";

/**
 * How to get a key, for someone who has never made one. The steps follow Google's own page
 * (aistudio.google.com/docs/api-key): the first visit makes a key after the terms are accepted.
 * No example prefix in the input: Google changed the format, and an old example makes a good key look wrong.
 */
export function GeminiKeySteps({ submitLabel, inSettings = false }: { submitLabel: string; inSettings?: boolean }) {
  return (
    <section
      aria-label="How to get a key"
      className="flex flex-col gap-3 rounded-tile border border-border bg-background/50 p-4 text-sm leading-relaxed text-text-secondary"
    >
      <div className="flex flex-col gap-1">
        <p className="font-medium text-text-primary">New to this? Get a free key in 4 steps</p>
        <p>
          The AI interviewer runs on Google Gemini. A key is a private code that lets this app use Gemini
          through your own Google account. Google&apos;s free tier needs no card and has usage limits.
        </p>
      </div>
      <ol className="flex list-decimal flex-col gap-1.5 pl-5 marker:font-medium marker:text-text-primary">
        <li>
          Open Google AI Studio and sign in with your Google account.
          <a
            href={GEMINI_KEY_URL}
            target="_blank"
            rel="noreferrer noopener"
            className="tap-link flex min-h-11 w-fit items-center gap-1 font-medium text-primary underline-offset-2 hover:underline focus-visible:rounded focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--color-focus-ring)]"
          >
            Get a Gemini API key
            <ExternalLink aria-hidden className="size-3.5" />
          </a>
        </li>
        <li>If Google shows its terms, read and accept them. Google then makes your first key.</li>
        <li>
          Copy the key from the <span className="font-medium text-text-primary">API Keys</span> page. If the list is
          empty, press <span className="font-medium text-text-primary">Create API key</span> first.
        </li>
        <li>
          Come back here, paste the key and press{" "}
          <span className="font-medium text-text-primary">{submitLabel}</span>.
        </li>
      </ol>
      <p>
        Keep your key private, like a password. Some Google accounts don&apos;t get the free tier. If Google asks
        you to set up billing, you can {inSettings ? "stay" : "continue"} in limited mode instead.
      </p>
    </section>
  );
}
