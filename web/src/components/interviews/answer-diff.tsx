import { diffAnswer } from "@/lib/interviews/answer-diff";

export function AnswerDiffView({
  original,
  stronger,
  heading = "What the stronger answer adds",
}: {
  original: string | null | undefined;
  stronger: string | null | undefined;
  heading?: string;
}) {
  const diff = diffAnswer(original, stronger);
  if (diff === null) return null;

  return (
    <section
      aria-label={heading}
      className="flex min-w-0 flex-col gap-2 rounded-tile border border-border bg-background/60 px-3 py-2.5"
    >
      <h4 className="font-heading text-sm font-semibold text-text-primary">{heading}</h4>
      {diff.additions.length > 0 && (
        <ul
          aria-label="Added points"
          className="flex flex-col gap-1 text-sm text-text-secondary"
        >
          {diff.additions.map((addition, index) => (
            <li key={`${index}-${addition}`} className="flex gap-2">
              <span
                aria-hidden
                className="mt-1.5 size-1.5 shrink-0 rounded-full bg-primary"
              />
              <span className="break-words text-pretty">{addition}</span>
            </li>
          ))}
        </ul>
      )}
      <ul aria-label="Answer changes" className="flex flex-col gap-1 text-sm">
        {diff.parts.map((part, index) => {
          const key = `part-${index}`;
          if (part.kind === "same") {
            return (
              <li
                key={key}
                className="break-words whitespace-pre-wrap text-text-secondary"
              >
                {part.text}
              </li>
            );
          }
          if (part.kind === "added") {
            return (
              <li
                key={key}
                className="flex flex-wrap items-baseline gap-2 rounded-field border-l-2 border-success/30 bg-success/5 px-2 py-1"
              >
                <span className="shrink-0 text-xs font-semibold tracking-[0.12em] text-success uppercase">
                  Added
                </span>
                <span className="min-w-0 break-words whitespace-pre-wrap text-text-primary">
                  {part.text}
                </span>
              </li>
            );
          }
          if (part.kind === "removed") {
            return (
              <li
                key={key}
                className="flex flex-wrap items-baseline gap-2 rounded-field border-l-2 border-danger/30 bg-danger/5 px-2 py-1"
              >
                <span className="shrink-0 text-xs font-semibold tracking-[0.12em] text-danger uppercase">
                  Removed
                </span>
                <span className="min-w-0 break-words whitespace-pre-wrap text-text-secondary">
                  {part.text}
                </span>
              </li>
            );
          }
          return (
            <li
              key={key}
              className="flex flex-col gap-1 rounded-field border-l-2 border-warning/30 bg-warning/5 px-2 py-1"
            >
              <span className="text-xs font-semibold tracking-[0.12em] text-warning uppercase">
                Changed
              </span>
              <div className="flex flex-col gap-0.5">
                <p>
                  <span className="font-semibold text-text-primary">Before: </span>
                  <del className="break-words whitespace-pre-wrap text-text-secondary">
                    {part.before}
                  </del>
                </p>
                <p>
                  <span className="font-semibold text-text-primary">After: </span>
                  <ins className="break-words whitespace-pre-wrap text-text-primary no-underline">
                    {part.after}
                  </ins>
                </p>
              </div>
            </li>
          );
        })}
      </ul>
    </section>
  );
}
