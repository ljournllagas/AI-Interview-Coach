namespace InterviewCoach.Application.Certificates;

public sealed record CodingCertificateFacts(
    string TrackName,
    IReadOnlyList<string> Languages,
    int Total,
    int OwnPassed,
    DateTimeOffset FirstPassAt,
    DateTimeOffset LastPassAt);

public sealed record CertificateView(
    Guid Id,
    string Kind,
    string CareerProfileKey,
    string HolderName,
    string Code,
    DateTimeOffset IssuedAt,
    CodingCertificateFacts Facts);

public sealed record CodingTrackView(
    string CareerProfileKey,
    string TrackName,
    string State,
    int Total,
    IReadOnlyList<string> PassedKeys,
    int OwnPassed,
    int OwnNeeded,
    IReadOnlyList<string> OpenedBeforePass,
    string? NextChallengeKey);

public sealed record CertificateListView(
    bool Enabled,
    IReadOnlyList<CertificateView> Certificates,
    CodingTrackView? Track,
    IReadOnlyList<string> ClosedByDataDeletion);

public sealed record CreateCertificateInput(string? Kind, string? CareerProfileKey, string? TargetLevel, string? HolderName);

public sealed record CertificateNameInput(string? HolderName);

public sealed record CreatedCertificate(CertificateView Certificate, bool IsNew);

public static class CertificateErrors
{
    public static readonly (int Status, string Code, string Detail) NotFound =
        (404, "CERTIFICATE_NOT_FOUND", "Certificate not found.");

    public static readonly (int Status, string Code, string Detail) NotOffered =
        (409, "CERTIFICATE_NOT_OFFERED", "Certificates are not offered now.");

    public static readonly (int Status, string Code, string Detail) NotEarned =
        (409, "CERTIFICATE_NOT_EARNED", "You have not earned this certificate yet.");
}
