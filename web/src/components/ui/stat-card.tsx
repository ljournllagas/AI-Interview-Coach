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
  className?: string;
}) {
  const interactive = Boolean(href);
  const card = (
    <div
      className={cn(
        "group relative flex h-full flex-col gap-3 overflow-hidden rounded-[var(--radius-card)] border border-border bg-surface p-4",
        interactive && "transition-colors group-hover:border-signal/40",
        "before:pointer-events-none before:absolute before:inset-x-0 before:top-0 before:h-px studio-rule",
        className,
      )}
    >
      <div className="flex items-center justify-between gap-2">
        <p className="min-h-9 text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
          {label}
        </p>
        <span className="flex shrink-0 items-center gap-1">
          {interactive && (
            <ArrowUpRight
              aria-hidden
              className="size-3.5 text-text-muted transition-colors group-hover:text-primary"
            />
          )}
          {Icon && (
            <span
              className={cn(
                "grid size-7 place-items-center rounded-[var(--radius-control)] border border-signal/25 bg-signal/10 text-primary dark:text-signal",
                interactive && "transition-colors group-hover:bg-signal/20",
              )}
            >
              <Icon aria-hidden className="size-3.5" />
            </span>
          )}
        </span>
      </div>
      <p
        className={cn(
          "metric leading-none font-semibold text-text-primary",
          size === "metric" ? "text-4xl" : "text-2xl leading-tight",
        )}
      >
        {value}
      </p>
      {note && <p className="mt-auto text-xs text-text-secondary">{note}</p>}
    </div>
  );

  if (!href) return card;

  return (
    <Link
      href={href}
      className="block rounded-[var(--radius-card)] outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
    >
      {card}
    </Link>
  );
}
