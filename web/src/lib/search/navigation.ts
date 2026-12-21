export const SEARCH_NAVIGATE_EVENT = "app:search-navigate";

export function notifySearchNavigation(href: string): void {
  window.dispatchEvent(new CustomEvent(SEARCH_NAVIGATE_EVENT, { detail: href }));
}
