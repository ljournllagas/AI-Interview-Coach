import type { LucideIcon } from "lucide-react";
import type { ReactNode, Ref } from "react";

import { cn } from "@/lib/utils";

export function EmptyState({
  icon: Icon,
  title,
  titleAs: Title = "h2",
  titleRef,
  titleTabIndex,
  titleClassName,
  description,
  action,
  className,
}: {
  icon: LucideIcon;
  title: string;
  /** The standalone 404 has no other heading, so it promotes the title. */
  titleAs?: "h1" | "h2";
  titleRef?: Ref<HTMLHeadingElement>;
  titleTabIndex?: number;
  titleClassName?: string;
  description: string;
  action?: ReactNode;
  className?: string;
}) {
  return (
    <div
      className={cn(
        "relative isolate flex flex-col items-center gap-4 overflow-hidden rounded-panel border border-border bg-surface px-6 py-14 text-center shadow-[var(--shadow-low)]",
        className,
      )}
    >
      <div
        aria-hidden
        className="paper-dots pointer-events-none absolute inset-0 -z-10 opacity-50 [mask-image:radial-gradient(60%_65%_at_50%_35%,black,transparent)]"
      />
      <span className="relative grid size-14 place-items-center rounded-tile border border-primary/20 bg-primary-subtle text-primary shadow-[0_14px_28px_-18px_var(--color-primary)]">
        <span
          aria-hidden
          className="absolute -inset-2 -z-10 rounded-modal bg-primary/10 blur-lg"
        />
        <Icon aria-hidden className="size-6" />
      </span>
      <div className="flex flex-col items-center gap-1.5">
        <Title
          ref={titleRef}
          tabIndex={titleTabIndex}
          className={cn(
            "font-heading font-semibold tracking-[-0.03em] text-text-primary",
            Title === "h1" ? "text-2xl sm:text-3xl" : "text-xl",
            titleClassName,
          )}
        >
          {title}
        </Title>
        <p className="max-w-md text-sm leading-relaxed text-text-secondary">{description}</p>
      </div>
      {action && <div className="mt-1 flex flex-wrap items-center justify-center gap-2.5">{action}</div>}
    </div>
  );
}
