import type { ReactNode } from "react";

import { cn } from "@/lib/utils";

export type Tone = "neutral" | "success" | "warning" | "danger" | "info" | "primary";

const tones: Record<Tone, string> = {
  neutral: "border-border bg-surface text-text-secondary",
  success: "border-success/30 bg-success/10 text-success",
  warning: "border-warning/30 bg-warning/10 text-warning",
  danger: "border-danger/30 bg-danger/10 text-danger",
  info: "border-info/30 bg-info/10 text-info",
  primary: "border-primary/30 bg-primary-subtle text-primary",
};

const dots: Record<Tone, string> = {
  neutral: "bg-text-muted",
  success: "bg-success shadow-[0_0_8px_var(--color-success)]",
  warning: "bg-warning shadow-[0_0_8px_var(--color-warning)]",
  danger: "bg-danger shadow-[0_0_8px_var(--color-danger)]",
  info: "bg-info shadow-[0_0_8px_var(--color-info)]",
  primary: "bg-primary shadow-[0_0_8px_var(--color-primary)]",
};

/** Status is always text plus a shape mark, never colour alone. */
export function StatusPill({
  tone = "neutral",
  children,
  className,
}: {
  tone?: Tone;
  children: ReactNode;
  className?: string;
}) {
  return (
    <span
      className={cn(
        "inline-flex items-center gap-1.5 rounded-[var(--radius-pill)] border px-2.5 py-0.5 text-xs font-medium whitespace-nowrap",
        tones[tone],
        className,
      )}
    >
      <span aria-hidden className={cn("size-1.5 rounded-full", dots[tone])} />
      {children}
    </span>
  );
}
