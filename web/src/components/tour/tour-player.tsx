"use client";

import { Dialog } from "@base-ui/react/dialog";
import { Loader2, MousePointer2 } from "lucide-react";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useMemo, useRef, useState } from "react";

import { BrandTile } from "@/components/app-shell/brand-mark";
import { Button } from "@/components/ui/button";
import {
  cursorMoveMs,
  cursorPoint,
  keepCursorVisible,
  placeBubble,
  typedLength,
  type Box,
} from "@/lib/tour/geometry";
import { findTarget, readPageState } from "@/lib/tour/page-state";
import {
  interviewStopIndex,
  resolveStop,
  tourStops,
  type OpenInterview,
} from "@/lib/tour/stops";
import { useFocusTrap } from "@/lib/use-focus-trap";
import { cn } from "@/lib/utils";

export type TourOutcome = "finished" | "skipped" | "aborted";

type View = {
  ready: boolean;
  /** The cursor is on its way to the target; after that it follows without delay. */
  moving: boolean;
  typed: number;
  box: Box | null;
  cursor: { x: number; y: number };
  bubble: { left: number; top: number };
};

const litPadding = 6;
const last = tourStops.length - 1;

/** `openInterview` must never reject. `onEnd` is called one time. */
export default function TourPlayer({
  openInterview,
  onEnd,
}: {
  openInterview: Promise<OpenInterview>;
  onEnd: (outcome: TourOutcome) => void;
}) {
  const router = useRouter();
  const pathname = usePathname();
  const [{ index, startPath }, setStep] = useState({ index: 0, startPath: pathname });
  // A skip returns the learner to the page where the tour started, with its query and hash.
  const [origin] = useState(() => ({
    path: pathname,
    href: `${window.location.pathname}${window.location.search}${window.location.hash}`,
  }));
  const [interview, setInterview] = useState<OpenInterview | null>(null);
  const [reducedMotion] = useState(
    () => window.matchMedia("(prefers-reduced-motion: reduce)").matches,
  );
  const [view, setView] = useState<View>(() => ({
    ready: false,
    moving: false,
    typed: 0,
    box: null,
    cursor: { x: window.innerWidth / 2, y: window.innerHeight / 2 },
    bubble: { left: 0, top: 0 },
  }));

  const popupRef = useRef<HTMLDivElement>(null);
  const continueRef = useRef<HTMLButtonElement>(null);
  const bubbleRef = useRef<HTMLDivElement>(null);
  const barRef = useRef<HTMLDivElement>(null);
  const readyAt = useRef<number | null>(null);
  const completed = useRef(false);
  const ended = useRef(false);
  useFocusTrap(popupRef);

  // Only one stop depends on the open Interview, and it waits for the answer.
  const openState = index === interviewStopIndex ? interview : "none";
  const stop = useMemo(
    () => (openState === null ? null : resolveStop(index, openState)),
    [index, openState],
  );
  const message = stop?.message ?? "";
  const messageDone = view.ready && view.typed >= message.length;

  const end = (outcome: TourOutcome) => {
    if (ended.current) return;
    ended.current = true;
    onEnd(outcome);
  };
  const endRef = useRef(end);
  useEffect(() => {
    endRef.current = end;
  });

  // The tour scrolls to its targets; leave the page at the top, where the first action is.
  const endAtTop = (outcome: TourOutcome) => {
    window.scrollTo({ top: 0, behavior: "instant" });
    end(outcome);
  };

  const leave = () => {
    if (index === last) {
      endAtTop("finished");
      return;
    }
    endAtTop("skipped");
    if (pathname !== origin.path) router.replace(origin.href);
  };

  const advance = () => {
    if (!view.ready) return;
    if (!messageDone) {
      completed.current = true;
      return;
    }
    if (index === last) {
      endAtTop("finished");
      return;
    }

    readyAt.current = null;
    completed.current = false;
    setView((current) => ({ ...current, ready: false, moving: false, typed: 0, box: null }));
    setStep({ index: index + 1, startPath: pathname });
  };

  useEffect(() => {
    let mounted = true;
    void openInterview.then((result) => {
      if (mounted) setInterview(result);
    });

    return () => {
      mounted = false;
    };
  }, [openInterview]);

  useEffect(() => {
    if (stop?.page && pathname === startPath && pathname !== stop.page) router.replace(stop.page);
  }, [router, stop, startPath, pathname]);

  // One loop reads the page and draws the stop, so the light follows each scroll and resize.
  useEffect(() => {
    if (!stop) return;

    let frame = 0;
    const draw = () => {
      const state = readPageState({ page: stop.page, startPath, path: pathname, root: document });
      if (state === "failed") {
        endRef.current("aborted");
        return;
      }

      frame = requestAnimationFrame(draw);
      if (state === "loading" && readyAt.current === null) return;

      const now = performance.now();
      const barHeight = barRef.current?.offsetHeight ?? 0;
      const viewport = { width: document.documentElement.clientWidth, height: window.innerHeight };
      const target = findTarget(stop, document);
      if (readyAt.current === null) {
        readyAt.current = now;
        const rect = target?.getBoundingClientRect();
        // The scroll margin of a card is the space that the sticky header takes.
        const minTop = target ? parseFloat(getComputedStyle(target).scrollMarginTop) || 0 : 0;
        if (rect && (rect.top < minTop || rect.bottom > viewport.height - barHeight)) {
          target?.scrollIntoView({ block: "start", behavior: "instant" });
        }
      }

      const rect = target?.getBoundingClientRect();
      const box = rect
        ? { left: rect.left, top: rect.top, width: rect.width, height: rect.height }
        : null;
      const elapsed = now - readyAt.current;
      const bubbleSize = {
        width: bubbleRef.current?.offsetWidth ?? 0,
        height: bubbleRef.current?.offsetHeight ?? 0,
      };
      const bubble = placeBubble({ target: box, bubble: bubbleSize, viewport, barHeight });
      const cursor = cursorPoint(box, viewport);
      const next: View = {
        ready: true,
        moving: !reducedMotion && elapsed < cursorMoveMs,
        typed:
          reducedMotion || completed.current
            ? stop.message.length
            : typedLength(stop.message, Math.max(0, elapsed - cursorMoveMs)),
        box,
        cursor: box
          ? keepCursorVisible(cursor, {
              targetTop: box.top,
              bubble: { ...bubble, ...bubbleSize },
              floor: viewport.height - barHeight,
            })
          : cursor,
        bubble,
      };
      setView((current) => (JSON.stringify(current) === JSON.stringify(next) ? current : next));
    };
    frame = requestAnimationFrame(draw);

    return () => cancelAnimationFrame(frame);
  }, [stop, startPath, pathname, reducedMotion]);

  useEffect(() => {
    continueRef.current?.focus();
  }, [index]);

  useEffect(() => {
    const skip = () => endRef.current("skipped");
    // A new page can take the focus after the dialog has opened.
    const keepFocus = (event: FocusEvent) => {
      if (!popupRef.current?.contains(event.target as Node)) continueRef.current?.focus();
    };
    window.addEventListener("popstate", skip);
    document.addEventListener("focusin", keepFocus);

    return () => {
      window.removeEventListener("popstate", skip);
      document.removeEventListener("focusin", keepFocus);
    };
  }, []);

  const bubbleShown = view.ready && (!view.moving || view.typed > 0);

  return (
    <Dialog.Root
      open
      modal="trap-focus"
      disablePointerDismissal
      onOpenChange={(open, details) => {
        if (!open && details.reason === "escape-key") leave();
      }}
    >
      <Dialog.Portal>
        <Dialog.Popup
          ref={popupRef}
          aria-label="Product tour"
          aria-modal="true"
          initialFocus={continueRef}
          finalFocus={() => document.querySelector<HTMLElement>('[data-tour="account-menu"]')}
          className="fixed inset-0 z-[60] cursor-pointer overflow-hidden outline-none select-none print:hidden"
          onMouseDown={(event) => event.preventDefault()}
          onClick={advance}
          onKeyDown={(event) => {
            const forward = event.key === "ArrowRight";
            if (event.repeat && (forward || event.key === "Enter" || event.key === " ")) {
              // Without this, a held key sends one click after another.
              event.preventDefault();
              return;
            }
            if (forward) {
              event.preventDefault();
              advance();
            }
          }}
        >
          <div
            aria-hidden
            data-tour-light
            className={cn(
              "pointer-events-none fixed top-0 left-0",
              view.box
                ? "rounded-field shadow-[0_0_0_9999px_var(--tour-dim)] outline-2 outline-stage-mint-strong"
                : "inset-0 bg-[var(--tour-dim)]",
            )}
            style={
              view.box
                ? {
                    width: view.box.width + litPadding * 2,
                    height: view.box.height + litPadding * 2,
                    transform: `translate(${view.box.left - litPadding}px, ${view.box.top - litPadding}px)`,
                  }
                : undefined
            }
          />

          <div
            ref={bubbleRef}
            aria-hidden
            data-tour-bubble
            className={cn(
              "pointer-events-none fixed top-0 left-0 flex w-80 max-w-[calc(100vw-1.5rem)] flex-col gap-2.5 rounded-card border border-border bg-popover p-4 text-popover-foreground shadow-[var(--shadow-overlay)] transition-opacity duration-[var(--duration-normal)]",
              bubbleShown ? "opacity-100" : "opacity-0",
            )}
            style={{ transform: `translate(${view.bubble.left}px, ${view.bubble.top}px)` }}
          >
            <span className="flex items-center gap-2.5 font-heading text-sm font-semibold">
              <BrandTile />
              Coach
            </span>
            {/* The hidden rest keeps the bubble at its full size while the message types. */}
            <p className="text-base leading-relaxed">
              <span data-typed>{message.slice(0, view.typed)}</span>
              <span className="invisible">{message.slice(view.typed)}</span>
            </p>
          </div>

          <MousePointer2
            aria-hidden
            data-tour-cursor
            className={cn(
              "pointer-events-none fixed top-0 left-0 size-7 fill-[var(--palette-mint-400)] stroke-[var(--palette-neutral-950)] drop-shadow-md",
              // Without a lit element there is nothing to point at.
              view.ready && !view.box && "opacity-0",
              view.moving &&
                "transition-transform duration-[var(--duration-tour)] ease-[var(--ease-standard)]",
            )}
            style={{ transform: `translate(${view.cursor.x - 5}px, ${view.cursor.y - 5}px)` }}
          />

          <p aria-live="polite" className="sr-only">
            {view.ready ? `Step ${index + 1} of ${tourStops.length}. ${message}` : ""}
          </p>

          <div
            ref={barRef}
            data-tour-bar
            className="fixed inset-x-0 bottom-0 flex flex-col items-center gap-3 border-t border-white/10 bg-stage-card px-4 pt-3 pb-[max(0.75rem,env(safe-area-inset-bottom))] text-stage-text md:grid md:grid-cols-[1fr_auto_1fr] md:px-8"
          >
            <span aria-hidden className="flex gap-1.5">
              {tourStops.map((entry, mark) => (
                <span
                  key={entry.message}
                  data-tour-mark
                  className={cn(
                    "h-1 w-5 rounded-full",
                    mark <= index ? "bg-stage-mint-strong" : "bg-white/20",
                  )}
                />
              ))}
            </span>
            <span className="flex items-center gap-2 md:contents">
              <Button
                ref={continueRef}
                type="button"
                variant="stage"
                className="min-w-56 focus-visible:ring-stage-mint-strong focus-visible:ring-offset-stage-from aria-disabled:cursor-default aria-disabled:opacity-60"
                aria-disabled={!view.ready}
              >
                {!view.ready && <Loader2 aria-hidden className="animate-spin" />}
                {view.ready
                  ? `Tap anywhere to ${index === last ? "finish" : "continue"}`
                  : "Loading…"}
              </Button>
              {index !== last && (
                <Button
                  type="button"
                  variant="stageGhost"
                  className="md:justify-self-end"
                  onClick={(event) => {
                    event.stopPropagation();
                    leave();
                  }}
                >
                  Skip
                </Button>
              )}
            </span>
          </div>
        </Dialog.Popup>
      </Dialog.Portal>
    </Dialog.Root>
  );
}
