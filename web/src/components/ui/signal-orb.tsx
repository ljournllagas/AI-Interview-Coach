import { cn } from "@/lib/utils";

import { SignalWave } from "./signal-wave";

/**
 * The rehearsal orb: a lit halo behind a listening waveform.
 * Decorative — every screen that shows it also states its state in text.
 */
export function SignalOrb({
  live = false,
  className,
}: {
  live?: boolean;
  className?: string;
}) {
  return (
    <div
      aria-hidden
      data-live={live}
      className={cn("orb relative grid aspect-square place-items-center", className)}
    >
      <span className="orb-halo absolute inset-0 rounded-full" />
      <span className="absolute inset-[17%] rounded-full border border-signal/25" />
      <span className="orb-spin absolute inset-[27%] rounded-full border border-dashed border-signal/30" />
      <span className="absolute inset-[38%] rounded-full bg-signal/10 blur-xl" />
      <span className="block h-[26%] w-[54%]">
        <SignalWave count={7} seed={11} active={live} className="gap-[5px]" />
      </span>
    </div>
  );
}
