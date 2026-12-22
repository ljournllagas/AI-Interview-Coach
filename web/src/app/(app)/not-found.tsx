import { MapPinOff } from "lucide-react";

import { LinkButton } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";

export default function AppNotFound() {
  return (
    <EmptyState
      icon={MapPinOff}
      titleAs="h1"
      title="This page doesn't exist"
      description="The page you asked for was moved, deleted or never existed. Your dashboard, study workspaces and practice history are still here."
      action={
        <div className="flex flex-wrap items-center justify-center gap-2">
          <LinkButton href="/">Go to the dashboard</LinkButton>
          <LinkButton href="/interviews" variant="outline">
            Interview history
          </LinkButton>
          <LinkButton href="/study" variant="outline">
            Study
          </LinkButton>
        </div>
      }
    />
  );
}
