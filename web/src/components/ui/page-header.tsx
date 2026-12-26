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
    <div className="flex flex-col gap-2.5">
      <div className="flex flex-col gap-2.5 sm:grid sm:grid-cols-[minmax(0,1fr)_auto] sm:items-start sm:gap-x-6">
        <div className="flex min-w-0 flex-col gap-2.5 sm:col-start-1 sm:row-start-1">
          {eyebrow && (
            <p className="eyebrow flex items-center gap-2 text-text-muted">
              <span aria-hidden className="size-1.5 rounded-full bg-signal" />
              {eyebrow}
            </p>
          )}
          <h1 className="font-heading text-3xl leading-[1.04] font-semibold tracking-[-0.04em] text-balance break-words text-text-primary sm:text-4xl">
            {title}
          </h1>
        </div>
        {description && (
          <p className="order-2 max-w-xl text-base leading-relaxed text-text-secondary sm:col-start-1 sm:row-start-2 sm:order-none">
            {description}
          </p>
        )}
        {actions && (
          <div className="order-3 flex flex-wrap items-center gap-2.5 sm:col-start-2 sm:row-start-1 sm:order-none sm:shrink-0 sm:justify-end sm:pt-0.5">
            {actions}
          </div>
        )}
      </div>
    </div>
  );
}
