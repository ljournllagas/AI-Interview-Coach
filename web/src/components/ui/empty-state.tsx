import type { LucideIcon } from "lucide-react";
import type { ReactNode } from "react";

import { cn } from "@/lib/utils";

export function EmptyState({
  icon: Icon,
  title,
  titleAs: Title = "h2",
  description,
  action,
  className,
}: {
  icon: LucideIcon;
  title: string;
  /** The standalone 404 has no other heading, so it promotes the title. */
  titleAs?: "h1" | "h2";
  description: string;
  action?: ReactNode;
  className?: string;
}) {
  return (
    <div
      className={cn(
        "flex flex-col items-center gap-3 rounded-[var(--radius-card)] border border-dashed border-border-strong bg-surface px-6 py-12 text-center",
        className,
      )}
    >
      <span className="relative grid size-11 place-items-center rounded-full border border-signal/30 bg-signal/10 text-primary">
        <span aria-hidden className="absolute inset-0 rounded-full bg-signal/20 blur-md" />
        <Icon aria-hidden className="relative size-5" />
      </span>
      <div className="flex flex-col gap-1">
        <Title className="font-heading text-base font-semibold text-text-primary">{title}</Title>
        <p className="max-w-md text-sm text-text-secondary">{description}</p>
      </div>
      {action}
    </div>
  );
}
