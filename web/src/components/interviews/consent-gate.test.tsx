// @vitest-environment jsdom
import { act, cleanup, renderHook, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { ApiError } from "@/lib/api/errors";

import { useConsentGate } from "./consent-gate";

vi.mock("@/lib/api/client", () => ({
  getBootstrap: vi.fn(async () => ({ consentVersion: "2026-12-10" })),
}));

function consentError() {
  return new ApiError(403, "AI consent is required.", "CONSENT_REQUIRED");
}

afterEach(cleanup);

describe("useConsentGate", () => {
  beforeEach(() => vi.clearAllMocks());

  it("accepting_retries_the_call_once_with_the_bootstrap_version", async () => {
    const call = vi
      .fn()
      .mockRejectedValueOnce(consentError())
      .mockResolvedValueOnce("done");
    const { result } = renderHook(() => useConsentGate());

    let pending: Promise<string | undefined> | undefined;
    act(() => {
      pending = result.current.run(call);
    });

    await waitFor(() => expect(result.current.consent.open).toBe(true));
    expect(result.current.consent.version).toBe("2026-12-10");

    act(() => result.current.consent.onResult(true));

    await expect(pending).resolves.toBe("done");
    expect(call).toHaveBeenCalledTimes(2);
  });

  it("cancelling_resolves_undefined_without_a_retry", async () => {
    const call = vi.fn().mockRejectedValue(consentError());
    const { result } = renderHook(() => useConsentGate());

    let pending: Promise<string | undefined> | undefined;
    act(() => {
      pending = result.current.run(call);
    });
    await waitFor(() => expect(result.current.consent.open).toBe(true));

    act(() => result.current.consent.onResult(false));

    await expect(pending).resolves.toBeUndefined();
    expect(call).toHaveBeenCalledTimes(1);
  });

  it("a_second_request_resolves_the_first_as_cancelled", async () => {
    const first = vi.fn().mockRejectedValue(consentError());
    const second = vi
      .fn()
      .mockRejectedValueOnce(consentError())
      .mockResolvedValueOnce("second");
    const { result } = renderHook(() => useConsentGate());

    let firstPending: Promise<string | undefined> | undefined;
    act(() => {
      firstPending = result.current.run(first);
    });
    await waitFor(() => expect(result.current.consent.open).toBe(true));

    let secondPending: Promise<string | undefined> | undefined;
    act(() => {
      secondPending = result.current.run(second);
    });

    await expect(firstPending).resolves.toBeUndefined();

    act(() => result.current.consent.onResult(true));
    await expect(secondPending).resolves.toBe("second");
  });
});
