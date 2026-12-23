// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";

import {
  requestPrepBankExplainer,
  requestReportItemExplainer,
  requestStudyLessonExplainer,
  requestStudyReferenceExplainer,
} from "./client";
import type { ReportExplainerItem } from "./types";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const validCitation = { kind: "lesson", sourceId: "lesson:1", label: "Lesson 1" };

function payload(mode: "simpler" | "example" | "why" = "simpler", overrides: Record<string, unknown> = {}) {
  return {
    mode,
    explanation: "  Text  ",
    citations: [validCitation],
    ...overrides,
  };
}

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(() => {
  vi.clearAllMocks();
});

describe("explainer client requests", () => {
  it("requests a lesson explanation with and without a section index", async () => {
    apiFetchMock.mockResolvedValue(payload("simpler"));
    await requestStudyLessonExplainer("lesson-1", "simpler", null);
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/explainer/study-lessons/lesson-1", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ mode: "simpler" }),
    });

    apiFetchMock.mockClear();
    await requestStudyLessonExplainer("lesson-1", "simpler", 0);
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/explainer/study-lessons/lesson-1", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ mode: "simpler", sectionIndex: 0 }),
    });

    apiFetchMock.mockClear();
    await requestStudyLessonExplainer("lesson-1", "simpler", 1);
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/explainer/study-lessons/lesson-1", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ mode: "simpler", sectionIndex: 1 }),
    });
  });

  it("requests a reference explanation", async () => {
    apiFetchMock.mockResolvedValue(payload("why"));
    await requestStudyReferenceExplainer("ref-1", "why");
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/explainer/study-reference-docs/ref-1", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ mode: "why" }),
    });
  });

  it("requests a Prep Bank explanation with encoded route segments", async () => {
    apiFetchMock.mockResolvedValue(payload("example"));
    await requestPrepBankExplainer("dotnet-backend-engineer", "p:q:1", "example");
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/explainer/prep-bank/dotnet-backend-engineer/p%3Aq%3A1",
      {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ mode: "example" }),
      },
    );

    apiFetchMock.mockClear();
    await requestPrepBankExplainer("dotnet-backend-engineer", "p q", "example");
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/explainer/prep-bank/dotnet-backend-engineer/p%20q",
      expect.objectContaining({ method: "POST" }),
    );
  });

  it.each<[mode: "simpler" | "example" | "why", item: ReportExplainerItem]>([
    ["why", { itemKind: "report_dimension", dimensionKey: "dotnet.caching" }],
    ["simpler", { itemKind: "priority_improvement", itemIndex: 0 }],
    ["example", { itemKind: "turn_improvement", turnId: "t1", itemIndex: 0 }],
    ["why", { itemKind: "stronger_answer", turnId: "t1" }],
  ])("requests a %s report item explanation with only its own fields", async (mode, item) => {
    apiFetchMock.mockResolvedValue(payload(mode));

    const result = await requestReportItemExplainer("i/1", mode, item);

    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/explainer/interviews/i%2F1/report-items", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ mode, ...item }),
    });
    expect(result).toEqual({ mode, explanation: "Text", citations: [validCitation] });
  });
});

