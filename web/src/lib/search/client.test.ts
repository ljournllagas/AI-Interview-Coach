// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";

import { searchContent } from "./client";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

beforeEach(() => {
  apiFetchMock.mockReset();
});

describe("searchContent", () => {
  it("throws_locally_for_blank_query_without_fetching", async () => {
    for (const q of ["", "   ", "\t\n"]) {
      await expect(
        searchContent({ q, type: "all", profile: "all", level: "all" }),
      ).rejects.toThrow("Search query is required.");
    }
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("trims_query_and_omits_all_filters_with_default_paging", async () => {
    apiFetchMock.mockResolvedValue({ items: [] });

    const result = await searchContent({
      q: "  async queues  ",
      type: "all",
      profile: "all",
      level: "all",
    });

    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/search?q=async+queues&limit=20&offset=0",
      { signal: undefined },
    );
    expect(result).toEqual({
      items: [],
      totalCount: 0,
      limit: 20,
      offset: 0,
      hasMore: false,
      groups: [],
    });
  });

  it("orders_filters_and_encodes_special_characters", async () => {
    apiFetchMock.mockResolvedValue({ items: [] });

    await searchContent({
      q: "100% a&b #c: d",
      type: "coding_challenge",
      profile: "dotnet-backend-engineer",
      level: "senior",
      limit: 50,
      offset: 200,
    });

    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/search?q=100%25+a%26b+%23c%3A+d&type=coding_challenge&profile=dotnet-backend-engineer&level=senior&limit=50&offset=200",
      { signal: undefined },
    );
  });

  it("passes_signal_and_normalizes_response", async () => {
    const controller = new AbortController();
    apiFetchMock.mockResolvedValue({
      items: [
        {
          id: "drill-1",
          type: "drill",
          title: "Drill",
          snippet: "",
          deepLink: "/drills?drill=drill-1",
          extra: true,
        },
        { id: "bad" },
      ],
      totalCount: 4,
      limit: 20,
      offset: 0,
      hasMore: true,
      groups: [{ type: "drill", count: 4 }, { type: "bogus", count: 9 }],
    });

    const result = await searchContent(
      { q: "drill", type: "drill", profile: "all", level: "junior" },
      controller.signal,
    );

    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/search?q=drill&type=drill&level=junior&limit=20&offset=0",
      { signal: controller.signal },
    );
    expect(result.totalCount).toBe(4);
    expect(result.hasMore).toBe(true);
    expect(result.items).toHaveLength(1);
    expect(result.items[0].type).toBe("drill");
    expect(result.groups).toEqual([{ type: "drill", count: 4 }]);
  });

  it("propagates_api_errors", async () => {
    apiFetchMock.mockRejectedValue(new Error("boom"));

    await expect(
      searchContent({ q: "x", type: "all", profile: "all", level: "all" }),
    ).rejects.toThrow("boom");
  });
});
