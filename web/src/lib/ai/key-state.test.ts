import { describe, expect, it } from "vitest";

import { addKeyHref, keyUnavailableMessage, tierDisclosure } from "./key-state";

describe("key-state helpers", () => {
  it("discloses free, unknown and paid tiers without silently treating unknown as paid", () => {
    expect(tierDisclosure("free")).toContain("free tier");
    expect(tierDisclosure("free")).toContain("Paid-tier content is not used");
    expect(tierDisclosure("unknown")).toContain("couldn't confirm");
    expect(tierDisclosure("unknown")).toContain("If it is on the free tier");
    expect(tierDisclosure("paid")).toContain("paid tier");
    expect(tierDisclosure(null)).toBeNull();
  });

  it("gives distinct missing, invalid, revoked and limited-mode guidance", () => {
    expect(keyUnavailableMessage("missing", false)).toContain("AI features need your own Gemini API key");
    expect(keyUnavailableMessage("invalid", false)).toContain("rejected by Google");
    expect(keyUnavailableMessage("revoked", false)).toContain("You revoked your Gemini API key");
    expect(keyUnavailableMessage("missing", true)).toContain("limited mode");
    expect(keyUnavailableMessage("missing", true)).toContain("AI features need your own Gemini API key");
  });

  it("points Add API key at settings or the onboarding key step", () => {
    expect(addKeyHref()).toBe("/settings#gemini-key");
    expect(addKeyHref(true)).toBe("/onboarding?step=gemini-key");
  });
});
