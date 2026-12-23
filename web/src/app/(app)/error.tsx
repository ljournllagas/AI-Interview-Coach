"use client";

import { TriangleAlert } from "lucide-react";
import { useEffect } from "react";

import { Button, LinkButton } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { PageHeader } from "@/components/ui/page-header";

export default function AppError({
  error,
  retry,
}: {
  error: Error & { digest?: string };
  retry: () => void;
}) {
  useEffect(() => {
    console.error(error);
  }, [error]);

  return (
    <div data-app-state="error" className="flex flex-col gap-6">
      <PageHeader
        title="Something went wrong"
        description="This screen couldn't load. Your saved interviews, documents and settings are unaffected."
      />

      <EmptyState
        icon={TriangleAlert}
        title="The screen didn't finish loading"
        description="Trying again usually resolves a dropped connection. If it keeps failing, the dashboard and interview history still work."
        action={
          <div className="flex flex-wrap items-center justify-center gap-2">
            <Button onClick={() => retry()}>Try again</Button>
            <LinkButton href="/" variant="outline">
              Go to the dashboard
            </LinkButton>
          </div>
        }
      />

      {error.digest && (
        <p className="text-center text-xs text-text-muted">Reference: {error.digest}</p>
      )}
    </div>
  );
}
