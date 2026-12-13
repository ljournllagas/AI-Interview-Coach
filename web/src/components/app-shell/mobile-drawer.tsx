"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";

import { Sheet, SheetContent, SheetHeader, SheetTitle } from "@/components/ui/sheet";
import { cn } from "@/lib/utils";

import { BrandMark } from "./sidebar";
import { isCurrent, navFor } from "./nav";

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

  return (
    <Sheet open={open} onOpenChange={onOpenChange}>
      <SheetContent side="left" className="w-72 bg-surface">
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
                onClick={() => onOpenChange(false)}
                aria-current={current ? "page" : undefined}
                className={cn(
                  "flex min-h-11 items-center gap-3 rounded-control px-3 text-sm text-text-secondary",
                  "hover:bg-primary-subtle hover:text-text-primary",
                  current && "bg-primary-subtle font-semibold text-primary",
                )}
              >
                <Icon aria-hidden className="size-[18px] shrink-0" />
                <span>{item.label}</span>
              </Link>
            );
          })}
        </nav>
      </SheetContent>
    </Sheet>
  );
}
