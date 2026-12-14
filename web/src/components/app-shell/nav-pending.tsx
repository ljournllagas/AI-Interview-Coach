"use client";

import { useLinkStatus } from "next/link";

import { cn } from "@/lib/utils";

/**
 * A nav item acknowledges the click while its route loads; without it a slow
 * client navigation leaves the previous page looking settled.
 */
export function NavPending() {
  const { pending } = useLinkStatus();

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
