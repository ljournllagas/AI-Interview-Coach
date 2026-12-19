import { describe, expect, it, vi } from "vitest";

import PrivatePage from "./page";

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
}));

describe("PrivatePage", () => {
  it("redirects to sign in", () => {
    expect(() => PrivatePage()).toThrow("redirect:/signin");
  });
});
