export type Theme = "light" | "dark" | "system";

export const themeCookie = "theme";

export function isTheme(value: string | undefined | null): value is Theme {
  return value === "light" || value === "dark" || value === "system";
}

/**
 * Applies the theme now and remembers it for the next server render. The cookie is
 * what lets a pre-auth choice survive into the signed-in shell; the API stays the
 * account-level preference.
 */
export function applyThemePreference(theme: Theme): void {
  document.documentElement.dataset.theme = theme;
  document.cookie = `${themeCookie}=${theme}; path=/; max-age=31536000; samesite=lax`;
}
