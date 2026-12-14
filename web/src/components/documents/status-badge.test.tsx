import { describe, expect, it } from "vitest";

import { analysisStatusWithConsent } from "./status-badge";

describe("analysisStatusWithConsent", () => {
  it("reads pending once consent allows analysis", () => {
    expect(analysisStatusWithConsent("consent_required", true)).toBe("pending");
  });

  it("keeps the consent prompt while consent is missing", () => {
    expect(analysisStatusWithConsent("consent_required", false)).toBe("consent_required");
  });

  it("leaves every other status untouched", () => {
    expect(analysisStatusWithConsent("completed", true)).toBe("completed");
    expect(analysisStatusWithConsent("failed", false)).toBe("failed");
    expect(analysisStatusWithConsent("pending", true)).toBe("pending");
  });
});
