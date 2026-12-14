import { MapPinOff } from "lucide-react";

import { LinkButton } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";

export default function AppNotFound() {
  return (
    <EmptyState
      icon={MapPinOff}
      titleAs="h1"
      title="This page doesn't exist"
      description="The interview or document this link pointed at was deleted or never existed. Your history and new sessions are one click away."
      action={
        <div className="flex flex-wrap items-center justify-center gap-2">
          <LinkButton href="/interviews">Back to interview history</LinkButton>
          <LinkButton href="/interviews/new" variant="outline">
            Start a new interview
          </LinkButton>
        </div>
      }
    />
  );
}
