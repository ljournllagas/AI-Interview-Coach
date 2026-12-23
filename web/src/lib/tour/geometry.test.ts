import { describe, expect, it } from "vitest";

import { cursorMoveMs, cursorPoint, keepCursorVisible, placeBubble, typedLength, type Box } from "./geometry";
import { tourStops } from "./stops";

const barHeight = 88;
const viewports = [
  { width: 320, height: 568 },
  { width: 768, height: 650 },
  { width: 1280, height: 800 },
];

function targets({ width, height }: { width: number; height: number }): Array<[string, Box | null]> {
  return [
    ["top left", { left: 0, top: 0, width: 120, height: 44 }],
    ["top right", { left: width - 44, top: 0, width: 44, height: 44 }],
    ["bottom left", { left: 0, top: height - 44, width: 120, height: 44 }],
    ["bottom right", { left: width - 44, top: height - 44, width: 44, height: 44 }],
    ["full width", { left: 0, top: 200, width, height: 80 }],
    ["taller than the viewport", { left: 16, top: -200, width: width - 32, height: height + 400 }],
    ["nothing", null],
  ];
}

describe.each(viewports)("$width by $height", (viewport) => {
  const bubble = { width: Math.min(320, viewport.width - 24), height: 130 };

  it.each(targets(viewport))("keeps the bubble and cursor inside for %s", (_, target) => {
    const { left, top } = placeBubble({ target, bubble, viewport, barHeight });
    expect(left).toBeGreaterThanOrEqual(12);
    expect(top).toBeGreaterThanOrEqual(12);
    expect(left + bubble.width).toBeLessThanOrEqual(viewport.width - 12);
    expect(top + bubble.height).toBeLessThanOrEqual(viewport.height - barHeight - 12);

    const point = cursorPoint(target, viewport);
    expect(point.x).toBeGreaterThanOrEqual(0);
    expect(point.x).toBeLessThanOrEqual(viewport.width);
    expect(point.y).toBeGreaterThanOrEqual(0);
    expect(point.y).toBeLessThanOrEqual(viewport.height);
  });

  it("centres_the_bubble_and_cursor_without_a_target", () => {
    expect(placeBubble({ target: null, bubble, viewport, barHeight })).toEqual({
      left: (viewport.width - bubble.width) / 2,
      top: (viewport.height - barHeight - bubble.height) / 2,
    });
    expect(cursorPoint(null, viewport)).toEqual({ x: viewport.width / 2, y: viewport.height / 2 });
  });
});

it("puts_the_bubble_beside_a_menu_item_without_covering_it", () => {
  const target = { left: 12, top: 200, width: 232, height: 44 };
  const place = placeBubble({
    target,
    bubble: { width: 320, height: 130 },
    viewport: { width: 1280, height: 800 },
    barHeight,
  });

  expect(place.left).toBe(12 + 232 + 16);
});

it("types_each_message_within_two_seconds", () => {
  for (const { message } of tourStops) {
    expect(typedLength(message, 0)).toBe(0);
    expect(typedLength(message, 300)).toBeGreaterThan(0);
    expect(typedLength(message, 300)).toBeLessThan(message.length);
    expect(typedLength(message, 2000)).toBe(message.length);
  }
  expect(cursorMoveMs).toBeLessThanOrEqual(600);
});

describe("keepCursorVisible", () => {
  const cover = { targetTop: 144, bubbleTop: 343, floor: 483 };

  it("moves_a_cursor_under_the_bar_to_just_above_the_bubble", () => {
    expect(keepCursorVisible({ x: 168, y: 568 }, cover)).toEqual({ x: 168, y: 315 });
  });

  it("keeps_a_visible_cursor_and_never_leaves_the_target", () => {
    expect(keepCursorVisible({ x: 168, y: 300 }, cover)).toEqual({ x: 168, y: 300 });
    expect(keepCursorVisible({ x: 168, y: 568 }, { ...cover, targetTop: 400 }).y).toBe(412);
  });
});
