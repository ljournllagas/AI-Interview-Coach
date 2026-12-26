import type { Star } from "@/lib/interviews/types";

const parts = [
  ["situation", "Situation"],
  ["task", "Task"],
  ["action", "Action"],
  ["result", "Result"],
] as const;

const ratingWords = { missing: "Missing", weak: "Weak", clear: "Clear" };

const ownershipLines = {
  own: "Your own actions: Clear",
  mixed: "Your own actions: Partly. Say what you did yourself.",
  team: "Your own actions: Not shown. Say what you did yourself.",
};

/** The STAR structure of one behavioral answer; the rating word carries the meaning, not color. */
export function StarRow({ star }: { star: Star }) {
  return (
    <section className="flex flex-col gap-2">
      <h3 className="font-heading text-sm font-semibold text-text-primary">STAR structure</h3>
      <ul className="flex flex-col divide-y divide-border rounded-tile border border-border">
        {parts.map(([key, label]) => (
          <li key={key} className="flex flex-col gap-1 px-3 py-2">
            <p className="flex items-center justify-between gap-2 text-sm font-medium text-text-primary">
              <span>{label}</span>
              <span className="rounded-full bg-surface px-2 py-0.5 text-xs text-text-secondary ring-1 ring-border">
                {ratingWords[star[key].rating]}
              </span>
            </p>
            {star[key].evidence !== "" && (
              <p className="text-sm text-pretty text-text-secondary">{star[key].evidence}</p>
            )}
          </li>
        ))}
      </ul>
      {star.ownership && (
        <p className="text-sm text-text-secondary">{ownershipLines[star.ownership]}</p>
      )}
      {star.measurableResult !== null && (
        <p className="text-sm text-text-secondary">
          {star.measurableResult
            ? "Measurable result: Yes"
            : "Measurable result: No. Give a number or a concrete outcome."}
        </p>
      )}
    </section>
  );
}
