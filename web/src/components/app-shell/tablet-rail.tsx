"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";

import { cn } from "@/lib/utils";

import { BrandMark } from "./brand-mark";
import { isCurrent, navFor } from "./nav";
import { NavPending } from "./nav-pending";

/** Icon rail for tablet widths, where the full sidebar would crowd the form. */
export function TabletRail({ openInterviewId }: { openInterviewId?: string | null }) {
  const pathname = usePathname();
  const items = navFor(openInterviewId);

  return (
    <aside
      aria-label="Compact navigation"
      className="sticky top-0 hidden h-screen w-16 shrink-0 flex-col border-r border-border bg-surface md:flex lg:hidden"
    >
      <div className="flex h-14 items-center justify-center border-b border-border">
        <BrandMark collapsed />
      </div>
      <nav aria-label="Main" className="flex flex-1 flex-col items-center gap-1 p-2">
        {items.map((item) => {
          const current = isCurrent(item, pathname);
          const Icon = item.icon;
          const isSettings = item.href === "/settings";

          return (
            <Link
              key={item.href}
              href={item.href}
              aria-label={item.label}
              title={item.label}
              aria-current={current ? "page" : undefined}
              className={cn(
                "relative grid size-11 place-items-center rounded-[var(--radius-control)] text-text-secondary outline-none hover:bg-primary-subtle hover:text-text-primary focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]",
                isSettings && "mt-auto",
                current && "bg-primary-subtle text-primary",
              )}
            >
              {current && (
                <span
                  aria-hidden
                  className="absolute top-1.5 bottom-1.5 left-0 w-[3px] rounded-full bg-primary"
                />
              )}
              <Icon aria-hidden className="size-[18px]" />
              <NavPending />
            </Link>
          );
        })}
      </nav>
    </aside>
  );
}
