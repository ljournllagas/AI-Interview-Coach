"use client";

import Link from "next/link";
import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useId,
  useRef,
  useState,
  type Dispatch,
  type ReactNode,
  type SetStateAction,
} from "react";
import { flushSync } from "react-dom";

import {
  Popover,
  PopoverPopup,
  PopoverPortal,
  PopoverPositioner,
  PopoverTrigger,
} from "@/components/ui/popover";
import type { GlossaryEntryView } from "@/lib/glossary/types";

export type GlossaryOpenState = { id: string; pinned: boolean } | null;

export type GlossaryOpenContextValue = {
  openState: GlossaryOpenState;
  setOpenState: Dispatch<SetStateAction<GlossaryOpenState>>;
};

export const GlossaryOpenContext = createContext<GlossaryOpenContextValue | null>(null);

function eventPreventBaseUIHandler(event: React.SyntheticEvent): void {
  (event as unknown as { preventBaseUIHandler?: () => void }).preventBaseUIHandler?.();
}

export function GlossaryTerm({
  entry,
  children,
}: {
  entry: GlossaryEntryView;
  children?: ReactNode;
}) {
  const context = useContext(GlossaryOpenContext);
  const [localOpenState, setLocalOpenState] = useState<GlossaryOpenState>(null);
  const openState = context ? context.openState : localOpenState;
  const setOpenState = context ? context.setOpenState : setLocalOpenState;

  const baseId = useId();
  const triggerId = `${baseId}-trigger`;
  const popoverId = `${baseId}-popover`;
  const termId = `${baseId}-term`;
  const definitionId = `${baseId}-definition`;

  const triggerRef = useRef<HTMLButtonElement | null>(null);
  const popupRef = useRef<HTMLDivElement | null>(null);
  const linkRef = useRef<HTMLAnchorElement | null>(null);
  const linkFocusedOnMountRef = useRef(false);
  const leaveTimerRef = useRef<ReturnType<typeof setTimeout> | null>(null);
  const triggerFocusedRef = useRef(false);
  const popoverFocusedRef = useRef(false);
  const suppressPreviewRef = useRef(false);
  const focusLinkOnOpenRef = useRef(false);
  const openStateRef = useRef(openState);

  const open = openState?.id === entry.id;
  const pinned = open && Boolean(openState?.pinned);

  useEffect(() => {
    openStateRef.current = openState;
  }, [openState]);

  const clearLeaveTimer = useCallback(() => {
    if (leaveTimerRef.current !== null) {
      clearTimeout(leaveTimerRef.current);
      leaveTimerRef.current = null;
    }
  }, []);

  const close = useCallback(
    (returnFocus: boolean) => {
      clearLeaveTimer();
      if (openStateRef.current?.id === entry.id) {
        setOpenState(null);
      }
      if (returnFocus) {
        triggerRef.current?.focus();
      }
    },
    [clearLeaveTimer, entry.id, setOpenState],
  );

  const openPreview = () => {
    if (suppressPreviewRef.current) return;
    clearLeaveTimer();
    const current = openStateRef.current;
    if (current?.id === entry.id) return;
    setOpenState({ id: entry.id, pinned: false });
  };

  const pin = () => {
    clearLeaveTimer();
    setOpenState({ id: entry.id, pinned: true });
  };

  const scheduleLeaveClose = () => {
    clearLeaveTimer();
    leaveTimerRef.current = setTimeout(() => {
      leaveTimerRef.current = null;
      const current = openStateRef.current;
      if (
        current?.id === entry.id &&
        !current.pinned &&
        !triggerFocusedRef.current &&
        !popoverFocusedRef.current
      ) {
        close(false);
      }
    }, 150);
  };

  const handleTriggerClick = (event: React.MouseEvent<HTMLButtonElement>) => {
    eventPreventBaseUIHandler(event);
    clearLeaveTimer();
    const current = openStateRef.current;
    if (current?.id === entry.id && current.pinned) {
      close(false);
      return;
    }
    pin();
  };

  const handleTriggerKeyDown = (event: React.KeyboardEvent<HTMLButtonElement>) => {
    if (event.key !== "Enter" && event.key !== " ") return;
    event.preventDefault();
    eventPreventBaseUIHandler(event);
    clearLeaveTimer();
    const current = openStateRef.current;
    if (current?.id === entry.id && current.pinned) {
      close(false);
      return;
    }
    focusLinkOnOpenRef.current = true;
    pin();
  };

  const handleTriggerEnter = () => {
    openPreview();
  };

  const handleTriggerLeave = () => {
    scheduleLeaveClose();
  };

  const handleTriggerFocus = () => {
    triggerFocusedRef.current = true;
    clearLeaveTimer();
    if (suppressPreviewRef.current) {
      suppressPreviewRef.current = false;
      return;
    }
    openPreview();
  };

  const handleTriggerBlur = (event: React.FocusEvent<HTMLButtonElement>) => {
    triggerFocusedRef.current = false;
    suppressPreviewRef.current = false;
    const related = event.relatedTarget as Node | null;
    if (related && popupRef.current?.contains(related)) return;
    const current = openStateRef.current;
    if (current?.id === entry.id && !current.pinned) {
      close(false);
    }
  };

  const handlePopupEnter = () => {
    clearLeaveTimer();
  };

  const handlePopupLeave = () => {
    scheduleLeaveClose();
  };

  const handlePopupFocus = () => {
    popoverFocusedRef.current = true;
    clearLeaveTimer();
  };

  const handlePopupBlur = (event: React.FocusEvent<HTMLDivElement>) => {
    popoverFocusedRef.current = false;
    const related = event.relatedTarget as Node | null;
    if (related && (triggerRef.current?.contains(related) || popupRef.current?.contains(related))) {
      return;
    }
    const current = openStateRef.current;
    if (current?.id === entry.id && !current.pinned) {
      close(false);
    }
  };

  const handleOpenChange = (nextOpen: boolean, details: { reason?: string }) => {
    if (nextOpen) return;
    if (details.reason === "trigger-press") return;
    if (details.reason === "focus-out" && openStateRef.current?.pinned) return;
    const returnFocus = details.reason === "escape-key";
    if (returnFocus && triggerRef.current === document.activeElement) {
      suppressPreviewRef.current = true;
    }
    close(returnFocus);
  };

  useEffect(() => {
    if (!open) return;

    const handleOutsidePointerDown = (event: PointerEvent) => {
      const target = event.target as Node | null;
      if (target && (triggerRef.current?.contains(target) || popupRef.current?.contains(target))) {
        return;
      }
      close(false);
    };

    // Tab into the preview's link, then on from the term. Closing before the browser moves focus
    // removes Base UI's focus guards, which otherwise drop focus on the page body.
    const handleTab = (event: KeyboardEvent) => {
      const trigger = triggerRef.current;
      const link = linkRef.current;
      const active = document.activeElement;
      if (popupRef.current?.contains(active)) {
        if (event.shiftKey || active !== link) {
          event.preventDefault();
          (event.shiftKey ? trigger : link)?.focus();
          return;
        }
        // Leave from the term, so the browser moves to whatever follows it.
        suppressPreviewRef.current = true;
        trigger?.focus();
      } else if (active === trigger && !event.shiftKey && link) {
        event.preventDefault();
        link.focus();
        return;
      }
      flushSync(() => close(false));
    };

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Tab") handleTab(event);
      if (event.key !== "Escape") return;
      event.preventDefault();
      if (triggerRef.current === document.activeElement) {
        suppressPreviewRef.current = true;
      }
      close(true);
    };

    const closeWithFocusReturn = () => {
      const focusInsidePopup = Boolean(
        popupRef.current && document.activeElement && popupRef.current.contains(document.activeElement),
      );
      close(focusInsidePopup);
    };

    const handleScroll = () => closeWithFocusReturn();
    const handleResize = () => closeWithFocusReturn();
    const handleHashChange = () => closeWithFocusReturn();

    document.addEventListener("pointerdown", handleOutsidePointerDown, true);
    document.addEventListener("keydown", handleKeyDown);
    window.addEventListener("scroll", handleScroll, { capture: true, passive: true });
    window.addEventListener("resize", handleResize);
    window.addEventListener("hashchange", handleHashChange);

    return () => {
      document.removeEventListener("pointerdown", handleOutsidePointerDown, true);
      document.removeEventListener("keydown", handleKeyDown);
      window.removeEventListener("scroll", handleScroll, { capture: true });
      window.removeEventListener("resize", handleResize);
      window.removeEventListener("hashchange", handleHashChange);
      clearLeaveTimer();
    };
  }, [open, entry.id, close, clearLeaveTimer]);

  useEffect(
    () => () => {
      if (openStateRef.current?.id === entry.id) {
        setOpenState(null);
      }
      clearLeaveTimer();
    },
    [clearLeaveTimer, entry.id, setOpenState],
  );

  useEffect(() => {
    if (!open || !pinned || !focusLinkOnOpenRef.current) return;
    const link = linkRef.current;
    if (!link) return;
    focusLinkOnOpenRef.current = false;
    linkFocusedOnMountRef.current = true;
    link.focus();
  }, [open, pinned]);

  const handleLinkRef = (node: HTMLAnchorElement | null) => {
    linkRef.current = node;
    if (
      node &&
      open &&
      pinned &&
      focusLinkOnOpenRef.current &&
      !linkFocusedOnMountRef.current
    ) {
      focusLinkOnOpenRef.current = false;
      linkFocusedOnMountRef.current = true;
      node.focus();
    }
  };

  return (
    <Popover
      open={open}
      onOpenChange={handleOpenChange}
      modal={false}
      triggerId={triggerId}
    >
      <PopoverTrigger
        ref={triggerRef}
        id={triggerId}
        type="button"
        data-glossary-term={entry.id}
        aria-expanded={open}
        aria-controls={open ? popoverId : undefined}
        aria-describedby={open ? definitionId : undefined}
        onClick={handleTriggerClick}
        onKeyDown={handleTriggerKeyDown}
        onPointerEnter={handleTriggerEnter}
        onMouseEnter={handleTriggerEnter}
        onPointerLeave={handleTriggerLeave}
        onMouseLeave={handleTriggerLeave}
        onFocus={handleTriggerFocus}
        onBlur={handleTriggerBlur}
        className="inline rounded-sm bg-transparent p-0 text-inherit underline decoration-dotted underline-offset-2 [font:inherit] outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
      >
        {children ?? entry.term}
      </PopoverTrigger>
      {open && (
        <PopoverPortal>
          <PopoverPositioner side="bottom" align="start" sideOffset={6}>
            <PopoverPopup
              ref={popupRef}
              id={popoverId}
              role="dialog"
              aria-labelledby={termId}
              aria-describedby={definitionId}
              initialFocus={false}
              finalFocus={false}
              tabIndex={-1}
              onPointerEnter={handlePopupEnter}
              onMouseEnter={handlePopupEnter}
              onPointerLeave={handlePopupLeave}
              onMouseLeave={handlePopupLeave}
              onFocus={handlePopupFocus}
              onBlur={handlePopupBlur}
              className="flex flex-col gap-2 whitespace-normal break-words"
            >
              <div id={termId} className="font-heading text-sm font-semibold text-text-primary">
                {entry.term}
              </div>
              <p id={definitionId} className="text-sm leading-relaxed text-text-secondary">
                {entry.definition}
              </p>
              {entry.example && (
                <div className="flex flex-col gap-1 rounded-field bg-surface p-2">
                  <p className="text-xs font-semibold tracking-wide text-text-muted uppercase">
                    Example
                  </p>
                  <p className="text-sm leading-relaxed text-text-secondary">{entry.example}</p>
                </div>
              )}
              <Link
                ref={handleLinkRef}
                href={`/glossary#${entry.id}`}
                className="inline-flex min-h-11 items-center text-sm font-medium text-primary underline underline-offset-2 hover:text-primary-hover"
              >
                Open in glossary
              </Link>
            </PopoverPopup>
          </PopoverPositioner>
        </PopoverPortal>
      )}
    </Popover>
  );
}
