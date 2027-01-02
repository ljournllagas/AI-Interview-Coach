import { describe, expect, it } from "vitest";

import { isLatestUnread, latestUpdate, updates, type Update } from "./updates";

describe("updates file", () => {
  it("has_unique_ids_in_the_format_the_api_accepts", () => {
    expect(new Set(updates.map((update) => update.id)).size).toBe(updates.length);
    for (const update of updates) expect(update.id).toMatch(/^[a-z0-9-]{1,40}$/);
  });

  it("is_in_newest_first_order", () => {
    const times = updates.map((update) => Date.parse(update.publishedAt));

    for (let index = 1; index < times.length; index++) {
      expect(times[index - 1]).toBeGreaterThan(times[index]);
    }
    expect(latestUpdate).toBe(updates[0]);
  });

  it("links_only_to_local_paths", () => {
    for (const { link } of updates) if (link) expect(link.href).toMatch(/^\/(?!\/)/);
  });

  it("starts_with_the_junior_dotnet_drills_update", () => {
    expect(updates[0].id).toBe("2027-01-junior-dotnet-drills");
    expect(updates[0].link).toEqual({
      href: "/drills?profile=dotnet-backend-engineer",
      label: "Open the .NET drills",
    });
  });

  it("has_at_least_four_updates", () => {
    expect(updates.length).toBeGreaterThanOrEqual(4);
  });
});

describe("isLatestUnread", () => {
  const list = [
    { id: "b", publishedAt: "2026-12-20T00:00:00Z", title: "B", body: "B" },
    { id: "a", publishedAt: "2026-12-10T00:00:00Z", title: "A", body: "A" },
  ] satisfies Update[];

  it.each([
    [null, "2026-12-01T00:00:00Z", true],
    ["a", "2026-12-01T00:00:00Z", true],
    ["b", "2026-12-01T00:00:00Z", false],
    ["z", "2026-12-01T00:00:00Z", false],
    [null, "2026-12-21T00:00:00Z", false],
    [null, "2026-12-20T00:00:00+00:00", true],
    [undefined, undefined, false],
  ])("seen %s, account created %s: %s", (whatsNewSeenId, accountCreatedAt, unread) => {
    expect(isLatestUnread({ whatsNewSeenId, accountCreatedAt }, list)).toBe(unread);
  });
});
