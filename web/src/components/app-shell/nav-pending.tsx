"use client";

import { useLinkStatus } from "next/link";
import { useEffect } from "react";

import { beginNavPending } from "@/lib/nav-pending";
import { cn } from "@/lib/utils";

/**
 * A nav item acknowledges the click while its route loads; without it a slow
 * client navigation leaves the previous page looking settled.
 */
export function NavPending() {
  const { pending } = useLinkStatus();

  // The header owns the visible signal; the link hands its pending state to it.
  useEffect(() => {
    if (!pending) return;

    return beginNavPending();
  }, [pending]);

  return (
    <span
      aria-hidden
      className={cn(
        "pointer-events-none absolute inset-x-2 bottom-0.5 h-0.5 rounded-full bg-primary transition-opacity",
        pending ? "animate-pulse opacity-100" : "opacity-0",
      )}
    />
  );
}
