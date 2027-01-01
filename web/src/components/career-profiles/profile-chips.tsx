import { ChevronRight } from "lucide-react";
import Link from "next/link";

import { profilePresentation } from "@/lib/career-profiles/presentation";
import type { CareerProfileSummary } from "@/lib/progress/types";
import { cn } from "@/lib/utils";

/** The learner's own Career Profiles lead; the rest wait behind "Other profiles". */
export function ProfileChips({
  profiles,
  selectedKey,
  defaultKey,
  learnerKeys,
  basePath,
}: {
  profiles: CareerProfileSummary[];
  selectedKey: string;
  defaultKey: string | null;
  learnerKeys: string[];
  basePath: string;
}) {
  const ordered =
    defaultKey === null
      ? profiles
      : [...profiles].sort(
          (left, right) => Number(right.key === defaultKey) - Number(left.key === defaultKey),
        );
  const mine =
    learnerKeys.length === 0
      ? ordered
      : ordered.filter(
          (profile) =>
            learnerKeys.includes(profile.key) ||
            profile.key === defaultKey ||
            profile.key === selectedKey,
        );
  const others = ordered.filter((profile) => !mine.includes(profile));
  const chip = (profile: CareerProfileSummary) => {
    const current = profile.key === selectedKey;
    const presentation = profilePresentation(profile.key);
    const Icon = presentation.icon;

    return (
      <Link
        key={profile.key}
        href={`${basePath}?profile=${encodeURIComponent(profile.key)}`}
        aria-current={current ? "page" : undefined}
        data-profile-accent={presentation.accent}
        className={cn(
          "inline-flex min-h-11 h-full items-center justify-start gap-1.5 rounded-full border px-3.5 py-2 text-left text-sm leading-snug transition-colors sm:whitespace-nowrap",
          current
            ? "border-primary bg-primary-subtle font-medium text-primary shadow-[inset_0_0_0_1px_var(--color-primary)]"
            : "border-border bg-surface text-text-secondary hover:border-border-strong hover:text-text-primary",
        )}
      >
        <Icon aria-hidden className="size-3.5 shrink-0" />
        {profile.displayName}
      </Link>
    );
  };

  return (
    <nav aria-label="Career Profile" className="flex flex-col gap-2">
      <div className="grid grid-cols-2 gap-2 sm:flex sm:flex-wrap">{mine.map(chip)}</div>
      {others.length > 0 && (
        <details className="group/other">
          <summary className="tap-link inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 rounded-field text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
            <ChevronRight
              aria-hidden
              className="size-4 shrink-0 transition-transform group-open/other:rotate-90"
            />
            {`Other profiles (${others.length})`}
          </summary>
          <div className="grid grid-cols-2 gap-2 pt-2 sm:flex sm:flex-wrap">{others.map(chip)}</div>
        </details>
      )}
    </nav>
  );
}
