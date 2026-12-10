import { NextRequest } from "next/server";
import { describe, expect, it } from "vitest";

import { proxy } from "./proxy";

describe("proxy", () => {
  it("sets_x_pathname_with_search", () => {
    const response = proxy(new NextRequest("https://app.test/settings?x=1"));

    expect(response.headers.get("x-middleware-request-x-pathname")).toBe("/settings?x=1");
  });
});
