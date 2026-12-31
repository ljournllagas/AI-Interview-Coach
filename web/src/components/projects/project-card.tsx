import { LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { projectHref } from "@/lib/career-profiles/links";
import { projectStatus } from "@/lib/projects/progress";
import type { ProjectProgress } from "@/lib/projects/types";

export function ProjectCard({ progress: { project, doneIds } }: { progress: ProjectProgress }) {
  const { doneSteps, next, started } = projectStatus(project, new Set(doneIds));
  const [line, action] = !next
    ? ["You built it. Can you explain it?", "Practise the questions"]
    : started
      ? [`${doneSteps} of ${project.steps.length} steps done. Next: ${next.title}.`, "Continue"]
      : ["Eight steps in your own GitHub. No AI key needed.", "See the project"];

  return (
    <Card>
      <CardHeader>
        <CardTitle>Build a project you can show</CardTitle>
        <p className="max-w-prose text-sm leading-relaxed text-text-secondary">{line}</p>
      </CardHeader>
      <CardContent>
        <LinkButton href={projectHref(project.profileKey)} variant="outline" className="w-fit">
          {action}
        </LinkButton>
      </CardContent>
    </Card>
  );
}
