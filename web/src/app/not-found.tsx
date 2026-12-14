import { MapPinOff } from "lucide-react";
import Link from "next/link";

import { buttonVariants } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";

export default function NotFound() {
  return (
    <main className="flex min-h-screen flex-col items-center justify-center gap-8 px-6 py-16">
      <Link
        href="/"
        className="rounded-control px-1 font-heading text-sm font-semibold text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]"
      >
        AI Interview Coach
      </Link>

      <EmptyState
        icon={MapPinOff}
        title="This page doesn't exist"
        description="The address may be mistyped, or a link that used to work has expired. Sign in to pick up your interviews and reports."
        className="w-full max-w-xl"
        action={
          <div className="flex flex-wrap items-center justify-center gap-2">
            <Link href="/" className={buttonVariants()}>
              Go to the dashboard
            </Link>
            <Link href="/signin" className={buttonVariants({ variant: "outline" })}>
              Sign in
            </Link>
          </div>
        }
      />
    </main>
  );
}
