export const sidebarCollapsedCookie = "sidebar-collapsed";

/** The server reads this boolean from the cookie so a collapsed rail never flashes expanded. */
export function sidebarCollapsedFromCookie(value: string | undefined): boolean {
  return value === "true";
}

export function sidebarCollapsedCookieHeader(collapsed: boolean): string {
  return `${sidebarCollapsedCookie}=${collapsed}; path=/; max-age=31536000; samesite=lax`;
}
