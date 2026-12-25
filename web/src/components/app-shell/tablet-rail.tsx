"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";

import { cn } from "@/lib/utils";

import { BrandMark } from "./brand-mark";
import { isCurrent, navGroupsFor, navItemName } from "./nav";
import { NavPending } from "./nav-pending";

/** Icon rail for tablet widths, where the full sidebar would crowd the form. */
export function TabletRail({
  openInterviewId,
  codingOptional = false,
}: {
  openInterviewId?: string | null;
  codingOptional?: boolean;
}) {
  const pathname = usePathname();
  const groups = navGroupsFor(openInterviewId, { codingOptional });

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
        className="flex min-h-0 flex-1 flex-col items-center gap-1 overflow-y-auto p-2.5"
      >
        {groups.map((group, groupIndex) => {
          const isLast = groupIndex === groups.length - 1;

          return (
            <div
              key={group.ariaLabel}
              className={cn("flex flex-col items-center gap-1.5", isLast && "mt-auto")}
            >
              {groupIndex > 0 && (
                <hr aria-hidden className="my-0.5 w-6 border-0 border-t border-white/10" />
              )}
              <ul aria-label={group.ariaLabel} className="flex flex-col items-center gap-1.5">
                {group.items.map((item) => {
                  const current = isCurrent(item, pathname);
                  const Icon = item.icon;

                  return (
                    <li key={item.href}>
                      <Link
                        href={item.href}
                        data-tour={item.tourId}
                        aria-label={navItemName(item)}
                        aria-current={current ? "page" : undefined}
                        data-tooltip={navItemName(item)}
                        className={cn(
                          "rail-tooltip relative grid size-11 shrink-0 place-items-center rounded-field text-stage-secondary outline-none hover:bg-white/[0.06] hover:text-stage-text focus-visible:ring-2 focus-visible:ring-stage-mint-strong focus-visible:ring-offset-2 focus-visible:ring-offset-stage-from",
                          current &&
                            "bg-[color-mix(in_srgb,var(--palette-mint-400)_14%,transparent)] text-stage-mint shadow-[inset_0_0_0_1px_color-mix(in_srgb,var(--palette-mint-400)_28%,transparent)]",
                        )}
                      >
                        <Icon aria-hidden className="size-[18px]" />
                        <NavPending />
                      </Link>
                    </li>
                  );
                })}
              </ul>
            </div>
          );
        })}
      </nav>
    </aside>
  );
}
