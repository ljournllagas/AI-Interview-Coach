"use client";

import { BriefcaseBusiness, FileText, History, LayoutDashboard, MessagesSquare, PanelLeftClose, PanelLeftOpen, Settings } from "lucide-react";
import Link from "next/link";
import { useState } from "react";

import { Button } from "@/components/ui/button";
import { cn } from "@/lib/utils";

export const navItems = [
  { href: "/", label: "Dashboard", icon: LayoutDashboard },
  { href: "/job-descriptions", label: "Job descriptions", icon: BriefcaseBusiness },
  { href: "/resumes", label: "Resumes", icon: FileText },
  { href: "/interviews", label: "Interviews", icon: History },
  { href: "/interviews/new", label: "New interview", icon: MessagesSquare },
  { href: "/settings", label: "Settings", icon: Settings },
] as const;

export function Sidebar() {
  const [collapsed, setCollapsed] = useState(false);

  return (
    <aside
      data-collapsed={collapsed}
      className={cn(
        "hidden shrink-0 flex-col border-r border-border bg-surface md:flex",
        collapsed ? "w-16" : "w-64",
      )}
    >
      <div className="flex h-14 items-center px-4">
        <span className="font-heading text-sm font-semibold text-text-primary">
          {collapsed ? "AI" : "AI Interview Coach"}
        </span>
      </div>

      <nav aria-label="Main" className="flex flex-1 flex-col gap-1 p-2">
        {navItems.map(({ href, label, icon: Icon }) => (
          <Link
            key={href}
            href={href}
            aria-label={collapsed ? label : undefined}
            className={cn(
              "flex items-center gap-2 rounded-control px-3 py-2 text-sm text-text-secondary hover:bg-primary-subtle hover:text-text-primary",
              collapsed && "justify-center px-0",
            )}
          >
            <Icon aria-hidden className="size-4 shrink-0" />
            {!collapsed && <span>{label}</span>}
          </Link>
        ))}
      </nav>

      <div className="p-2">
        <Button
          variant="ghost"
          size="icon-sm"
          aria-label={collapsed ? "Expand sidebar" : "Collapse sidebar"}
          aria-expanded={!collapsed}
          onClick={() => setCollapsed((value) => !value)}
        >
          {collapsed ? <PanelLeftOpen aria-hidden /> : <PanelLeftClose aria-hidden />}
        </Button>
      </div>
    </aside>
  );
}
