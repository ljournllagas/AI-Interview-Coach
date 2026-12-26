import Link from "next/link";
import type { ComponentProps } from "react";

import { cn } from "@/lib/utils";

/** The one way the app offers the public sample report. */
export function SampleReportLink({
  href = "/sample-report",
  className,
  ...props
}: Omit<ComponentProps<typeof Link>, "href" | "children"> & { href?: string }) {
  return (
    <Link
      href={href}
      className={cn(
        "tap-link inline-flex min-h-11 w-fit items-center text-sm font-medium text-primary underline-offset-2 hover:underline focus-visible:rounded focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--color-focus-ring)]",
        className,
      )}
      {...props}
    >
      See a sample report
    </Link>
  );
}
