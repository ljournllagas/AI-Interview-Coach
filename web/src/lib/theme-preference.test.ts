import { describe, expect, it, vi } from "vitest";

import { effectiveTheme } from "./theme-preference";

describe("effectiveTheme", () => {
  it("uses the browser-local choice before sign-in", async () => {
    const account = vi.fn(async () => "light" as const);

    await expect(effectiveTheme(false, "dark", account)).resolves.toBe("dark");
    expect(account).not.toHaveBeenCalled();
  });

  it("falls back to system when no local choice exists", async () => {
    await expect(effectiveTheme(false, undefined, async () => "dark")).resolves.toBe("system");
    await expect(effectiveTheme(false, "sepia", async () => "dark")).resolves.toBe("system");
  });

  it("lets the account setting win over a local choice once signed in", async () => {
    await expect(effectiveTheme(true, "dark", async () => "light")).resolves.toBe("light");
  });

  it("falls back to system when the account lookup fails", async () => {
    await expect(
      effectiveTheme(true, "dark", async () => {
        throw new Error("not ready");
      }),
    ).resolves.toBe("system");
  });
});
