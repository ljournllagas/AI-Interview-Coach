import type { LucideIcon } from "lucide-react";
import { ArrowUpRight } from "lucide-react";
import Link from "next/link";

import { cn } from "@/lib/utils";

export function StatCard({
  label,
  value,
  note,
  icon: Icon,
  href,
  size = "metric",
  className,
}: {
  label: string;
  value: string;
  note?: string;
  icon?: LucideIcon;
  href?: string;
  /** A phrase is not a numeral: it takes the smaller display size. */
  size?: "metric" | "text";
  /** Layout class for the grid item, so spans apply to links and plain cards alike. */
  className?: string;
}) {
  const interactive = Boolean(href);
  const card = (
    <div
      className={cn(
        "group relative flex h-full flex-col gap-4 overflow-hidden rounded-panel border border-border bg-surface p-5 shadow-[var(--shadow-low)]",
        interactive && "transition-colors group-hover:border-primary/35",
      )}
    >
      <div className="flex items-start justify-between gap-3">
        <p className="pt-1 text-xs leading-4 font-semibold tracking-[0.13em] text-text-muted uppercase">
          {label}
        </p>
        <span className="flex shrink-0 items-center gap-1.5">
          {Icon && (
            <span className="grid size-9 place-items-center rounded-field border border-primary/15 bg-primary-subtle text-primary">
              <Icon aria-hidden className="size-4" />
            </span>
          )}
          {interactive && (
            <ArrowUpRight
              aria-hidden
              className="size-4 text-text-muted transition-colors group-hover:text-primary"
            />
          )}
        </span>
      </div>
      <p
        className={cn(
          "metric leading-[0.95] font-semibold text-text-primary",
          size === "metric" ? "text-5xl" : "text-2xl leading-[1.12] tracking-[-0.03em]",
        )}
      >
        {value}
      </p>
      {note && <p className="mt-auto text-sm leading-relaxed text-text-secondary">{note}</p>}
    </div>
  );

  const content = href ? (
    <Link
      href={href}
      className="block h-full rounded-panel outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
    >
      {card}
    </Link>
  ) : (
    card
  );

  return className ? <div className={cn("min-w-0", className)}>{content}</div> : content;
}
