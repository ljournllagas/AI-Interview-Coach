"use client";

import { PanelLeftClose, PanelLeftOpen } from "lucide-react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { useState } from "react";

import { Button } from "@/components/ui/button";
import { cn } from "@/lib/utils";

import { isCurrent, navFor } from "./nav";

export function BrandMark({ collapsed }: { collapsed: boolean }) {
  return (
    <Link
      href="/"
      className="flex items-center gap-2.5 rounded-control px-2 py-1 text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-focus-ring"
      aria-label="AI Interview Coach — Dashboard"
    >
      <span
        aria-hidden
        className="relative grid size-8 shrink-0 place-items-center gap-[2px] overflow-hidden rounded-[10px] [background:linear-gradient(135deg,var(--palette-mint-300),var(--palette-cyan-400))] shadow-[0_6px_18px_-8px_var(--palette-mint-500)]"
      >
        <span className="flex h-3 items-center gap-[2px]">
          <span className="w-[2px] rounded-full bg-[var(--palette-neutral-950)]/80 [height:5px]" />
          <span className="w-[2px] rounded-full bg-[var(--palette-neutral-950)] [height:11px]" />
          <span className="w-[2px] rounded-full bg-[var(--palette-neutral-950)]/80 [height:7px]" />
        </span>
      </span>
      {!collapsed && (
        <span className="font-heading text-sm font-semibold whitespace-nowrap">
          AI Interview Coach
        </span>
      )}
    </Link>
  );
}

export function Sidebar({ openInterviewId }: { openInterviewId?: string | null }) {
  const pathname = usePathname();
  const [collapsed, setCollapsed] = useState(false);
  const items = navFor(openInterviewId);

  const toggle = () => setCollapsed((value) => !value);

  return (
    <aside
      data-collapsed={collapsed}
      className={cn(
        "sticky top-0 hidden h-screen shrink-0 flex-col border-r border-border bg-surface transition-[width] duration-200 lg:flex",
        "before:pointer-events-none before:absolute before:inset-x-0 before:top-0 before:h-40 before:bg-[radial-gradient(120%_100%_at_0%_0%,color-mix(in_srgb,var(--palette-mint-400)_14%,transparent),transparent_70%)]",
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
