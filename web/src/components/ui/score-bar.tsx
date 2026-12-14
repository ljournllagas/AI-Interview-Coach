import { cn } from "@/lib/utils";

/** The one metric bar: a 0–max fill with an optional target marker. */
export function ScoreBar({
  value,
  max = 10,
  target,
  className,
}: {
  value: number;
  max?: number;
  target?: number;
  className?: string;
}) {
  const width = Math.max(0, Math.min(100, (value / max) * 100));
  const targetLeft =
    target === undefined ? undefined : Math.max(0, Math.min(100, (target / max) * 100));

  return (
    <div
      aria-hidden
      className={cn("relative h-2 w-full rounded-full bg-border-strong", className)}
    >
      <div
        className="h-full origin-left rounded-full transition-transform duration-500 ease-out"
        style={{
          transform: `scaleX(${width / 100})`,
          background: "linear-gradient(90deg, var(--wave-from), var(--wave-to))",
          boxShadow: "inset 0 1px 0 rgba(255,255,255,0.35)",
        }}
      />
      {targetLeft !== undefined && (
        <span
          className="absolute -top-1 h-[calc(100%+8px)] w-0.5 rounded-full bg-text-primary/70"
          style={{ left: `${targetLeft}%` }}
        />
      )}
    </div>
  );
}
