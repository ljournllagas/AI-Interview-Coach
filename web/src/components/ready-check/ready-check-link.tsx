import Link from "next/link";

/** The one entry to the ready check. A new tab keeps what is typed on the page behind it. */
export function ReadyCheckLink() {
  return (
    <Link
      href="/ready"
      target="_blank"
      rel="noreferrer noopener"
      prefetch={false}
      className="tap-link inline-flex min-h-11 w-fit items-center text-sm font-medium text-primary underline-offset-2 hover:underline focus-visible:rounded focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--color-focus-ring)]"
    >
      New to programming? Try five short questions first.{" "}
      <span className="sr-only">(opens in a new tab)</span>
    </Link>
  );
}
