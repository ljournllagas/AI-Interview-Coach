"use client";

import { useSyncExternalStore } from "react";

const wideQuery = "(min-width: 1280px)";

function subscribe(onChange: () => void): () => void {
  const query = window.matchMedia(wideQuery);
  query.addEventListener?.("change", onChange);
  return () => query.removeEventListener?.("change", onChange);
}

function getSnapshot(): boolean {
  return window.matchMedia(wideQuery).matches;
}

function getServerSnapshot(): boolean {
  return false;
}

/** True at Tailwind's xl breakpoint and wider. */
export function useWideLayout(): boolean {
  return useSyncExternalStore(subscribe, getSnapshot, getServerSnapshot);
}
