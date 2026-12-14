"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useRef, useSyncExternalStore } from "react";

import { Sheet, SheetContent, SheetHeader, SheetTitle } from "@/components/ui/sheet";
import { cn } from "@/lib/utils";
import {
  isConfirmationOpen,
  subscribeToUnsavedChanges,
} from "@/lib/use-unsaved-changes";
import { BrandMark } from "./brand-mark";
import { isCurrent, navFor } from "./nav";
import { NavPending } from "./nav-pending";

export function MobileDrawer({
  open,
  onOpenChange,
  openInterviewId,
}: {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  openInterviewId?: string | null;
}) {
  const pathname = usePathname();
  const items = navFor(openInterviewId);
  const confirmationOpen = useSyncExternalStore(
    subscribeToUnsavedChanges,
    isConfirmationOpen,
    () => false,
  );
  const lastPathname = useRef(pathname);

  // A link that was held for confirmation still lands on the new page; close the
  // drawer then instead of leaving it over the destination.
  useEffect(() => {
    if (lastPathname.current === pathname) return;

    lastPathname.current = pathname;
    onOpenChange(false);
  }, [pathname, onOpenChange]);

  return (
    <Sheet open={open} onOpenChange={onOpenChange}>
      <SheetContent side="left" inert={confirmationOpen || undefined} className="w-72 bg-surface">
        <SheetHeader className="border-b border-border">
          <SheetTitle className="sr-only">Navigation</SheetTitle>
          <BrandMark collapsed={false} />
        </SheetHeader>
        <nav aria-label="Main" className="flex flex-col gap-0.5 px-2">
          {items.map((item) => {
            const current = isCurrent(item, pathname);
            const Icon = item.icon;

            return (
              <Link
                key={item.href}
                href={item.href}
                // Close once the destination renders, so the drawer can show the pending cue.
                onClick={() => {
                  if (isConfirmationOpen()) return;
                  if (current) onOpenChange(false);
                }}
                aria-current={current ? "page" : undefined}
                className={cn(
                  "relative flex min-h-11 items-center gap-3 rounded-control px-3 text-sm text-text-secondary",
                  "hover:bg-primary-subtle hover:text-text-primary",
                  current && "bg-primary-subtle font-semibold text-primary",
                )}
              >
                {current && (
                  <span
                    aria-hidden
                    className="absolute inset-y-2 left-0 w-[3px] rounded-full bg-primary"
                  />
                )}
                <Icon aria-hidden className="size-[18px] shrink-0" />
                <span>{item.label}</span>
                <NavPending />
              </Link>
            );
          })}
        </nav>
      </SheetContent>
    </Sheet>
  );
}
