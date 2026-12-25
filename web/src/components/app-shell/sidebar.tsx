"use client";

import { PanelLeftClose, PanelLeftOpen } from "lucide-react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useState } from "react";

import { Button } from "@/components/ui/button";
import {
  sidebarCollapsedCookie,
  sidebarCollapsedCookieHeader,
} from "@/lib/sidebar-preference";
import { cn } from "@/lib/utils";

import { BrandMark } from "./brand-mark";
import { isCurrent, navGroupsFor, navItemName } from "./nav";
import { NavPending } from "./nav-pending";

const collapsedKey = sidebarCollapsedCookie;

export function Sidebar({
  openInterviewId,
  initialCollapsed = false,
  codingOptional = false,
}: {
  openInterviewId?: string | null;
  initialCollapsed?: boolean;
  codingOptional?: boolean;
}) {
  const pathname = usePathname();
  const [collapsed, setCollapsed] = useState(initialCollapsed);
  const groups = navGroupsFor(openInterviewId, { codingOptional });

  useEffect(() => {
    if (initialCollapsed) return;
    if (window.localStorage.getItem(collapsedKey) === "true") {
      // Migrate a browser-only preference into the cookie the server renders from.
      document.cookie = sidebarCollapsedCookieHeader(true);
      // The saved preference is only readable in the browser, after hydration.
      // eslint-disable-next-line react-hooks/set-state-in-effect
      setCollapsed(true);
    }
  }, [initialCollapsed]);

  const toggle = () => {
    setCollapsed((value) => {
      const next = !value;
      window.localStorage.setItem(collapsedKey, String(next));
      document.cookie = sidebarCollapsedCookieHeader(next);
      return next;
    });
  };

  return (
    <aside
      aria-label="Workspace navigation"
      data-collapsed={collapsed}
      className={cn(
        "studio-rail sticky top-0 z-40 hidden h-screen shrink-0 flex-col border-r border-white/8 lg:flex",
        collapsed ? "w-16" : "w-64",
      )}
    >
      <div
        className={cn(
          "flex h-16 items-center border-b border-white/8",
          collapsed ? "justify-center px-2" : "px-3.5",
        )}
      >
        <BrandMark collapsed={collapsed} onDark />
      </div>

      <nav
        aria-label="Main"
        className={cn(
          "flex min-h-0 flex-1 flex-col gap-1",
          collapsed ? "overflow-y-auto p-2" : "overflow-y-auto p-3",
        )}
      >
        {groups.map((group, groupIndex) => {
          const isLast = groupIndex === groups.length - 1;

          return (
            <div
              key={group.ariaLabel}
              className={cn("flex flex-col gap-1", isLast && "mt-auto")}
            >
              {collapsed && groupIndex > 0 && (
                <hr aria-hidden className="my-0.5 w-6 self-center border-0 border-t border-white/10" />
              )}
              {!collapsed && group.label && (
                <p className="px-3 pt-1 pb-0.5 text-xs font-semibold tracking-[0.16em] text-stage-muted uppercase">
                  {group.label}
                </p>
              )}
              <ul aria-label={group.ariaLabel} className="flex flex-col gap-1">
                {group.items.map((item) => {
                  const current = isCurrent(item, pathname);
                  const Icon = item.icon;

                  return (
                    <li key={item.href} className="flex">
                      <Link
                        href={item.href}
                        data-tour={item.tourId}
                        aria-current={current ? "page" : undefined}
                        // Icon-only when collapsed; expanded, the name comes from the visible text.
                        aria-label={collapsed ? navItemName(item) : undefined}
                        data-tooltip={collapsed ? navItemName(item) : undefined}
                        className={cn(
                          "relative flex min-h-11 min-w-11 shrink-0 items-center gap-3 rounded-field px-3 text-sm text-stage-secondary outline-none transition-colors",
                          "hover:bg-white/[0.06] hover:text-stage-text focus-visible:ring-2 focus-visible:ring-stage-mint-strong focus-visible:ring-offset-2 focus-visible:ring-offset-stage-from",
                          collapsed ? "rail-tooltip justify-center px-0" : "w-full",
                          current &&
                            "bg-[color-mix(in_srgb,var(--palette-mint-400)_14%,transparent)] font-semibold text-stage-mint shadow-[inset_0_0_0_1px_color-mix(in_srgb,var(--palette-mint-400)_28%,transparent)] hover:bg-[color-mix(in_srgb,var(--palette-mint-400)_18%,transparent)] hover:text-stage-mint",
                        )}
                      >
                        <Icon aria-hidden className="size-[18px] shrink-0" />
                        {!collapsed && <span className="truncate">{item.label}</span>}
                        {!collapsed && item.hint && (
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
          );
        })}
      </nav>

      <div className={cn("border-t border-white/8 p-3", collapsed && "flex justify-center")}>
        <Button
          variant="ghost"
          size="icon"
          aria-label={collapsed ? "Expand sidebar" : "Collapse sidebar"}
          aria-expanded={!collapsed}
          data-tooltip={collapsed ? "Expand sidebar" : undefined}
          onClick={toggle}
          className={cn(
            "relative text-stage-muted hover:bg-white/[0.06] hover:text-stage-text",
            collapsed && "rail-tooltip",
            !collapsed && "w-full justify-start gap-3 px-3",
          )}
        >
          {collapsed ? <PanelLeftOpen aria-hidden /> : <PanelLeftClose aria-hidden />}
          {!collapsed && <span className="text-sm font-normal">Collapse</span>}
        </Button>
      </div>
    </aside>
  );
}
