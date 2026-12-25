import { Dumbbell } from "lucide-react";

import { LinkButton } from "@/components/ui/button";
import { drillsForProfile } from "@/lib/drills/interview-drills";
import { weakSpotHref, type SelfRatedCompetency } from "@/lib/progress/weak-spot";

export function drillCompetencyNames(profileKey: string): Map<string, string> {
  return new Map(
    drillsForProfile(profileKey).map((drill) => [drill.competencyKey, drill.competencyName]),
  );
}

/** The weakest self-rated competency with its evidence and one action on the weak item. */
export function WeakSpot({
  profileKey,
  name,
  spot,
  primary,
}: {
  profileKey: string;
  name: string;
  spot: SelfRatedCompetency;
  /** False when the page already has a solid primary that is more urgent. */
  primary: boolean;
}) {
  const evidence = [
    spot.weakDrills > 0 && `${spot.weakDrills} ${spot.weakDrills === 1 ? "drill" : "drills"}`,
    spot.weakQuestions > 0 &&
      `${spot.weakQuestions} ${spot.weakQuestions === 1 ? "question" : "questions"}`,
  ]
    .filter(Boolean)
    .join(", ");

  return (
    <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
      <div className="min-w-0">
        <p className="font-medium text-text-primary">{`Weakest so far: ${name}`}</p>
        <p className="text-sm text-text-secondary">{`Self-rated: ${evidence} Needs practice`}</p>
      </div>
      <LinkButton
        href={weakSpotHref(profileKey, spot)}
        variant={primary ? "default" : "outline"}
        className="min-h-11 shrink-0"
      >
        <Dumbbell aria-hidden />
        Practice it<span className="sr-only">: {name}</span>
      </LinkButton>
    </div>
  );
}
