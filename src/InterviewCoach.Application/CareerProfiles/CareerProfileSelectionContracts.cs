namespace InterviewCoach.Application.CareerProfiles;

public sealed record SelectedCareerProfileView(
    string ProfileKey,
    string DisplayName,
    string Description,
    bool IsPrimary,
    DateTimeOffset SelectedAt);

public sealed record CareerProfileSelectionsView(IReadOnlyList<SelectedCareerProfileView> Profiles);
