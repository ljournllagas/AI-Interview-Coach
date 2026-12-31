"use client";

import { useEffect, useRef, useState, type FormEvent, type ReactNode } from "react";

import { Button, LinkButton } from "@/components/ui/button";
import { renderInlineCode } from "@/lib/glossary/inline-code";
import { languages, courses, questions, type Language } from "@/lib/ready-check/questions";
import { courseList, resultFor, type Action } from "@/lib/ready-check/result";

// Handoff F12. The answers live in this component only: no storage, no request, no log.

const notSure = "I am not sure";

const headingClassName =
  "rounded-field font-heading text-2xl leading-tight font-semibold tracking-[-0.03em] text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background sm:text-3xl";
const sectionHeadingClassName =
  "rounded-field font-heading text-xl font-semibold text-text-primary outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]";
const noteClassName = "text-sm leading-relaxed text-text-secondary";

function Choices({ options }: { options: { value: string; label: string }[] }) {
  return (
    <div className="flex flex-col gap-2">
      {options.map((option) => (
        <label
          key={option.value}
          className="flex min-h-11 cursor-pointer items-center gap-3 rounded-field border border-border bg-surface p-3 text-sm text-text-primary transition-colors has-[:checked]:border-primary has-[:checked]:bg-primary-subtle"
        >
          <input type="radio" name="choice" value={option.value} required className="radio" />
          {option.label}
        </label>
      ))}
    </div>
  );
}

function Code({ language, code }: { language: string; code: string }) {
  return (
    <figure className="min-w-0">
      <figcaption className="sr-only">Code in {language}</figcaption>
      <pre className="rounded-field border border-border bg-background p-3 font-mono text-sm leading-relaxed break-words whitespace-pre-wrap text-text-primary [font-variant-ligatures:none]">
        <code>{code}</code>
      </pre>
    </figure>
  );
}

export function ReadyCheck() {
  const [choice, setChoice] = useState<Language | "none" | null>(null);
  const [answers, setAnswers] = useState<string[]>([]);
  const heading = useRef<HTMLHeadingElement>(null);
  const coursesHeading = useRef<HTMLHeadingElement>(null);

  const step =
    choice === null
      ? "language"
      : choice === "none" || answers.length === questions.length
        ? "result"
        : answers.length;

  // Not on the first screen: a page that just loaded keeps its own focus.
  useEffect(() => {
    if (step !== "language") heading.current?.focus();
  }, [step]);

  function next(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const value = String(new FormData(event.currentTarget).get("choice"));
    if (choice === null) setChoice(value as Language | "none");
    else setAnswers([...answers, value]);
  }

  function form(children: ReactNode) {
    return (
      // The key empties the radios for each new question.
      <form key={step} onSubmit={next} className="flex flex-col gap-4">
        {children}
        <Button type="submit" size="lg" className="w-full">
          Next
        </Button>
        <p className={noteClassName}>No clock. Nothing is saved.</p>
      </form>
    );
  }

  if (choice === null) {
    return (
      <>
        <h1 className={headingClassName}>Are you ready?</h1>
        <p className={noteClassName}>
          Five short questions about code. They help you choose between this app and a free course.
        </p>
        {form(
          <fieldset>
            <legend className="mb-3 text-base font-semibold text-text-primary">
              Which language do you know best?
            </legend>
            <Choices
              options={[
                ...languages.map((language) => ({ value: language.key, label: language.name })),
                { value: "none", label: "None of them yet" },
              ]}
            />
          </fieldset>,
        )}
      </>
    );
  }

  const language = choice === "none" ? null : choice;
  const languageName = languages.find((item) => item.key === language)?.name ?? "";

  if (language && answers.length < questions.length) {
    const question = questions[answers.length];
    return form(
      <fieldset className="flex min-w-0 flex-col gap-4">
        <legend className="mb-4 w-full">
          <span className={`block ${noteClassName}`}>
            Question {answers.length + 1} of {questions.length} · {languageName}
          </span>
          <h1 ref={heading} tabIndex={-1} className={headingClassName}>
            {question.prompt}
          </h1>
        </legend>
        <Code language={languageName} code={question.code[language]} />
        <Choices
          options={[...question.options, notSure].map((option) => ({ value: option, label: option }))}
        />
      </fieldset>,
    );
  }

  const score = answers.filter((answer, index) => answer === questions[index].answer).length;
  const result = resultFor(score);

  function action({ label, to }: Action, main: boolean) {
    const props = {
      variant: main ? ("default" as const) : ("link" as const),
      size: main ? ("lg" as const) : ("default" as const),
      className: "w-full",
    };
    return to === "profiles" ? (
      <LinkButton href="/career-profiles" prefetch={false} {...props}>
        {label}
      </LinkButton>
    ) : (
      <Button {...props} onClick={() => coursesHeading.current?.focus()}>
        {label}
      </Button>
    );
  }

  const courseSection = (
    <section aria-labelledby="free-courses" className="flex flex-col gap-3">
      <h2 ref={coursesHeading} id="free-courses" tabIndex={-1} className={sectionHeadingClassName}>
        Free courses
      </h2>
      <ul className="flex flex-col divide-y divide-border border-y border-border">
        {courseList(language).map((course) => (
          <li key={course.url} className="py-2">
            <a
              href={course.url}
              target="_blank"
              rel="noreferrer noopener"
              className="inline-flex min-h-11 items-center rounded-field text-sm font-medium text-primary underline underline-offset-2 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]"
            >
              {course.name} (opens in a new tab)
            </a>
            {course === courses.cs50x && (
              <p className={noteClassName}>
                The course is free. The certificate from edX is not.
              </p>
            )}
          </li>
        ))}
      </ul>
      <p className={noteClassName}>These sites are not part of this app.</p>
    </section>
  );

  const questionSection = language && (
    <section aria-labelledby="the-questions" className="flex flex-col gap-3">
      <h2 id="the-questions" className={sectionHeadingClassName}>
        The five questions
      </h2>
      <ol className="flex flex-col gap-6">
        {questions.map((question, index) => (
          <li key={question.code[language]} className="flex min-w-0 flex-col gap-2">
            <h3 className="text-base font-semibold text-text-primary">
              {index + 1}. {question.prompt}
            </h3>
            <Code language={languageName} code={question.code[language]} />
            <p className={noteClassName}>Your answer: {answers[index]}</p>
            <p className={noteClassName}>Right answer: {question.answer}</p>
            <p className={noteClassName}>{renderInlineCode(question.why)}</p>
          </li>
        ))}
      </ol>
    </section>
  );

  return (
    <>
      <h1 ref={heading} tabIndex={-1} className={headingClassName}>
        {result.title}
      </h1>
      <p className="text-base leading-relaxed text-text-secondary">{result.text}</p>
      <div className="flex flex-col gap-2">
        {action(result.main, true)}
        {action(result.link, false)}
      </div>
      <p className={noteClassName}>Came here from the setup? Close this tab to go back to it.</p>
      <p className={noteClassName}>
        {language && "Five questions cannot measure you. This is only a suggestion. "}
        This page saved nothing.
      </p>
      {/* The list that the main button points to comes first. */}
      {result.main.to === "courses" ? (
        <>
          {courseSection}
          {questionSection}
        </>
      ) : (
        <>
          {questionSection}
          {courseSection}
        </>
      )}
    </>
  );
}
