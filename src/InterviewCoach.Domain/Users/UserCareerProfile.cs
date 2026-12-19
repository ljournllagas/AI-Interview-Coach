namespace InterviewCoach.Domain.Users;

public sealed class UserCareerProfile : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid CareerProfileId { get; set; }

    public bool IsPrimary { get; set; }

    public DateTimeOffset SelectedAt { get; set; }
}
