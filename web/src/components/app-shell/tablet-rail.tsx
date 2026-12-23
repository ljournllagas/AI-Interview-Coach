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
      className="studio-rail sticky top-0 z-40 hidden h-screen w-16 shrink-0 flex-col border-r border-white/8 md:flex lg:hidden"
    >
      <div className="flex h-16 items-center justify-center border-b border-white/8">
        <BrandMark collapsed onDark />
      </div>
      <nav
        aria-label="Main"
        className="flex min-h-0 flex-1 flex-col items-center gap-1.5 overflow-y-auto p-2.5"
      >
        {items.map((item) => {
          const current = isCurrent(item, pathname);
          const Icon = item.icon;
          const isSettings = item.href === "/settings";

          return (
            <Link
              key={item.href}
              href={item.href}
              data-tour={item.tourId}
              aria-label={item.label}
              aria-current={current ? "page" : undefined}
              data-tooltip={item.label}
              className={cn(
                "rail-tooltip relative grid size-11 shrink-0 place-items-center rounded-field text-stage-secondary outline-none hover:bg-white/[0.06] hover:text-stage-text focus-visible:ring-2 focus-visible:ring-stage-mint-strong focus-visible:ring-offset-2 focus-visible:ring-offset-stage-from",
                isSettings && "mt-auto",
                current &&
                  "bg-[color-mix(in_srgb,var(--palette-mint-400)_14%,transparent)] text-stage-mint shadow-[inset_0_0_0_1px_color-mix(in_srgb,var(--palette-mint-400)_28%,transparent)]",
              )}
            >
              <Icon aria-hidden className="size-[18px]" />
              <NavPending />
            </Link>
          );
        })}
      </nav>
    </aside>
  );
}
