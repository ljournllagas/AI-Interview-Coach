import { describe, expect, it } from "vitest";

import { solutionWarning } from "./texts";
import type { CodingTrackView } from "./types";

function track(overrides: Partial<CodingTrackView> = {}): CodingTrackView {
  return {
    careerProfileKey: "dotnet-backend-engineer",
    trackName: ".NET Backend Engineer",
    state: "in_progress",
    total: 8,
    passedKeys: [],
    ownPassed: 0,
    ownNeeded: 6,
    openedBeforePass: [],
    nextChallengeKey: null,
    ...overrides,
  };
}

const own = "If you open it now, this challenge no longer counts as solved on your own.";
const last = "This is the last one that you can open and still earn the certificate for this track.";
const broken = "If you open it now, you can no longer earn the certificate for this track.";

describe("solutionWarning", () => {
  it("counts the openings that are left after this one (R39)", () => {
    expect(solutionWarning(track({ ownNeeded: 5 }), "a", false)).toBe(
      `${own} You can open 2 more and still earn the certificate for this track.`,
    );
    expect(solutionWarning(track(), "a", false)).toBe(
      `${own} You can open 1 more and still earn the certificate for this track.`,
    );
    expect(solutionWarning(track({ openedBeforePass: ["b"] }), "a", false)).toBe(last);
    expect(solutionWarning(track({ openedBeforePass: ["b", "c"] }), "a", false)).toBe(broken);
    expect(solutionWarning(track({ total: 9, ownNeeded: 7, openedBeforePass: ["b"] }), "a", false)).toBe(last);
  });

  it("says nothing when the opening changes nothing (R39)", () => {
    expect(solutionWarning(track({ passedKeys: ["a"] }), "a", false)).toBeNull();
    expect(solutionWarning(track({ openedBeforePass: ["a"] }), "a", false)).toBeNull();
    expect(solutionWarning(track(), "a", true)).toBeNull();
    expect(solutionWarning(track({ state: "created" }), "a", false)).toBeNull();
    expect(solutionWarning(track({ state: "not_possible" }), "a", false)).toBeNull();
  });
});
