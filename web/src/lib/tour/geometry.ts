export type Box = { left: number; top: number; width: number; height: number };
type Size = { width: number; height: number };

const edge = 12;
const gap = 16;
/** The size of the icon; its tip is 5px inside the corner. */
const cursorSize = 28;

/** Matches `--duration-tour`. */
export const cursorMoveMs = 600;

const clamp = (value: number, min: number, max: number) => Math.max(min, Math.min(value, max));

/** Where the cursor tip lands: near the start of the bottom edge, or the centre without a target. */
export function cursorPoint(target: Box | null, viewport: Size): { x: number; y: number } {
  if (!target) return { x: viewport.width / 2, y: viewport.height / 2 };

  return {
    x: clamp(target.left + Math.min(target.width - 12, 160), 0, viewport.width),
    y: clamp(target.top + target.height - Math.min(12, target.height / 2), 0, viewport.height),
  };
}

/** Moves a cursor that would cover the bubble or go under the control bar to just above the bubble. */
export function keepCursorVisible(
  cursor: { x: number; y: number },
  { targetTop, bubble, floor }: { targetTop: number; bubble: Box; floor: number },
): { x: number; y: number } {
  const coversBubble =
    cursor.x + cursorSize > bubble.left &&
    cursor.x < bubble.left + bubble.width &&
    cursor.y + cursorSize > bubble.top &&
    cursor.y < bubble.top + bubble.height;
  if (!coversBubble && cursor.y <= floor - cursorSize) return cursor;

  return { x: cursor.x, y: Math.max(targetTop + edge, bubble.top - cursorSize) };
}

/** Puts the bubble right of, below, above or left of the target, always above the control bar. */
export function placeBubble({
  target,
  bubble,
  viewport,
  barHeight,
}: {
  target: Box | null;
  bubble: Size;
  viewport: Size;
  barHeight: number;
}): { left: number; top: number } {
  const floor = viewport.height - barHeight;
  if (!target) {
    return { left: (viewport.width - bubble.width) / 2, top: (floor - bubble.height) / 2 };
  }

  const maxLeft = viewport.width - edge - bubble.width;
  const maxTop = floor - edge - bubble.height;
  const cursor = cursorPoint(target, viewport);
  const alongside = clamp(target.top, edge, maxTop);
  const inline = clamp(cursor.x, edge, maxLeft);

  const right = { left: target.left + target.width + gap, top: alongside };
  const below = { left: inline, top: target.top + target.height + gap };
  const above = { left: inline, top: target.top - gap - bubble.height };
  const left = { left: target.left - gap - bubble.width, top: alongside };

  return (
    [right, below, above, left].find(
      (place) =>
        place.left >= edge && place.left <= maxLeft && place.top >= edge && place.top <= maxTop,
    ) ?? { left: below.left, top: clamp(below.top, edge, maxTop) }
  );
}

/** How many characters of the message show after `elapsedMs`; every message ends within 1.8 s. */
export function typedLength(message: string, elapsedMs: number): number {
  const perCharacter = Math.min(30, 1800 / message.length);

  return Math.min(message.length, Math.floor(elapsedMs / perCharacter));
}
