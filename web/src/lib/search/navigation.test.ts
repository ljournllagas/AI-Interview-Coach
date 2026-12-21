// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from "vitest";

import { notifySearchNavigation, SEARCH_NAVIGATE_EVENT } from "./navigation";

afterEach(() => {
  vi.restoreAllMocks();
});

describe("search navigation helper", () => {
  it("exports_the_shared_event_name", () => {
    expect(SEARCH_NAVIGATE_EVENT).toBe("app:search-navigate");
  });

  it("dispatches_the_deep_link_detail_on_window", () => {
    const listener = vi.fn();
    window.addEventListener(SEARCH_NAVIGATE_EVENT, listener);

    notifySearchNavigation("/interviews/123#report-score");

    expect(listener).toHaveBeenCalledOnce();
    const event = listener.mock.calls[0][0] as CustomEvent<string>;
    expect(event.type).toBe("app:search-navigate");
    expect(event.detail).toBe("/interviews/123#report-score");
    window.removeEventListener(SEARCH_NAVIGATE_EVENT, listener);
  });
});
