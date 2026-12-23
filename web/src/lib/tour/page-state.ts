import type { ResolvedStop } from "./stops";

export type PageState = "loading" | "ready" | "failed";

/** Reads whether the page of a stop can be shown. `startPath` is the path when the stop began. */
export function readPageState({
  page,
  startPath,
  path,
  root,
}: {
  page: string | null;
  startPath: string;
  path: string;
  root: ParentNode;
}): PageState {
  if (path !== (page ?? startPath)) return path === startPath ? "loading" : "failed";
  // The error screen has an h1 too, so this check comes first.
  if (root.querySelector("[data-app-state]")) return "failed";

  return root.querySelector("#main-content h1") ? "ready" : "loading";
}

/** The element to light, or null when the stop lights nothing. */
export function findTarget(stop: ResolvedStop, root: ParentNode): HTMLElement | null {
  const target = [...root.querySelectorAll<HTMLElement>(stop.target)].find(
    (element) => element.getClientRects().length > 0,
  );
  if (target) return target;

  return stop.fallbackToHeading ? root.querySelector<HTMLElement>("#main-content h1") : null;
}
