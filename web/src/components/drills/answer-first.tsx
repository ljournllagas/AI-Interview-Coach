import type { ReactNode } from "react";

/** A long prompt can push the answer box off the first screen. At xl the link shows on focus only. */
export function SkipToAnswer({ targetId }: { targetId: string }) {
  return (
    <a
      href={`#${targetId}`}
      onClick={(event) => {
        event.preventDefault();
        const answer = document.getElementById(targetId);
        answer?.scrollIntoView?.({ block: "start" });
        answer?.focus({ preventScroll: true });
      }}
      className="-my-3 inline-flex min-h-11 w-fit items-center rounded-field text-sm font-medium text-primary underline-offset-4 outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background xl:not-focus:sr-only"
    >
      Skip to answer
    </a>
  );
}

/**
 * Keeps the reveal button (marked `data-reveal`) on screen until it is used. It must be a direct
 * child of CardContent to stick. While another control of the card has focus it stays in its own
 * place, so it never covers the answer box being typed in.
 */
export function RevealRow({ children }: { children: ReactNode }) {
  return (
    <div className="sticky bottom-0 z-10 -mx-(--card-spacing) -my-2 border-t border-border bg-card px-(--card-spacing) py-2 group-has-[:is(a,button,textarea):focus:not([data-reveal])]/card:static">
      {children}
    </div>
  );
}
