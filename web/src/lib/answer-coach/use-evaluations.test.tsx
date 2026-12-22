// @vitest-environment jsdom
import { act, cleanup, renderHook, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";

import { useAnswerCoachEvaluations } from "./use-evaluations";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

function validRow(overrides: Record<string, unknown> = {}) {
  return {
    id: "evaluation-1",
    source: "prep_bank",
    profileKey: "dotnet-backend-engineer",
    profileVersion: 3,
    sourceItemId: "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
    competencyKey: "dotnet.csharp-type-system",
    competencyDisplayName: "C# type system",
    question: "Explain boxing.",
    targetLevel: "junior",
    judgedLevel: "junior",
    answer: "Boxing allocates.",
    answerId: "11111111-1111-1111-1111-111111111111",
    evaluatedAt: "2026-12-22T01:00:00.000Z",
    updatedAt: "2026-12-22T01:00:00.000Z",
    feedback: {
      dimensions: [
        { key: "technical_accuracy", displayName: "Technical Accuracy", score: 8, assessed: true, evidence: "Evidence." },
      ],
      strengths: ["Strength."],
      weaknesses: ["Weakness."],
      improvedAnswer: "Better.",
    },
    ...overrides,
  };
}

function deferred<T>() {
  let resolve!: (value: T) => void;
  let reject!: (error: unknown) => void;
  const promise = new Promise<T>((res, rej) => {
    resolve = res;
    reject = rej;
  });
  return { promise, resolve, reject };
}

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("useAnswerCoachEvaluations", () => {
  it("starts loading, loads once and becomes ready with the normalized map", async () => {
    apiFetchMock.mockResolvedValue([validRow()]);

    const { result } = renderHook(() => useAnswerCoachEvaluations());

    expect(result.current.state).toBe("loading");
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/answer-coach/evaluations");

    await waitFor(() => expect(result.current.state).toBe("ready"));
    expect(Object.keys(result.current.evaluations)).toEqual([
      "prep_bank:dotnet-backend-engineer:dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
    ]);
  });

  it("sets error on failure and stays in error on a repeated failure", async () => {
    apiFetchMock.mockRejectedValueOnce(new Error("offline")).mockRejectedValueOnce(new Error("still offline"));

    const { result } = renderHook(() => useAnswerCoachEvaluations());

    await waitFor(() => expect(result.current.state).toBe("error"));
    expect(result.current.evaluations).toEqual({});

    act(() => result.current.retry());
    expect(result.current.state).toBe("loading");
    await waitFor(() => expect(result.current.state).toBe("error"));
    expect(apiFetchMock).toHaveBeenCalledTimes(2);
  });

  it("retry switches to loading synchronously and refetches", async () => {
    apiFetchMock.mockResolvedValueOnce([validRow()]).mockResolvedValueOnce([
      validRow({ id: "evaluation-2", answer: "Refreshed." }),
    ]);

    const { result } = renderHook(() => useAnswerCoachEvaluations());
    await waitFor(() => expect(result.current.state).toBe("ready"));

    act(() => result.current.retry());
    expect(result.current.state).toBe("loading");

    await waitFor(() => expect(result.current.state).toBe("ready"));
    expect(apiFetchMock).toHaveBeenCalledTimes(2);
    expect(Object.values(result.current.evaluations)[0].id).toBe("evaluation-2");
  });

  it("ignores stale responses that resolve after a retry starts a newer load", async () => {
    const first = deferred<unknown>();
    const second = deferred<unknown>();
    apiFetchMock.mockReturnValueOnce(first.promise).mockReturnValueOnce(second.promise);

    const { result } = renderHook(() => useAnswerCoachEvaluations());
    act(() => result.current.retry());
    expect(result.current.state).toBe("loading");

    await act(async () => {
      first.resolve([validRow({ id: "stale" })]);
      await Promise.resolve();
    });
    expect(result.current.state).toBe("loading");
    expect(result.current.evaluations).toEqual({});

    await act(async () => {
      second.resolve([validRow({ id: "fresh" })]);
      await Promise.resolve();
    });
    expect(result.current.state).toBe("ready");
    expect(Object.values(result.current.evaluations)[0].id).toBe("fresh");
  });

  it("ignores a response that resolves after unmount", async () => {
    const pending = deferred<unknown>();
    apiFetchMock.mockReturnValueOnce(pending.promise);

    const { unmount } = renderHook(() => useAnswerCoachEvaluations());
    unmount();

    await act(async () => {
      pending.resolve([validRow()]);
      await Promise.resolve();
    });
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
  });

  it("upserts by evaluation key without changing the load state", async () => {
    apiFetchMock.mockResolvedValueOnce([validRow()]).mockResolvedValueOnce([
      validRow({
        source: "interview_drill",
        profileKey: "ai-engineer",
        sourceItemId: "ai-rag-retrieval-quality",
        id: "drill-evaluation",
      }),
    ]);

    const { result } = renderHook(() => useAnswerCoachEvaluations());
    await waitFor(() => expect(result.current.state).toBe("ready"));

    act(() => {
      result.current.setEvaluation(validRow({ id: "replacement" }) as never);
    });
    expect(result.current.state).toBe("ready");
    expect(Object.values(result.current.evaluations).map((row) => row.id)).toEqual(["replacement"]);

    act(() => {
      result.current.setEvaluation(
        validRow({
          source: "interview_drill",
          profileKey: "ai-engineer",
          sourceItemId: "ai-rag-retrieval-quality",
          id: "drill-evaluation",
        }) as never,
      );
    });
    expect(Object.values(result.current.evaluations).map((row) => row.id)).toEqual([
      "replacement",
      "drill-evaluation",
    ]);
  });

  it("does not read or write browser storage", async () => {
    const reads = vi.spyOn(Storage.prototype, "getItem");
    const writes = vi.spyOn(Storage.prototype, "setItem");
    apiFetchMock.mockResolvedValue([validRow()]);

    const { result } = renderHook(() => useAnswerCoachEvaluations());
    await waitFor(() => expect(result.current.state).toBe("ready"));

    expect(reads).not.toHaveBeenCalled();
    expect(writes).not.toHaveBeenCalled();
  });
});
