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
import { isCurrent, navGroupsFor } from "./nav";
import { NavPending } from "./nav-pending";

export function MobileDrawer({
  open,
  onOpenChange,
  openInterviewId,
  codingOptional = false,
}: {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  openInterviewId?: string | null;
  codingOptional?: boolean;
}) {
  const pathname = usePathname();
  const groups = navGroupsFor(openInterviewId, { codingOptional });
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
      <SheetContent side="left" inert={confirmationOpen || undefined} className="studio-rail w-72 border-white/10">
        <SheetHeader className="h-16 justify-center border-b border-white/8 px-4">
          <SheetTitle className="sr-only">Navigation</SheetTitle>
          <BrandMark collapsed={false} onDark />
        </SheetHeader>
        <nav aria-label="Main" className="flex flex-1 flex-col gap-1.5 overflow-y-auto px-3 py-2">
          {groups.map((group) => (
            <div key={group.ariaLabel} className="flex flex-col gap-1">
              {group.label && (
                <p className="px-3 pt-1 pb-0.5 text-xs font-semibold tracking-[0.16em] text-stage-muted uppercase">
                  {group.label}
                </p>
              )}
              <ul aria-label={group.ariaLabel} className="flex flex-col gap-1">
                {group.items.map((item) => {
                  const current = isCurrent(item, pathname);
                  const Icon = item.icon;

                  return (
                    <li key={item.href}>
                      <Link
                        href={item.href}
                        // Close once the destination renders, so the drawer can show the pending cue.
                        onClick={() => {
                          if (isConfirmationOpen()) return;
                          if (current) onOpenChange(false);
                        }}
                        aria-current={current ? "page" : undefined}
                        className={cn(
                          "relative flex min-h-11 items-center gap-3 rounded-field px-3 text-sm text-stage-secondary outline-none",
                          "hover:bg-white/[0.06] hover:text-stage-text focus-visible:ring-2 focus-visible:ring-stage-mint-strong",
                          current &&
                            "bg-[color-mix(in_srgb,var(--palette-mint-400)_14%,transparent)] font-semibold text-stage-mint shadow-[inset_0_0_0_1px_color-mix(in_srgb,var(--palette-mint-400)_28%,transparent)]",
                        )}
                      >
                        <Icon aria-hidden className="size-[18px] shrink-0" />
                        <span>{item.label}</span>
                        {item.hint && (
                          <>
                            {/* Keeps the marker apart in the name: "Coding Lab, Optional". */}
                            <span className="sr-only">,</span>{" "}
                            <span className="ml-auto shrink-0 text-xs font-normal text-stage-muted">
                              {item.hint}
                            </span>
                          </>
                        )}
                        <NavPending />
                      </Link>
                    </li>
                  );
                })}
              </ul>
            </div>
          ))}
        </nav>
      </SheetContent>
    </Sheet>
  );
}
