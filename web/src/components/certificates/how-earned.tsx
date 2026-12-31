export function HowEarned() {
  return (
    <details className="text-sm">
      <summary className="inline-flex min-h-11 cursor-pointer items-center font-medium text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary">
        How this is earned
      </summary>
      <ul className="flex max-w-prose list-disc flex-col gap-1 pl-5 text-text-secondary">
        <li>Pass every challenge of one Coding Lab track.</li>
        <li>Hidden tests on the app&apos;s server decide if your solution passes.</li>
        <li>Solve at least 75% of them before you open the solution: 6 of 8, or 7 of 9.</li>
        <li>
          If you open a solution before you pass that challenge, you still need to pass it. It does
          not count as solved on your own.
        </li>
      </ul>
    </details>
  );
}
