export default function AppLoading() {
  return (
    <div role="status" aria-live="polite" className="flex flex-col gap-6">
      <span className="sr-only">Loading this page.</span>
      <div className="flex flex-col gap-3 border-b border-border pb-6">
        <div className="h-3 w-24 animate-pulse rounded-full bg-text-muted/25" />
        <div className="h-8 w-56 max-w-full animate-pulse rounded-[var(--radius-control)] bg-text-muted/25" />
      </div>
      <div className="h-64 animate-pulse rounded-[var(--radius-card)] border border-border bg-text-muted/25" />
    </div>
  );
}
