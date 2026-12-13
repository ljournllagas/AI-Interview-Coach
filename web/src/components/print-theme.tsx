"use client";

import { useEffect } from "react";

/** Prints on the light theme even when the browser's own Print command is used. */
export function PrintTheme() {
  useEffect(() => {
    const root = document.documentElement;
    let previous = root.dataset.theme;

    const before = () => {
      previous = root.dataset.theme;
      root.dataset.theme = "light";
    };
    const after = () => {
      if (previous) root.dataset.theme = previous;
    };

    window.addEventListener("beforeprint", before);
    window.addEventListener("afterprint", after);
    return () => {
      window.removeEventListener("beforeprint", before);
      window.removeEventListener("afterprint", after);
    };
  }, []);

  return null;
}
