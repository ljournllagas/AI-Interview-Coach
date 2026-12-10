import { describe, expect, it, vi } from "vitest";

import { ApiError } from "@/lib/api/errors";

import { withConsent } from "./with-consent";

const consentRequired = () => new ApiError(403, "Consent required", "CONSENT_REQUIRED");

describe("withConsent", () => {
  it("retries_once_after_accept", async () => {
    const call = vi
      .fn<() => Promise<string>>()
      .mockRejectedValueOnce(consentRequired())
      .mockResolvedValueOnce("result");
    const openModal = vi.fn(async () => true);

    await expect(withConsent(call, openModal)).resolves.toBe("result");

    expect(call).toHaveBeenCalledTimes(2);
    expect(openModal).toHaveBeenCalledOnce();
  });

  it("cancel_returns_undefined_no_retry", async () => {
    const call = vi.fn<() => Promise<string>>().mockRejectedValue(consentRequired());
    const openModal = vi.fn(async () => false);

    await expect(withConsent(call, openModal)).resolves.toBeUndefined();

    expect(call).toHaveBeenCalledOnce();
  });

  it("second_consent_required_not_retried_again", async () => {
    const call = vi.fn<() => Promise<string>>().mockRejectedValue(consentRequired());
    const openModal = vi.fn(async () => true);

    await expect(withConsent(call, openModal)).rejects.toBeInstanceOf(ApiError);

    expect(call).toHaveBeenCalledTimes(2);
  });
});
