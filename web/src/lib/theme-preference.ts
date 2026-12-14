export type Theme = "light" | "dark" | "system";

export const themeCookie = "theme";

/** Fired after the rendered theme changes, so every control showing it can re-read it. */
export const themeChangeEvent = "themechange";

export function isTheme(value: string | undefined | null): value is Theme {
  return value === "light" || value === "dark" || value === "system";
}

/**
 * A signed-out reader keeps the browser-local choice they made on the sign-in page.
 * Signed in, the account setting is the one source, so the rendered canvas and the
 * Appearance control can never disagree.
 */
export async function effectiveTheme(
  hasSession: boolean,
  localTheme: string | undefined,
  accountTheme: () => Promise<Theme>,
): Promise<Theme> {
  if (!hasSession) return isTheme(localTheme) ? localTheme : "system";

  try {
    return await accountTheme();
  } catch {
    // No session, an expired one, or an API that isn't ready: System, as before sign-in.
    return "system";
  }
}

/**
 * Applies the theme now and remembers it for the next server render. The cookie is
 * the signed-out preference; the API stays the account-level preference.
 */
export function applyThemePreference(theme: Theme): void {
  document.documentElement.dataset.theme = theme;
  document.cookie = `${themeCookie}=${theme}; path=/; max-age=31536000; samesite=lax`;
  window.dispatchEvent(new Event(themeChangeEvent));
}
