import { courses, type Course, type Language } from "./questions";

export interface Action {
  label: string;
  /** "courses" is the list on the same page; "profiles" is the app. */
  to: "courses" | "profiles";
}

export interface Result {
  title: string;
  text: string;
  main: Action;
  link: Action;
}

const seeCourses: Action = { label: "See free courses", to: "courses" };

/** Handoff F12.4. "None of them yet" is the result of 0. */
export function resultFor(score: number): Result {
  if (score >= 4) {
    return {
      title: "You can read basic code",
      text: "That is enough to start. Junior questions will still be new to you, and that is normal.",
      main: { label: "Choose a Career Profile", to: "profiles" },
      link: seeCourses,
    };
  }
  if (score >= 2) {
    return {
      title: "You know the basics, with some gaps",
      text: "Two good ways: start here at Junior level and look things up, or finish a free course first and come back.",
      main: seeCourses,
      link: { label: "Start in the app anyway", to: "profiles" },
    };
  }
  return {
    title: "Start with a free course",
    text: "This app practises interviews. It does not teach programming from the start. These free courses do, and they are good. Come back when you can write a small function on your own.",
    main: seeCourses,
    link: { label: "Look around the app anyway", to: "profiles" },
  };
}

/** The courses for the chosen language; `null` is "None of them yet". */
export function courseList(language: Language | null): Course[] {
  return language
    ? [courses[language], courses.cs50x]
    : [courses.cs50x, courses.csharp, courses.python, courses.javascript];
}
