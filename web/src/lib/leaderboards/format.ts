export const pointsText = (points: number) => `${points} ${points === 1 ? "point" : "points"}`;

// Not in a "use client" module: the server page reads the keys, and would get a client reference.
export const levelLabels = {
  all: "All levels",
  junior: "Junior",
  mid: "Mid-level",
  senior: "Senior",
  architect: "Architect",
} as const;
