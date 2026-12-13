import { cn } from "@/lib/utils";

/**
 * A score as a signal ring. The number stays real text for screen readers and zoom;
 * the ring is decoration that repeats it visually.
 */
export function ScoreRing({
  value,
  max = 10,
  label,
  caption,
  size = 128,
  className,
}: {
  value: number;
  max?: number;
  label: string;
  caption?: string;
  size?: number;
  className?: string;
}) {
  const clamped = Math.max(0, Math.min(max, value));
  const percent = (clamped / max) * 100;

  return (
    <div
      role="img"
      aria-label={`${label}: ${clamped.toFixed(1)} out of ${max}`}
      className={cn("relative grid shrink-0 place-items-center rounded-full", className)}
      style={{
        width: size,
        height: size,
        background: `conic-gradient(from -90deg, var(--wave-from) 0%, var(--signal) ${percent * 0.6}%, var(--wave-to) ${percent}%, var(--color-border-strong) ${percent}% 100%)`,
        boxShadow: "0 0 32px -12px color-mix(in srgb, var(--signal) 70%, transparent)",
      }}
    >
      <div className="absolute inset-[7px] rounded-full bg-surface-raised" />
      <div aria-hidden className="relative flex flex-col items-center leading-none">
        <span className="metric text-3xl font-semibold text-text-primary">
          {clamped.toFixed(1)}
        </span>
        <span className="mt-1 text-xs font-medium tracking-[0.14em] text-text-muted uppercase">
          {caption ?? `/ ${max}`}
        </span>
      </div>
    </div>
  );
}
