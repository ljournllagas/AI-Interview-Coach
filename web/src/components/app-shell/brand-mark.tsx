import Link from "next/link";

export function BrandTile({ size = "sm" }: { size?: "sm" | "md" }) {
  const md = size === "md";

  return (
    <span
      aria-hidden
      className={`brand-mark grid shrink-0 place-items-center overflow-hidden rounded-field ${
        md ? "size-9" : "size-8"
      }`}
    >
      <span className={`flex items-center gap-[2px] ${md ? "h-3.5" : "h-3"}`}>
        <span
          className={`w-[2px] rounded-full bg-[var(--palette-neutral-950)]/80 ${
            md ? "[height:6px]" : "[height:5px]"
          }`}
        />
        <span
          className={`w-[2px] rounded-full bg-[var(--palette-neutral-950)] ${
            md ? "[height:13px]" : "[height:11px]"
          }`}
        />
        <span
          className={`w-[2px] rounded-full bg-[var(--palette-neutral-950)]/80 ${
            md ? "[height:8px]" : "[height:7px]"
          }`}
        />
      </span>
    </span>
  );
}

/** The brand lockup on the dark studio hero or the sign-in card. */
export function BrandLockup({ onDark = false }: { onDark?: boolean }) {
  return (
    <span className="flex items-center gap-2.5">
      <BrandTile size="md" />
      <span
        className={`font-heading text-sm font-semibold ${
          onDark ? "text-stage-text" : "text-text-primary"
        }`}
      >
        AI Interview Coach
      </span>
    </span>
  );
}

export function BrandMark({
  collapsed,
  onDark = false,
}: {
  collapsed: boolean;
  onDark?: boolean;
}) {
  return (
    <Link
      href="/"
      className={`flex min-h-11 items-center gap-2.5 rounded-field px-2 outline-none focus-visible:ring-2 focus-visible:ring-offset-2 ${
        onDark
          ? "text-stage-text focus-visible:ring-stage-mint-strong focus-visible:ring-offset-stage-from"
          : "text-text-primary focus-visible:ring-focus-ring focus-visible:ring-offset-background"
      }`}
      aria-label="AI Interview Coach - Dashboard"
    >
      <BrandTile />
      {!collapsed && (
        <span className="font-heading text-base font-semibold tracking-[-0.02em] whitespace-nowrap">
          AI Interview Coach
        </span>
      )}
    </Link>
  );
}
