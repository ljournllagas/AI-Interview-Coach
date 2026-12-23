import { describe, expect, it } from "vitest";

import { resolveStop, tourStops } from "./stops";

describe("tour stops", () => {
  it("has_the_nine_stops_in_order", () => {
    expect(tourStops.map(({ page, message }) => [page, message])).toEqual([
      ["/", "This is your Dashboard. Your next step is always waiting here."],
      ["/career-profiles", "Career Profiles show what each role expects and what to learn first."],
      ["/study", "Study turns a topic into short lessons and quizzes."],
      ["/interviews/new", "Start a practice interview here. Answer by text or by voice."],
      ["/coding", "Coding Lab runs your code against real tests."],
      ["/drills", "Drills are quick practice questions. You don't need a Gemini API key for them."],
      ["/progress", "Progress shows your scores, the evidence behind them and what to work on."],
      ["/settings", "Add your Gemini API key here to turn on the AI features."],
      ["/", "Find updates, this tour and Sign out here. That's it. Start whenever you're ready."],
    ]);
  });

  it.each([
    ["none", "/interviews/new", true, "Start a practice interview here. Answer by text or by voice."],
    ["open", null, false, "You have an interview in progress. Resume it from the menu."],
    ["unknown", null, false, "Start a practice interview here. Answer by text or by voice."],
  ] as const)("stop 4 with open interview %s", (openInterview, page, fallbackToHeading, message) => {
    expect(resolveStop(3, openInterview)).toEqual({
      page,
      fallbackToHeading,
      message,
      target: '[data-tour="new-interview"]',
    });
  });

  it("other_stops_ignore_the_open_interview", () => {
    expect(resolveStop(2, "open")).toEqual({
      page: "/study",
      target: '[data-tour="study"]',
      fallbackToHeading: true,
      message: "Study turns a topic into short lessons and quizzes.",
    });
  });
});
