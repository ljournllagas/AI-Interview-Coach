import type { LucideIcon } from "lucide-react";

import { cn } from "@/lib/utils";

export function StatCard({
  label,
  value,
  note,
  icon: Icon,
  className,
}: {
  label: string;
  value: string;
  note?: string;
  icon?: LucideIcon;
  className?: string;
}) {
  return (
    <div
      className={cn(
        "group relative flex flex-col gap-3 overflow-hidden rounded-[var(--radius-card)] border border-border bg-surface p-4",
        "before:pointer-events-none before:absolute before:inset-x-0 before:top-0 before:h-px before:bg-gradient-to-r before:from-transparent before:via-signal/50 before:to-transparent",
        className,
      )}
    >
      <div className="flex items-center justify-between gap-2">
        <p className="min-h-9 text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
          {label}
        </p>
        {Icon && (
          <span className="grid size-7 place-items-center rounded-[9px] border border-signal/25 bg-signal/10 text-primary transition-colors group-hover:bg-signal/20 dark:text-signal">
            <Icon aria-hidden className="size-3.5" />
          </span>
        )}
      </div>
      <p className="metric text-4xl leading-none font-semibold text-text-primary">{value}</p>
      {note && <p className="mt-auto text-xs text-text-secondary">{note}</p>}
    </div>
  );
}
