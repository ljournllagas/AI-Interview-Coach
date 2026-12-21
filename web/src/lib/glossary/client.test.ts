// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";

import { loadGlossary } from "./client";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

beforeEach(() => {
  apiFetchMock.mockReset();
});

describe("loadGlossary", () => {
  it("fetches the glossary endpoint with the signal and normalizes the payload", async () => {
    const controller = new AbortController();
    apiFetchMock.mockResolvedValue([
      {
        id: "idempotency",
        term: "Idempotency",
        definition: "Repeating a request has the same effect as sending it once.",
        aliases: ["idempotent", 5],
        extra: true,
      },
      { id: "bad" },
    ]);

    const result = await loadGlossary(controller.signal);

    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/glossary", { signal: controller.signal });
    expect(result).toHaveLength(1);
    expect(result[0]).toMatchObject({
      id: "idempotency",
      term: "Idempotency",
      aliases: ["idempotent"],
      example: null,
    });
    expect("extra" in result[0]).toBe(false);
  });

  it("normalizes non-array payloads to an empty list", async () => {
    apiFetchMock.mockResolvedValue({ not: "an array" });

    await expect(loadGlossary()).resolves.toEqual([]);
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/glossary", { signal: undefined });
  });

  it("propagates fetch errors", async () => {
    apiFetchMock.mockRejectedValue(new Error("offline"));

    await expect(loadGlossary()).rejects.toThrow("offline");
  });
});
