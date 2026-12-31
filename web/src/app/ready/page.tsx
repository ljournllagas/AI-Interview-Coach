import Link from "next/link";

import { BrandLockup } from "@/components/app-shell/brand-mark";
import { ReadyCheck } from "@/components/ready-check/ready-check";

export const metadata = { title: "Are you ready? - AI Interview Coach" };

// Outside (app): no session, no onboarding gate and no call to the API (F12 R1).
export default function ReadyPage() {
  return (
    <>
      <header className="sticky top-0 z-30 flex h-16 shrink-0 items-center border-b border-border/80 bg-background/85 px-4 backdrop-blur-xl lg:px-8">
        <Link
          href="/"
          prefetch={false}
          className="inline-flex min-h-11 w-fit items-center rounded-field px-1 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
        >
          <BrandLockup />
        </Link>
      </header>
      <main className="mx-auto flex w-full max-w-[640px] flex-1 flex-col gap-5 px-4 py-6 sm:px-6 md:py-8">
        <ReadyCheck />
      </main>
    </>
  );
}
