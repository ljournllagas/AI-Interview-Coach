// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from "vitest";

import { findTarget, readPageState } from "./page-state";

const heading = '<main id="main-content"><h1>Study</h1></main>';
const skeleton = '<main id="main-content"></main>';
const error = '<main id="main-content"><div data-app-state="error"><h1>Error</h1></div></main>';
const connecting = '<main data-app-state="connecting"></main>';

function read(html: string, path: string, page: string | null = "/study") {
  document.body.innerHTML = html;
  return readPageState({ page, startPath: "/", path, root: document });
}

describe("readPageState", () => {
  it.each([
    ["the start path, not the page", heading, "/", "/study", "loading"],
    ["the page without an h1", skeleton, "/study", "/study", "loading"],
    ["the page with an h1", heading, "/study", "/study", "ready"],
    ["a stop without a page, on the start path", heading, "/", null, "ready"],
    ["the error screen", error, "/study", "/study", "failed"],
    ["the connecting screen", connecting, "/study", "/study", "failed"],
    ["another path", heading, "/drills", "/study", "failed"],
    ["a stop without a page, on another path", heading, "/drills", null, "failed"],
    // The tour can start from an error screen and must be able to leave it.
    ["the error screen of the page it is leaving", error, "/", "/study", "loading"],
  ])("%s", (_, html, path, page, state) => {
    expect(read(html, path, page)).toBe(state);
  });
});

describe("findTarget", () => {
  const stop = { page: "/study", target: ".item", fallbackToHeading: true, message: "" };

  afterEach(() => vi.restoreAllMocks());

  // jsdom has no layout, so an element counts as visible unless it is marked hidden.
  function show(html: string) {
    document.body.innerHTML = html;
    vi.spyOn(Element.prototype, "getClientRects").mockImplementation(function (this: Element) {
      return { length: this.hasAttribute("data-hidden") ? 0 : 1 } as DOMRectList;
    });
  }

  it("prefers_the_visible_match", () => {
    show(`<a class="item" data-hidden></a><a class="item" id="seen"></a>${heading}`);
    expect(findTarget(stop, document)?.id).toBe("seen");
  });

  it("falls_back_to_the_heading_only_when_the_stop_allows_it", () => {
    show(`<a class="item" data-hidden></a>${heading}`);
    expect(findTarget(stop, document)?.tagName).toBe("H1");
    expect(findTarget({ ...stop, fallbackToHeading: false }, document)).toBeNull();
  });
});
