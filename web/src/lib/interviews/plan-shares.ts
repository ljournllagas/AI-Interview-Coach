/**
 * Whole-percent shares of a plan, rounded once with largest remainder first so a
 * complete plan's percentages add up to 100. Ties go to the earlier row, and each
 * row gains at most one point, so a partial plan keeps its own total.
 */
export function planShares(rows: { weight: number }[]): number[] {
  const exact = rows.map((row) => row.weight * 100);
  const shares = exact.map(Math.floor);
  const total = Math.round(exact.reduce((sum, value) => sum + value, 0));
  let left = total - shares.reduce((sum, share) => sum + share, 0);
  const byRemainder = exact
    .map((value, index) => ({ index, remainder: value - Math.floor(value) }))
    .sort((one, other) => other.remainder - one.remainder);

  for (const { index } of byRemainder) {
    if (left <= 0) break;
    shares[index] += 1;
    left -= 1;
  }

  return shares;
}
