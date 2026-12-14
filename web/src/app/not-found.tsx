import { MapPinOff } from "lucide-react";
import Link from "next/link";
import { cookies } from "next/headers";

import { LinkButton } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { sessionCookie } from "@/lib/session";

export default async function NotFound() {
  // The recovery offer has to match the session, not guess: a signed-in reader is never told to sign in.
  const signedIn = (await cookies()).has(sessionCookie);

  return (
    <main className="flex min-h-screen flex-col items-center justify-center gap-8 px-6 py-16">
      <Link
        href="/"
        className="inline-flex min-h-11 items-center rounded-control px-1 font-heading text-sm font-semibold text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]"
      >
        AI Interview Coach
      </Link>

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
          <div className="flex flex-wrap items-center justify-center gap-2">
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
    </main>
  );
}
