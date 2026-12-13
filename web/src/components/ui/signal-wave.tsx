import { cn } from "@/lib/utils";

/**
 * Deterministic bar heights so the server and client render the same strip.
 * A sine envelope over seeded noise reads as one breath instead of static.
 */
function heights(count: number, seed: number): number[] {
  let state = seed;

  return Array.from({ length: count }, (_, index) => {
    state = (state * 1664525 + 1013904223) % 4294967296;
    const noise = state / 4294967296;
    const envelope = Math.sin((Math.PI * (index + 1)) / (count + 1));

    return 16 + Math.round((noise * 0.5 + envelope * 0.5) * 84);
  });
}

/** The audio signature: a bar strip that breathes while the coach is listening. */
export function SignalWave({
  count = 40,
  seed = 7,
  active = false,
  className,
}: {
  count?: number;
  seed?: number;
  active?: boolean;
  className?: string;
}) {
  return (
    <div aria-hidden data-active={active} className={cn("wave-strip flex h-full w-full items-center", className)}>
      {heights(count, seed).map((height, index) => (
        <span
          key={index}
          className={cn("wave-bar h-full flex-1 rounded-full", active && "wave-bar-live")}
          style={{
            height: `${height}%`,
            animationDelay: `${(index % 9) * 90}ms`,
          }}
        />
      ))}
    </div>
  );
}
