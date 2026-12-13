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
    <div className="flex flex-col gap-4 border-b border-border pb-6 sm:flex-row sm:items-end sm:justify-between">
      <div className="flex min-w-0 flex-col gap-2">
        {eyebrow && (
          <p className="flex items-center gap-2 text-xs font-semibold tracking-[0.14em] text-text-muted uppercase">
            <span aria-hidden className="size-1.5 rounded-full bg-signal shadow-[0_0_8px_var(--palette-mint-400)]" />
            {eyebrow}
          </p>
        )}
        <h1 className="font-heading text-3xl leading-[1.1] font-semibold text-balance text-text-primary">
          {title}
        </h1>
        {description && <p className="max-w-2xl text-sm text-text-secondary">{description}</p>}
      </div>
      {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
    </div>
  );
}
