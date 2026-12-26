import { describe, expect, it } from "vitest";

import { navItems, pageShortTitle, pageTitle } from "./nav";

describe("practice drill titles", () => {
  it("names /practice/{id} Practice drill instead of the app fallback", () => {
    expect(pageTitle("/practice/drill-1")).toBe("Practice drill");
    expect(pageShortTitle("/practice/drill-1")).toBe("Practice");
    expect(navItems.some((item) => item.href.startsWith("/practice"))).toBe(false);
  });

  it("names /job-interviews/{id} Interview plan instead of the app fallback", () => {
    expect(pageTitle("/job-interviews/row-1")).toBe("Interview plan");
    expect(pageShortTitle("/job-interviews/row-1")).toBe("Plan");
  });

  it("keeps the fallback for unknown routes", () => {
    expect(pageTitle("/unknown")).toBe("Interview Coach");
  });
});