describe("explainer client response validation", () => {
  it("trims the explanation and citation fields", async () => {
    apiFetchMock.mockResolvedValue({
      mode: "simpler",
      explanation: "  Text  ",
      citations: [{ kind: " lesson ", sourceId: " lesson:1 ", label: " Lesson 1 " }],
    });

    await expect(requestStudyLessonExplainer("lesson-1", "simpler", null)).resolves.toEqual({
      mode: "simpler",
      explanation: "Text",
      citations: [{ kind: "lesson", sourceId: "lesson:1", label: "Lesson 1" }],
    });
  });

  it.each([
    ["null", null],
    ["array", []],
    ["number", 42],
    ["string", "text"],
  ])("rejects a %s payload", async (_name, value) => {
    apiFetchMock.mockResolvedValue(value);
    await expect(requestStudyLessonExplainer("lesson-1", "simpler", null)).rejects.toThrow(
      "Invalid explainer response.",
    );
  });

  it.each([
    ["mode mismatch", payload("simpler", { mode: "why" })],
    ["missing mode", { explanation: "Text", citations: [validCitation] }],
    ["non-string mode", payload("simpler", { mode: 1 })],
    ["non-string explanation", payload("simpler", { explanation: 42 })],
    ["blank explanation", payload("simpler", { explanation: "   " })],
    ["citations not array", payload("simpler", { citations: {} })],
    ["citations null", payload("simpler", { citations: null })],
    ["empty citations", payload("simpler", { citations: [] })],
    ["malformed citations", payload("simpler", { citations: [null, {}, { kind: "", sourceId: "x", label: "y" }, { kind: "a", sourceId: "b", label: "  " }, { kind: 1, sourceId: "b", label: "c" }] })],
  ])("rejects %s", async (_name, body) => {
    apiFetchMock.mockResolvedValue(body);
    await expect(requestStudyLessonExplainer("lesson-1", "simpler", null)).rejects.toThrow(
      "Invalid explainer response.",
    );
  });

  it("drops malformed citations and keeps valid ones", async () => {
    apiFetchMock.mockResolvedValue(
      payload("simpler", {
        citations: [
          null,
          { kind: "lesson", sourceId: "l", label: "L" },
          { kind: "", sourceId: "x", label: "y" },
          { kind: "a", sourceId: "b", label: "  " },
        ],
      }),
    );

    await expect(requestStudyLessonExplainer("lesson-1", "simpler", null)).resolves.toEqual({
      mode: "simpler",
      explanation: "Text",
      citations: [{ kind: "lesson", sourceId: "l", label: "L" }],
    });
  });

  it("caps valid citations at four in order without client dedupe", async () => {
    apiFetchMock.mockResolvedValue(
      payload("simpler", {
        citations: [1, 2, 3, 4, 5].map((index) => ({
          kind: "prep_bank",
          sourceId: `prep:${index}`,
          label: `Prep ${index}`,
        })),
      }),
    );

    const capped = await requestStudyLessonExplainer("lesson-1", "simpler", null);
    expect(capped.citations).toEqual([
      { kind: "prep_bank", sourceId: "prep:1", label: "Prep 1" },
      { kind: "prep_bank", sourceId: "prep:2", label: "Prep 2" },
      { kind: "prep_bank", sourceId: "prep:3", label: "Prep 3" },
      { kind: "prep_bank", sourceId: "prep:4", label: "Prep 4" },
    ]);

    apiFetchMock.mockResolvedValue(
      payload("simpler", {
        citations: [
          { kind: "lesson", sourceId: "lesson:1", label: "One" },
          { kind: "lesson", sourceId: "lesson:1", label: "One" },
        ],
      }),
    );
    const duplicated = await requestStudyLessonExplainer("lesson-1", "simpler", null);
    expect(duplicated.citations).toHaveLength(2);
  });

  it("does not read or write browser storage", async () => {
    const getItem = vi.spyOn(Storage.prototype, "getItem");
    const setItem = vi.spyOn(Storage.prototype, "setItem");
    const removeItem = vi.spyOn(Storage.prototype, "removeItem");
    const clear = vi.spyOn(Storage.prototype, "clear");
    apiFetchMock.mockResolvedValue(payload("example"));

    await requestPrepBankExplainer("dotnet-backend-engineer", "q:1", "example");

    expect(getItem).not.toHaveBeenCalled();
    expect(setItem).not.toHaveBeenCalled();
    expect(removeItem).not.toHaveBeenCalled();
    expect(clear).not.toHaveBeenCalled();
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    getItem.mockRestore();
    setItem.mockRestore();
    removeItem.mockRestore();
    clear.mockRestore();
  });
});
