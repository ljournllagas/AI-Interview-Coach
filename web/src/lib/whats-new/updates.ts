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
    id: "2027-01-design-round",
    publishedAt: "2027-01-02T14:42:00Z",
    title: "Practice a full system design round",
    body: "Choose Design round when you set up an interview: one problem in five stages, with a board for your design. It is for .NET Backend Engineer and AI Engineer, from Mid-level. It needs your Gemini key. The 8 problems are new, and no expert has reviewed them yet.",
    link: { href: "/interviews/new", label: "Set up an interview" },
  },
  {
    id: "2027-01-guided-project",
    publishedAt: "2027-01-02T14:41:00Z",
    title: "Build a .NET project you can show",
    body: "Eight steps to a small API in your own GitHub, then ten interview questions about it. No AI key needed. The project is new, and no new developer has tried it yet.",
    link: { href: "/career-profiles/dotnet-backend-engineer/project", label: "See the project" },
  },
  {
    id: "2027-01-interview-readiness",
    publishedAt: "2027-01-02T14:40:00Z",
    title: "See what is still open for your interview",
    body: "Progress lists the requirements you meet for one role and level, with one next step for each open one. It uses AI scores, which can be wrong, and it is not a hiring prediction.",
    link: { href: "/progress", label: "Open Progress" },
  },
  {
    id: "2027-01-junior-dotnet-drills",
    publishedAt: "2027-01-02T10:00:00Z",
    title: "A junior drill for every .NET topic",
    body: "13 new Interview Drills for a first .NET job: one small problem each, with key points and an answer. A topic page opens the drill that fits your level.",
    link: { href: "/drills?profile=dotnet-backend-engineer", label: "Open the .NET drills" },
  },
  {
    id: "2027-01-knowledge-check",
    publishedAt: "2027-01-02T06:00:00Z",
    title: "Take the Knowledge Check",
    body: "Answer 30 questions on your Career Profile. Get 24 right to earn a certificate of practice. No AI key needed.",
    link: { href: "/certificates", label: "Open Certificates" },
  },
  {
    id: "2027-01-coding-certificate",
    publishedAt: "2027-01-01T13:00:00Z",
    title: "Get a certificate of practice",
    body: "Pass every Coding Lab challenge of a track, at least three in four of them before you open the solution. No AI key needed.",
    link: { href: "/certificates", label: "Open Certificates" },
  },
  {
    id: "2027-01-next-step",
    publishedAt: "2027-01-01T06:00:00Z",
    title: "See what to fix and practice next",
    body: "A failed Coding Lab run compares your result with the public examples. Practice pages open the item you rated \"Needs practice\" first, and search finds glossary terms.",
    link: { href: "/drills", label: "Open Interview Drills" },
  },
  {
    id: "2026-12-ready-check",
    publishedAt: "2026-12-31T06:00:00Z",
    title: "Not sure where to start?",
    body: "Five short questions about code help you choose between this app and a free course. No sign-in, and nothing is saved.",
    link: { href: "/ready", label: "Try the five questions" },
  },
  {
    id: "2026-12-small-fixes",
    publishedAt: "2026-12-31T00:00:00Z",
    title: "Small fixes",
    body: "Arrow keys no longer save a drill rating as they pass it: press Enter to save. The side menu fits on a laptop screen, and Back in Today's review no longer brings back finished items.",
    link: { href: "/review", label: "Open Today's review" },
  },
  {
    id: "2026-12-privacy-page",
    publishedAt: "2026-12-27T00:30:00Z",
    title: "Who runs the app, and your rights",
    body: "The privacy page now says who runs the app and how to reach them, how long your data is kept, and how to export, correct or delete it.",
    link: { href: "/privacy", label: "Open the privacy page" },
  },
  {
    id: "2026-12-leaderboard-opt-in",
    publishedAt: "2026-12-26T23:55:00Z",
    title: "Leaderboards are now your choice",
    body: "You are hidden from leaderboards until you turn them on. If you were on a leaderboard, turn it on again to come back with your name and points.",
    link: { href: "/settings#leaderboards", label: "Open leaderboard settings" },
  },
  {
    id: "2026-12-behavioral-round",
    publishedAt: "2026-12-26T14:49:00Z",
    title: "Behavioral questions with STAR ratings",
    body: "A new interview can open with a question about you, ask behavioral questions and end with a closing question. Each behavioral answer is rated on the four STAR parts.",
    link: { href: "/interviews/new", label: "Start an interview" },
  },
  {
    id: "2026-12-interview-record",
    publishedAt: "2026-12-26T14:48:00Z",
    title: "Record your real interviews",
    body: "After a real interview, write down the result and the questions you got. Turn a question into a practice drill, and your next plan includes the ones that went badly.",
    link: { href: "/progress", label: "Open Progress" },
  },
  {
    id: "2026-12-date-plan",
    publishedAt: "2026-12-26T14:47:00Z",
    title: "A plan for your interview date",
    body: "Add the date of an interview for a job and get a daily plan of what to practice until then.",
    link: { href: "/job-descriptions", label: "Open Job Descriptions" },
  },
  {
    id: "2026-12-score-check",
    publishedAt: "2026-12-26T14:46:00Z",
    title: "Question a score or report a problem",
    body: "Ask for a second check of a score on a finished report. You can also report a problem with a question, challenge or glossary term.",
    link: { href: "/interviews", label: "Open your interviews" },
  },
  {
    id: "2026-12-sample-report",
    publishedAt: "2026-12-26T14:45:00Z",
    title: "See a sample report",
    body: "Read a full example of an interview report before you start your own.",
    link: { href: "/sample-report", label: "Open the sample report" },
  },
  {
    id: "2026-12-coding-rating",
    publishedAt: "2026-12-25T03:32:00Z",
    title: "Bring solved challenges back",
    body: "Rate a passed Coding Lab run Needs practice or Got it. Today's review brings the challenge back on a later date.",
    link: { href: "/coding", label: "Open Coding Lab" },
  },
  {
    id: "2026-12-practice-next",
    publishedAt: "2026-12-25T03:13:00Z",
    title: "See what to practice next",
    body: "Progress ranks the skills for your target level from your own ratings and code results, and opens the next item to practice.",
    link: { href: "/progress", label: "Open Progress" },
  },
  {
    id: "2026-12-drill-levels",
    publishedAt: "2026-12-24T22:45:13Z",
    title: "Drills for your level",
    body: "Interview Drills now open at your target level, and you can still show all levels. Your drill drafts are saved to your account.",
    link: { href: "/drills", label: "Open Interview Drills" },
  },
  {
    id: "2026-12-spaced-review",
    publishedAt: "2026-12-24T20:13:56Z",
    title: "Spaced review",
    body: "Each time you recall an item in Today's review, it comes back after a longer gap. A miss brings it back the next day.",
    link: { href: "/review", label: "Open Today's review" },
  },
  {
    id: "2026-12-rivals",
    publishedAt: "2026-12-24T17:42:40Z",
    title: "Cheer, follow and challenge",
    body: "On a leaderboard, open a player card to send kudos, follow a member or send a Coding Lab challenge. You can block a member at any time.",
    link: { href: "/career-profiles", label: "Open Career Profiles" },
  },
  {
    id: "2026-12-leaderboards",
    publishedAt: "2026-12-24T12:04:00Z",
    title: "Signal Points and leaderboards",
    body: "Pass Coding Lab challenges and finish interviews to earn Signal Points, and see your rank on each Career Profile leaderboard. Leaderboards are optional, and you turn them on in Settings.",
    link: { href: "/settings#leaderboards", label: "Open leaderboard settings" },
  },
  {
    id: "2026-12-more-practice",
    publishedAt: "2026-12-24T07:18:00Z",
    title: "Architect level and more practice",
    body: "The Prep Bank now has Architect questions for every Career Profile. There are also more Interview Drills and Coding Lab challenges.",
    link: { href: "/drills?view=prep-bank", label: "Open Prep Bank" },
  },
  {
    id: "2026-12-new-profiles",
    publishedAt: "2026-12-23T20:47:00Z",
    title: "Three new Career Profiles",
    body: "You can now practice for Full-Stack Product Engineer, Data Scientist and Forward-Deployed AI Engineer.",
    link: { href: "/career-profiles", label: "Open Career Profiles" },
  },
  {
    id: "2026-12-clearer-layout",
    publishedAt: "2026-12-23T15:30:00Z",
    title: "A clearer layout",
    body: "The navigation is grouped, and Interview Drills and the Prep Bank have their own views. On a phone, the question now comes first.",
    link: { href: "/drills", label: "Open Interview Drills" },
  },
  {
    id: "2026-12-review-weak-spots",
    publishedAt: "2026-12-23T08:36:00Z",
    title: "More in Today's review",
    body: "Explain it back answers are now saved. Today's review also brings back missed key points, failed Coding Lab runs and low-scoring drills.",
    link: { href: "/review", label: "Open Today's review" },
  },
  {
    id: "2026-12-explain-mistakes",
    publishedAt: "2026-12-23T06:04:00Z",
    title: "Understand your mistakes",
    body: "A wrong quiz answer now shows why it is wrong. You can also use Explain this on feedback in an interview report.",
    link: { href: "/study", label: "Open Study" },
  },
  {
    id: "2026-12-gap-study-links",
    publishedAt: "2026-12-23T05:54:00Z",
    title: "From job gaps to study",
    body: "A Prep Brief now links its gaps to study pages, and you can add each skill to your Learning Plan.",
    link: { href: "/job-descriptions", label: "Open Job Descriptions" },
  },
  {
    id: "2026-12-solution-diff",
    publishedAt: "2026-12-23T04:51:00Z",
    title: "Compare your code",
    body: "After you unlock a reference solution in Coding Lab, compare it with your code line by line. A failed run also shows a debugging checklist.",
    link: { href: "/coding", label: "Open Coding Lab" },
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
