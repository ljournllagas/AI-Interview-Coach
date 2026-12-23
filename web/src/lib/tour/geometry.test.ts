import { describe, expect, it } from "vitest";

import {
  cursorMoveMs,
  cursorPoint,
  keepCursorVisible,
  placeBubble,
  typedLength,
  type Box,
} from "./geometry";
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
  const viewport = { width: 390, height: 844 };
  const bubble = { width: 320, height: 122 };

  it.each([
    ["ends beside the bubble", { left: 16, top: 96, width: 358, height: 600 }],
    ["continues below the bar", { left: 16, top: 144, width: 358, height: 900 }],
    ["fits above the bubble", { left: 16, top: 96, width: 358, height: 200 }],
    ["leaves room only above", { left: 16, top: 300, width: 358, height: 700 }],
  ])("shows_the_cursor_on_a_target_that_%s", (_, target) => {
    const place = placeBubble({ target, bubble, viewport, barHeight });
    const { y } = keepCursorVisible(cursorPoint(target, viewport), {
      targetTop: target.top,
      bubble: { ...place, ...bubble },
      floor: viewport.height - barHeight,
    });

    // The icon is 28px high and starts 5px above its point.
    expect(y - 5 >= place.top + bubble.height || y + 23 <= place.top).toBe(true);
    expect(y).toBeGreaterThanOrEqual(target.top);
    expect(y).toBeLessThanOrEqual(target.top + target.height);
    expect(y + 23).toBeLessThanOrEqual(viewport.height - barHeight);
  });
});
