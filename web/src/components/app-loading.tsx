export default function AppLoading() {
  return (
    <div role="status" aria-live="polite" className="flex flex-col gap-6">
      <span className="sr-only">Loading this page…</span>
      <div className="flex flex-col gap-3 border-b border-border pb-6">
        <div className="h-3 w-28 animate-pulse rounded-full bg-surface" />
        <div className="h-8 w-64 animate-pulse rounded-[var(--radius-control)] bg-surface" />
        <div className="h-3 w-96 max-w-full animate-pulse rounded-full bg-surface" />
      </div>
      <div className="grid grid-cols-2 gap-4 xl:grid-cols-4">
        {[0, 1, 2, 3].map((index) => (
          <div
            key={index}
            className="flex h-28 animate-pulse flex-col gap-3 rounded-[var(--radius-card)] border border-border bg-surface p-4"
          >
            <div className="h-3 w-24 rounded-full bg-background" />
            <div className="h-7 w-16 rounded-[var(--radius-control)] bg-background" />
          </div>
        ))}
      </div>
      <div className="flex flex-col gap-2">
        {[0, 1, 2].map((index) => (
          <div
            key={index}
            className="h-16 animate-pulse rounded-[var(--radius-card)] border border-border bg-surface"
          />
        ))}
      </div>
    </div>
  );
}
