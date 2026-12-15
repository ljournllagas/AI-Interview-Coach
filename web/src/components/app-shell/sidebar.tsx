"use client";

import { PanelLeftClose, PanelLeftOpen } from "lucide-react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useState } from "react";

import { Button } from "@/components/ui/button";
import { cn } from "@/lib/utils";

import { BrandMark } from "./brand-mark";
import { isCurrent, navFor } from "./nav";
import { NavPending } from "./nav-pending";

const collapsedKey = "sidebar-collapsed";

export function Sidebar({ openInterviewId }: { openInterviewId?: string | null }) {
  const pathname = usePathname();
  const [collapsed, setCollapsed] = useState(false);
  const items = navFor(openInterviewId);

  useEffect(() => {
    if (window.localStorage.getItem(collapsedKey) === "true") {
      // The saved preference is only readable in the browser, after hydration.
      // eslint-disable-next-line react-hooks/set-state-in-effect
      setCollapsed(true);
    }
  }, []);

  const toggle = () => {
    setCollapsed((value) => {
      const next = !value;
      window.localStorage.setItem(collapsedKey, String(next));
      return next;
    });
  };

  return (
    <aside
      aria-label="Workspace navigation"
      data-collapsed={collapsed}
      className={cn(
        "sticky top-0 hidden h-screen shrink-0 flex-col border-r border-border bg-surface lg:flex",
        collapsed ? "w-16" : "w-64",
      )}
    >
      <div className={cn("flex h-14 items-center border-b border-border", collapsed ? "px-2" : "px-3")}>
        <BrandMark collapsed={collapsed} />
      </div>

      <nav aria-label="Main" className="flex flex-1 flex-col gap-0.5 overflow-y-auto p-2">
        {!collapsed && (
          <p className="px-3 pt-2 pb-1.5 text-xs font-semibold tracking-[0.08em] text-text-muted uppercase">
            Workspace
          </p>
        )}
        {items.map((item) => {
          const current = isCurrent(item, pathname);
          const Icon = item.icon;
          const isSettings = item.href === "/settings";

          return (
            <Link
              key={item.href}
              href={item.href}
              aria-current={current ? "page" : undefined}
              aria-label={collapsed ? item.label : undefined}
              title={collapsed ? item.label : undefined}
              className={cn(
                "relative flex min-h-11 items-center gap-3 rounded-control px-3 text-sm text-text-secondary outline-none transition-colors",
                "hover:bg-primary-subtle hover:text-text-primary focus-visible:ring-2 focus-visible:ring-focus-ring",
                collapsed && "justify-center px-0",
                isSettings && "mt-auto",
                current &&
                  "bg-primary-subtle font-semibold text-primary hover:bg-primary-subtle hover:text-primary",
              )}
            >
              {current && (
                <span
                  aria-hidden
                  className="absolute top-1.5 bottom-1.5 left-0 w-[3px] rounded-full bg-primary shadow-[0_0_10px_var(--color-primary)]"
                />
              )}
              <Icon aria-hidden className="size-[18px] shrink-0" />
              {!collapsed && <span className="truncate">{item.label}</span>}
              <NavPending />
            </Link>
          );
        })}
      </nav>

      <div className={cn("border-t border-border p-2", collapsed && "flex justify-center")}>
        <Button
          variant="ghost"
          size="icon"
          aria-label={collapsed ? "Expand sidebar" : "Collapse sidebar"}
          aria-expanded={!collapsed}
          onClick={toggle}
          className={cn(!collapsed && "w-full justify-start gap-3 px-3")}
        >
          {collapsed ? <PanelLeftOpen aria-hidden /> : <PanelLeftClose aria-hidden />}
          {!collapsed && <span className="text-sm font-normal">Collapse</span>}
        </Button>
      </div>
    </aside>
  );
}
