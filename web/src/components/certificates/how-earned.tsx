import { ChevronRight } from "lucide-react";

export function HowEarned({ kind }: { kind: "coding_track" | "knowledge_check" }) {
  return (
    <details className="group/earned text-sm">
      <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 rounded-field text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]">
        <ChevronRight
          aria-hidden
          className="size-4 shrink-0 transition-transform group-open/earned:rotate-90"
        />
        How this is earned
      </summary>
      <ul className="flex max-w-prose list-disc flex-col gap-1 pl-5 text-text-secondary">
        {kind === "knowledge_check" ? (
          <>
            <li>
              Each attempt has 30 multiple-choice questions, with at least one for each competency of
              the Career Profile.
            </li>
            <li>You need 24 of 30 to pass.</li>
            <li>After a try that does not pass, you can try again 24 hours later.</li>
          </>
        ) : (
          <>
            <li>Pass every challenge of one Coding Lab track.</li>
            <li>Hidden tests on the app&apos;s server decide if your solution passes.</li>
            <li>Solve at least 75% of them before you open the solution: 6 of 8, or 7 of 9.</li>
            <li>
              If you open a solution before you pass that challenge, you still need to pass it. It
              does not count as solved on your own.
            </li>
          </>
        )}
      </ul>
    </details>
  );
}
