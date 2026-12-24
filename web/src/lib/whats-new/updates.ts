export type Update = {
  id: string;
  /** ISO 8601, UTC. */
  publishedAt: string;
  title: string;
  body: string;
  link?: { href: string; label: string };
};

// Newest first.
// Never change or remove the id of a published Update: accounts store it.
export const updates: readonly Update[] = [
  {
    id: "2026-12-rivals",
    publishedAt: "2026-12-24T17:42:40Z",
    title: "Cheer, follow and challenge",
    body: "On a leaderboard, open a player card to send kudos, follow a member or send a Coding Lab challenge. You can block a member at any time.",
    link: { href: "/career-profiles", label: "Open Career Profiles" },
  },
  {
    id: "2026-12-product-tour",
    publishedAt: "2026-12-23T03:08:45Z",
    title: "A tour, and a place for updates",
    body: "Take a short tour of the app from the Account menu. New features now appear on this page. Sign out has moved into the same menu, and you can choose a Google account each time you sign in.",
    link: { href: "/settings", label: "Open Settings" },
  },
  {
    id: "2026-12-explain-this",
    publishedAt: "2026-12-22T07:58:13Z",
    title: "Explain this",
    body: "Ask for a simpler explanation, an example or the reason behind a Study lesson or a Prep Bank answer.",
    link: { href: "/study", label: "Open Study" },
  },
  {
    id: "2026-12-my-answers",
    publishedAt: "2026-12-22T03:29:10Z",
    title: "My Answers",
    body: "Find the answers from your past practice in one place.",
    link: { href: "/answers", label: "Open My Answers" },
  },
  {
    id: "2026-12-answer-coach",
    publishedAt: "2026-12-22T02:35:34Z",
    title: "AI answer coach",
    body: "Write an answer to a practice question and get feedback on it.",
    link: { href: "/drills", label: "Open Interview Drills" },
  },
];

export const latestUpdate = updates[0];

/** An unknown seen id comes from a newer version of the app, so nothing here is news. */
export function isLatestUnread(
  {
    whatsNewSeenId,
    accountCreatedAt,
  }: { whatsNewSeenId?: string | null; accountCreatedAt?: string },
  list: readonly Update[] = updates,
): boolean {
  // An older API does not send these fields.
  if (whatsNewSeenId === undefined || accountCreatedAt === undefined) return false;

  const latest = list[0];
  return (
    latest.id !== whatsNewSeenId &&
    Date.parse(latest.publishedAt) >= Date.parse(accountCreatedAt) &&
    (whatsNewSeenId === null || list.some((update) => update.id === whatsNewSeenId))
  );
}
