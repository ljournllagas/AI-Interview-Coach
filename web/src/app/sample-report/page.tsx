import { cookies } from "next/headers";
import Link from "next/link";

import { BrandLockup } from "@/components/app-shell/brand-mark";
import { SampleReport } from "@/components/sample-report/sample-report";
import { LinkButton } from "@/components/ui/button";
import { addKeyHref } from "@/lib/ai/key-state";
import { sessionCookie } from "@/lib/session";

export const metadata = {
  title: "Sample report - AI Interview Coach",
};

type SampleReportPageProps = {
  searchParams: Promise<Record<string, string | string[] | undefined>>;
};

// Public, and it calls no API: only the presence of the session cookie picks the closing action.
export default async function SampleReportPage({ searchParams }: SampleReportPageProps) {
  const signedIn = (await cookies()).has(sessionCookie);
  const { from, step } = await searchParams;
  const action = !signedIn
    ? { href: "/signin", label: "Continue with Google" }
    : from === "key"
      ? { href: addKeyHref(step === "onboarding"), label: "Add Gemini API key" }
      : { href: "/interviews/new", label: "Start an interview" };

  return (
    <div className="flex min-h-screen flex-col">
      <header className="sticky top-0 z-30 flex h-16 shrink-0 items-center border-b border-border/80 bg-background/85 px-4 backdrop-blur-xl lg:px-8">
        <Link
          href="/"
          prefetch={false}
          className="inline-flex min-h-11 w-fit items-center rounded-field px-1 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
        >
          <BrandLockup />
        </Link>
      </header>

      <main className="relative mx-auto flex w-full max-w-[1280px] flex-1 flex-col gap-5 px-4 py-6 sm:px-6 md:px-8 md:py-8 lg:px-10 lg:py-9">
        <div className="flex flex-col gap-2.5">
          <h1 className="font-heading text-3xl leading-[1.04] font-semibold tracking-[-0.04em] text-text-primary sm:text-4xl">
            Sample report
          </h1>
          <p className="w-fit rounded-field border border-info/30 bg-info/5 px-3 py-2 text-sm text-text-primary">
            Sample report. The person and the answers are not real.
          </p>
        </div>

        <SampleReport />

        <div data-print-hide className="flex justify-center border-t border-border pt-5">
          <LinkButton href={action.href} prefetch={false}>
            {action.label}
          </LinkButton>
        </div>
      </main>
    </div>
  );
}
