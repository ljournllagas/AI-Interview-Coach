"use client";

import { Menu } from "lucide-react";
import { useState } from "react";

import { Button } from "@/components/ui/button";
import { Separator } from "@/components/ui/separator";
import { MobileDrawer } from "./mobile-drawer";
import { SignOutButton } from "./sign-out-button";

export function Header({ email }: { email: string }) {
  const [drawerOpen, setDrawerOpen] = useState(false);

  return (
    <header className="flex h-14 shrink-0 items-center gap-2 border-b border-border bg-surface px-4">
      <Button
        variant="ghost"
        size="icon-sm"
        className="md:hidden"
        aria-label="Open menu"
        onClick={() => setDrawerOpen(true)}
      >
        <Menu aria-hidden />
      </Button>

      <span className="font-heading text-sm font-medium text-text-primary md:hidden">
        AI Interview Coach
      </span>

      <div className="ml-auto flex items-center gap-3">
        <span className="hidden text-sm text-text-secondary sm:inline">{email}</span>
        <Separator orientation="vertical" className="hidden h-6 sm:block" />
        <SignOutButton />
      </div>

      <MobileDrawer open={drawerOpen} onOpenChange={setDrawerOpen} />
    </header>
  );
}
