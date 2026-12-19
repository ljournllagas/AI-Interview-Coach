import { describe, expect, it } from "vitest";

import {
  addKeyHref,
  aiAccessBlockers,
  GEMINI_KEY_URL,
  keyUnavailableMessage,
  tierDisclosure,
} from "./key-state";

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
    expect(keyUnavailableMessage("missing", false)).toContain("key-free Study tools");
    expect(keyUnavailableMessage("missing", false)).not.toContain("everything else");
    expect(keyUnavailableMessage("invalid", false)).toContain("rejected by Google");
    expect(keyUnavailableMessage("revoked", false)).toContain("You revoked your Gemini API key");
    expect(keyUnavailableMessage("missing", true)).toContain("limited mode");
    expect(keyUnavailableMessage("missing", true)).toContain("AI features need your own Gemini API key");
    expect(keyUnavailableMessage("missing", true)).toContain(
      "key-free Study tools, Career Profiles, available Coding Lab challenges and Interview Drills stay available",
    );
    expect(keyUnavailableMessage("missing", true)).not.toContain("everything else");
  });

  it("points Add API key at settings or the onboarding key step", () => {
    expect(addKeyHref()).toBe("/settings#gemini-key");
    expect(addKeyHref(true)).toBe("/onboarding?step=gemini-key");
  });

  it("explains missing keys vs stale consent", () => {
    expect(GEMINI_KEY_URL).toBe("https://aistudio.google.com/apikey");
    expect(
      aiAccessBlockers({
        aiAvailable: false,
        keyState: "missing",
        keySource: "none",
        limitedMode: true,
      }),
    ).toEqual({ needsKey: true, needsConsent: false });
    expect(
      aiAccessBlockers(
        {
          aiAvailable: false,
          keyState: "active",
          keySource: "personal",
          limitedMode: false,
        },
        "outdated",
      ),
    ).toEqual({ needsKey: false, needsConsent: true });
    expect(
      aiAccessBlockers(
        { aiAvailable: false, keyState: "missing", keySource: "none", limitedMode: false },
        "withdrawn",
      ),
    ).toEqual({ needsKey: true, needsConsent: true });
    expect(
      aiAccessBlockers(
        { aiAvailable: true, keyState: "active", keySource: "personal", limitedMode: false },
        "current",
      ),
    ).toEqual({ needsKey: false, needsConsent: false });
  });
});
