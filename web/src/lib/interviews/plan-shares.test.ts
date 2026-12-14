import { describe, expect, it } from "vitest";

import { planShares } from "./plan-shares";

describe("planShares", () => {
  it("rounds once, largest remainder first, so a complete plan adds up to 100", () => {
    const shares = planShares([
      { weight: 0.333 },
      { weight: 0.333 },
      { weight: 0.334 },
    ]);

    expect(shares).toEqual([33, 33, 34]);
    expect(shares.reduce((sum, share) => sum + share, 0)).toBe(100);
  });

  it("keeps a partial plan's own total", () => {
    expect(planShares([{ weight: 0.25 }, { weight: 0.25 }])).toEqual([25, 25]);
  });
});
