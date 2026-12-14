"use client";

import { useSyncExternalStore } from "react";

/**
 * Client navigations can take a while; a link knows it is loading its route, and the
 * shell shows that once. Links subscribe here so the header can show a single signal.
 */
let loading = 0;
const listeners = new Set<() => void>();

function emit(): void {
  for (const listener of listeners) listener();
}

function subscribe(listener: () => void): () => void {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}

const snapshot = (): boolean => loading > 0;

/** Marks a link as loading its route; returns the release for when the route settles. */
export function beginNavPending(): () => void {
  loading += 1;
  emit();

  let released = false;
  return () => {
    if (released) return;

    released = true;
    loading -= 1;
    emit();
  };
}

export function useNavPending(): boolean {
  return useSyncExternalStore(subscribe, snapshot, () => false);
}
