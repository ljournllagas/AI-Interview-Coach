import Link from "next/link";

function BrandTile({ size = "sm" }: { size?: "sm" | "md" }) {
  const md = size === "md";

  return (
    <span
      aria-hidden
      className={`brand-mark grid shrink-0 place-items-center overflow-hidden rounded-[10px] ${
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
          onDark ? "text-[var(--palette-neutral-50)]" : "text-text-primary"
        }`}
      >
        AI Interview Coach
      </span>
    </span>
  );
}

export function BrandMark({ collapsed }: { collapsed: boolean }) {
  return (
    <Link
      href="/"
      className="flex min-h-11 items-center gap-2.5 rounded-control px-2 text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-focus-ring"
      aria-label="AI Interview Coach - Dashboard"
    >
      <BrandTile />
      {!collapsed && (
        <span className="font-heading text-sm font-semibold whitespace-nowrap">
          AI Interview Coach
        </span>
      )}
    </Link>
  );
}
