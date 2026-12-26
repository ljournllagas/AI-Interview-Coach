using System.Text;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;

namespace InterviewCoach.Infrastructure.DesignProblems;

// What a judge or a hint needs to know about a design Turn. It is our own reviewed content, so it is trusted.
public sealed record DesignContext(
    string Title, string Goal, string Context, IReadOnlyList<string> Constraints, string Stage);

public static class DesignContexts
{
    // Null for a Turn of a standard Interview.
    public static DesignContext? For(Interview interview, InterviewTurn turn) =>
        turn.DesignStage is { } stage
        && DesignProblemCatalog.Find(new InterviewPlanner().Parse(interview.Plan).DesignProblemId) is { } problem
            ? new DesignContext(problem.Title, problem.Goal, problem.Context, problem.Constraints, stage)
            : null;

    internal static void Append(StringBuilder builder, DesignContext design)
    {
        builder.AppendLine($"Design problem: {design.Title}");
        builder.AppendLine($"Goal: {design.Goal}");
        builder.AppendLine($"Context: {design.Context}");
        builder.AppendLine("Constraints:");
        foreach (var constraint in design.Constraints)
        {
            builder.AppendLine($"- {constraint}");
        }

        builder.AppendLine($"Design stage: {design.Stage}");
        builder.AppendLine("Judge the answer for this stage of the design.");
    }
}
