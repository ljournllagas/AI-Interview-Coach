import type { ReactNode } from "react";

export function PageHeader({
  eyebrow,
  title,
  description,
  actions,
}: {
  eyebrow?: string;
  title: string;
  description?: string;
  actions?: ReactNode;
}) {
  return (
    <div className="flex flex-col gap-5 sm:flex-row sm:items-end sm:justify-between">
      <div className="flex min-w-0 flex-col gap-2.5">
        {eyebrow && (
          <p className="eyebrow flex items-center gap-2 text-text-muted">
            <span aria-hidden className="size-1.5 rounded-full bg-signal" />
            {eyebrow}
          </p>
        )}
        <h1 className="font-heading text-3xl leading-[1.04] font-semibold tracking-[-0.04em] text-balance text-text-primary sm:text-4xl">
          {title}
        </h1>
        {description && (
          <p className="max-w-2xl text-base leading-relaxed text-text-secondary">
            {description}
          </p>
        )}
      </div>
      {actions && <div className="flex flex-wrap items-center gap-2.5">{actions}</div>}
    </div>
  );
}
