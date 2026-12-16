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
  tone = "default",
  className,
}: {
  value: number;
  max?: number;
  label: string;
  caption?: string;
  size?: number;
  /** Stage surfaces stay dark in both themes, so the ring swaps to stage tokens. */
  tone?: "default" | "stage";
  className?: string;
}) {
  const clamped = Math.max(0, Math.min(max, value));
  const percent = (clamped / max) * 100;
  const compact = size < 90;
  const onStage = tone === "stage";
  const track = onStage
    ? "color-mix(in srgb, white 16%, transparent)"
    : "var(--color-border-strong)";

  return (
    <div
      role="img"
      aria-label={`${label}: ${clamped.toFixed(1)} out of ${max}`}
      className={cn("relative grid shrink-0 place-items-center rounded-full", className)}
      style={{
        width: size,
        height: size,
        background: `conic-gradient(from -90deg, var(--wave-from) 0%, var(--signal) ${percent * 0.6}%, var(--wave-to) ${percent}%, ${track} ${percent}% 100%)`,
        boxShadow: "0 0 32px -12px color-mix(in srgb, var(--signal) 70%, transparent)",
      }}
    >
      <div
        className={cn(
          "absolute rounded-full",
          onStage ? "bg-stage-card-raised" : "bg-surface-raised",
          compact ? "inset-[5px]" : "inset-[7px]",
        )}
      />
      <div aria-hidden className="relative flex flex-col items-center leading-none">
        <span
          className={cn(
            "metric font-semibold",
            onStage ? "text-white" : "text-text-primary",
            compact ? "text-xl" : "text-3xl",
          )}
        >
          {clamped.toFixed(1)}
        </span>
        {!compact && (
          <span
            className={cn(
              "mt-1 text-xs font-medium tracking-[0.14em] uppercase",
              onStage ? "text-stage-muted" : "text-text-muted",
            )}
          >
            {caption ?? `/ ${max}`}
          </span>
        )}
      </div>
    </div>
  );
}
