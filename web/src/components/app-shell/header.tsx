"use client";

import { Menu, Moon, Sun, Loader2 } from "lucide-react";
import { usePathname } from "next/navigation";
import { useState, useSyncExternalStore } from "react";

import { Button } from "@/components/ui/button";
import { GlobalSearch } from "@/components/search/global-search";
import { apiFetch } from "@/lib/api/client";
import { useNavPending } from "@/lib/nav-pending";
import type { SearchProfileOption } from "@/lib/search/types";
import { applyThemePreference, themeChangeEvent, type Theme } from "@/lib/theme-preference";

import { AccountMenu } from "./account-menu";
import { MobileDrawer } from "./mobile-drawer";
import { pageShortTitle, pageTitle } from "./nav";

/** `localOnly` is for the sign-in route: it must not call the API before a session exists. */
function subscribeToTheme(onChange: () => void): () => void {
  window.addEventListener(themeChangeEvent, onChange);
  const query = window.matchMedia("(prefers-color-scheme: dark)");
  query.addEventListener("change", onChange);

  return () => {
    window.removeEventListener(themeChangeEvent, onChange);
    query.removeEventListener("change", onChange);
  };
}

/** The theme the page is actually painted with, so the control can report it. */
function resolvedTheme(): Theme {
  const preference = (document.documentElement.dataset.theme as Theme | undefined) ?? "system";
  if (preference !== "system") return preference;

  return window.matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light";
}

export function ThemeToggle({ localOnly = false }: { localOnly?: boolean }) {
  // The attribute is the one source, so Settings and this control always agree.
  const dark = useSyncExternalStore(subscribeToTheme, resolvedTheme, () => "light") === "dark";

  const toggle = async () => {
    const root = document.documentElement;
    const systemDark = window.matchMedia("(prefers-color-scheme: dark)").matches;
    const resolved = root.dataset.theme === "system" ? (systemDark ? "dark" : "light") : root.dataset.theme;
    const theme = resolved === "dark" ? "light" : "dark";

    applyThemePreference(theme);
    if (localOnly) return;

    try {
      await apiFetch("/api/v1/settings", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ theme }),
      });
    } catch {
      // Keep the local theme; the next load falls back to the saved preference.
    }
  };

  return (
    <Button
      variant="ghost"
      size="icon-lg"
      role="switch"
      aria-checked={dark}
      aria-label="Dark theme"
      title={dark ? "Switch to light theme" : "Switch to dark theme"}
      onClick={() => void toggle()}
      className="rounded-full border border-border bg-surface/80 text-text-secondary hover:border-border-strong hover:bg-primary-subtle"
    >
      <Moon aria-hidden className="dark:hidden" />
      <Sun aria-hidden className="hidden dark:block" />
    </Button>
  );
}

export function Header({
  email,
  displayName,
  openInterviewId,
  searchProfiles = [],
  codingOptional = false,
}: {
  email: string;
  displayName?: string | null;
  openInterviewId?: string | null;
  searchProfiles?: readonly SearchProfileOption[];
  codingOptional?: boolean;
}) {
  const pathname = usePathname();
  const [drawerOpen, setDrawerOpen] = useState(false);
  const pending = useNavPending();
  const title = pageTitle(pathname);

  return (
    <header className="sticky top-0 z-30 flex h-16 shrink-0 items-center gap-2 border-b border-border/80 bg-background/85 px-4 backdrop-blur-xl max-[400px]:gap-1 max-[400px]:px-3 lg:px-8">
      <Button
        variant="ghost"
        size="icon-lg"
        className="-ml-1 md:hidden"
        aria-label="Open menu"
        onClick={() => setDrawerOpen(true)}
      >
        <Menu aria-hidden />
      </Button>

      <p className="min-w-0 truncate font-heading text-base font-semibold tracking-[-0.02em] lg:hidden">
        <span className="hidden max-[400px]:inline">{pageShortTitle(pathname)}</span>
        <span className="max-[400px]:hidden">{title}</span>
      </p>

      <nav aria-label="Breadcrumb" className="hidden items-center gap-2.5 text-sm lg:flex">
        <span className="text-text-muted">Studio</span>
        <span aria-hidden className="text-text-muted/60">
          /
        </span>
        <span className="flex items-center gap-2 font-medium text-text-primary">
          <span aria-hidden className="size-1.5 rounded-full bg-signal shadow-[0_0_10px_var(--color-primary)]" />
          {title}
        </span>
      </nav>

      <div className="ml-auto flex items-center gap-1 sm:gap-2">
        <span
          role="status"
          aria-live="polite"
          className="flex items-center gap-1.5 text-xs font-medium text-text-secondary"
        >
          {pending && (
            <>
              <Loader2 aria-hidden className="size-4 animate-spin" />
              <span className="sr-only">Loading page</span>
              <span aria-hidden className="hidden sm:inline">
                Loading…
              </span>
            </>
          )}
        </span>
        <GlobalSearch profiles={searchProfiles} />
        <ThemeToggle />
        <AccountMenu email={email} displayName={displayName} />
      </div>

      <MobileDrawer
        open={drawerOpen}
        onOpenChange={setDrawerOpen}
        openInterviewId={openInterviewId}
        codingOptional={codingOptional}
      />
    </header>
  );
}
