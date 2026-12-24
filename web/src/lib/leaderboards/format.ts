export const pointsText = (points: number) => `${points} ${points === 1 ? "point" : "points"}`;

export const cheerText = (kudos: number) =>
  `${kudos} ${kudos === 1 ? "person" : "people"} cheered you this week`;

// Not in a "use client" module: the server page reads the keys, and would get a client reference.
export const levelLabels = {
  all: "All levels",
  junior: "Junior",
  mid: "Mid-level",
  senior: "Senior",
  architect: "Architect",
} as const;
