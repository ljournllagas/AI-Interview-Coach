export type TourStop = { page: string; target: string; message: string };

export const tourStops: readonly TourStop[] = [
  {
    page: "/",
    target: '[data-tour="next-step"]',
    message: "This is your Dashboard. Your next step is always waiting here.",
  },
  {
    page: "/career-profiles",
    target: '[data-tour="career-profiles"]',
    message: "Career Profiles show what each role expects and what to learn first.",
  },
  {
    page: "/study",
    target: '[data-tour="study"]',
    message: "Study turns a topic into short lessons and quizzes.",
  },
  {
    page: "/interviews/new",
    target: '[data-tour="new-interview"]',
    message: "Start a practice interview here. Answer by text or by voice.",
  },
  {
    page: "/coding",
    target: '[data-tour="coding"]',
    message: "Coding Lab runs your code against real tests.",
  },
  {
    page: "/drills",
    target: '[data-tour="drills"]',
    message: "Drills are quick practice questions. You don't need a Gemini API key for them.",
  },
  {
    page: "/progress",
    target: '[data-tour="progress"]',
    message: "Progress shows your scores, the evidence behind them and what to work on.",
  },
  {
    // No hash: with it, the Gemini key section moves focus to its input.
    page: "/settings",
    target: "#gemini-key",
    message: "Add your Gemini API key here to turn on the AI features.",
  },
  {
    page: "/",
    target: '[data-tour="account-menu"]',
    message: "Find updates, this tour and Sign out here. That's it. Start whenever you're ready.",
  },
];

/** The stop whose page redirects to the running Interview when there is one. */
export const interviewStopIndex = 3;

export type OpenInterview = "none" | "open" | "unknown";

/** `page` is null when the stop stays on the page that is open. */
export type ResolvedStop = {
  page: string | null;
  target: string;
  fallbackToHeading: boolean;
  message: string;
};

export function resolveStop(index: number, openInterview: OpenInterview): ResolvedStop {
  const stop = tourStops[index];
  if (index !== interviewStopIndex || openInterview === "none") {
    return { ...stop, fallbackToHeading: true };
  }

  return {
    page: null,
    target: stop.target,
    fallbackToHeading: false,
    message:
      openInterview === "open"
        ? "You have an interview in progress. Resume it from the menu."
        : stop.message,
  };
}
