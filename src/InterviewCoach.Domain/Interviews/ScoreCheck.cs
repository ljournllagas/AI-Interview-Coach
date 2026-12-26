using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Interviews;

/// <summary>A second AI check of one scored answer. It never changes the first check.</summary>
public sealed class ScoreCheck : IUserOwned
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid InterviewId { get; set; }
    public Guid TurnId { get; set; }
    public required string Reason { get; set; }
    public required string FirstScores { get; set; }
    public required string SecondScores { get; set; }
    public required string FirstModelId { get; set; }
    public required string FirstPromptVersion { get; set; }
    public decimal? FirstOverall { get; set; }
    public decimal? SecondOverall { get; set; }
    public required string Agreement { get; set; }
    public required string ModelId { get; set; }
    public required string PromptVersion { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
