namespace InterviewCoach.Application.Auth;

public sealed record SignInAccount(Guid UserId, string Email, bool IsLegacyOwner, bool OnboardingCompleted);
