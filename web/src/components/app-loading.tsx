export default function AppLoading() {
  return (
    <div role="status" aria-live="polite" className="flex flex-col gap-6">
      <span className="sr-only">Loading this page.</span>
      <p aria-hidden className="text-sm text-text-muted">
        Preparing this page…
      </p>
      <div className="flex flex-col gap-3 border-b border-border pb-6">
        <div className="h-3 w-24 animate-pulse rounded-full bg-text-muted/25" />
        <div className="h-8 w-56 max-w-full animate-pulse rounded-[var(--radius-control)] bg-text-muted/25" />
        <div className="h-3 w-80 max-w-full animate-pulse rounded-full bg-text-muted/25" />
      </div>
      <div className="flex flex-col gap-3 rounded-[var(--radius-card)] border border-border bg-surface p-4">
        <div className="h-4 w-40 max-w-full animate-pulse rounded-full bg-text-muted/25" />
        <div className="h-3 w-3/4 max-w-full animate-pulse rounded-full bg-text-muted/10" />
        <div className="h-3 w-2/3 max-w-full animate-pulse rounded-full bg-text-muted/10" />
      </div>
    </div>
  );
}
