"use client";

import { useEffect, type RefObject } from "react";

const focusable =
  'a[href],button:not([disabled]),input:not([disabled]),select:not([disabled]),textarea:not([disabled]),[tabindex]:not([tabindex="-1"])';

/**
 * Only the modal the page appended last owns the keyboard. A drawer under a
 * confirmation dialog stays mounted, so mount order alone cannot decide this.
 */
function ownsKeyboard(root: HTMLElement) {
  const modals = [...document.querySelectorAll<HTMLElement>('[aria-modal="true"]')];

  return modals[modals.length - 1] === root;
}

/**
 * Keeps Tab inside a modal. The dialog library's own guards handle most cases; this
 * catches the frames where focus lands on the page behind (e.g. after a fast reopen).
 */
export function useFocusTrap(ref: RefObject<HTMLElement | null>) {
  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key !== "Tab") return;

      const root = ref.current;
      if (!root || !ownsKeyboard(root)) return;

      const nodes = [...root.querySelectorAll<HTMLElement>(focusable)].filter(
        (node) =>
          !node.hasAttribute("data-base-ui-focus-guard") &&
          // Base UI keeps tabindex="0" on disabled buttons, which cannot take focus.
          !node.hasAttribute("disabled") &&
          !node.matches(":disabled") &&
          node.getClientRects().length > 0,
      );
      if (nodes.length === 0) return;

      const first = nodes[0];
      const last = nodes[nodes.length - 1];
      const active = document.activeElement;

      if (!root.contains(active)) {
        event.preventDefault();
        first.focus();
        return;
      }

      if (event.shiftKey && active === first) {
        event.preventDefault();
        last.focus();
      } else if (!event.shiftKey && active === last) {
        event.preventDefault();
        first.focus();
      }
    };

    document.addEventListener("keydown", onKeyDown, true);
    return () => document.removeEventListener("keydown", onKeyDown, true);
  }, [ref]);
}
