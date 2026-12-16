import { MapPinOff } from "lucide-react";
import Link from "next/link";
import { cookies } from "next/headers";

import { BrandLockup } from "@/components/app-shell/brand-mark";
import { LinkButton } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { sessionCookie } from "@/lib/session";

export default async function NotFound() {
  // The recovery offer has to match the session, not guess: a signed-in reader is never told to sign in.
  const signedIn = (await cookies()).has(sessionCookie);

  return (
    <main className="relative flex min-h-screen flex-col overflow-hidden px-5 py-6 sm:px-8 sm:py-7">
      <div
        aria-hidden
        className="studio-page-glow pointer-events-none absolute inset-0 -z-10"
      />
      <div
        aria-hidden
        className="paper-dots pointer-events-none absolute inset-0 -z-10 opacity-40 [mask-image:radial-gradient(60%_55%_at_50%_45%,black,transparent)]"
      />
      <Link
        href="/"
        className="inline-flex min-h-11 w-fit items-center rounded-field px-1 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
      >
        <BrandLockup />
      </Link>

      <div className="flex flex-1 items-center justify-center py-10">
        <EmptyState
          icon={MapPinOff}
          titleAs="h1"
          title="This page doesn't exist"
          description={
            signedIn
              ? "The address may be mistyped, or a link that used to work has expired. Your interviews and reports are still in your workspace."
              : "The address may be mistyped, or a link that used to work has expired. Sign in to pick up your interviews and reports."
          }
          className="w-full max-w-xl"
          action={
            <div className="flex flex-wrap items-center justify-center gap-2.5">
              <LinkButton href="/">Go to the dashboard</LinkButton>
              {signedIn ? (
                <LinkButton href="/interviews" variant="outline">
                  Interview history
                </LinkButton>
              ) : (
                <LinkButton href="/signin" variant="outline">
                  Sign in
                </LinkButton>
              )}
            </div>
          }
        />
      </div>
    </main>
  );
}
