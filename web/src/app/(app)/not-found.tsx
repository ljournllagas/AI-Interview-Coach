import { MapPinOff } from "lucide-react";
import Link from "next/link";

import { LinkButton } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeader } from "@/components/ui/page-header";

export default function AppNotFound() {
  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Page not found"
        description="The link may be stale, or the interview or document it pointed at was deleted."
      />

      <EmptyState
        icon={MapPinOff}
        title="Nothing lives at this address"
        description="Interview and document links stop working once the record behind them is gone. Your history and new sessions are one click away."
        action={
          <div className="flex flex-wrap items-center justify-center gap-2">
            <LinkButton href="/interviews">Back to interview history</LinkButton>
            <LinkButton href="/interviews/new" variant="outline">
              Start a new interview
            </LinkButton>
          </div>
        }
      />

      <p className="text-center text-sm text-text-secondary">
        Looking for something else?{" "}
        <Link href="/" className="tap-link font-medium text-primary hover:underline">
          Go to the dashboard
        </Link>
      </p>
    </div>
  );
}
