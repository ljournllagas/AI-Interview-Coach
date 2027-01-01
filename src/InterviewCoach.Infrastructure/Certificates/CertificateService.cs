using System.Text.Json;
using InterviewCoach.Application.Certificates;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.KnowledgeChecks;
using InterviewCoach.Domain.Certificates;
using InterviewCoach.Infrastructure.KnowledgeChecks;
using InterviewCoach.Infrastructure.Leaderboards;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.Infrastructure.Certificates;

// No logger here: the holder name must never reach a log.
public sealed class CertificateService(AppDbContext db, TimeProvider clock, IConfiguration configuration)
{
    private const int RulesVersion = 1;

    private const string NameMessage =
        "Use 2 to 60 characters: letters, spaces, hyphens and apostrophes. "
        + "Use a full stop only after an initial, before a space or at the end of the name.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private bool Enabled => bool.TryParse(configuration["Features:CodingCertificates"], out var on) && on;

    public async Task<CertificateListView> ListAsync(string? careerProfileKey, CancellationToken ct)
    {
        var rows = await db.Certificates.AsNoTracking().OrderBy(row => row.IssuedAt).ToListAsync(ct);
        var certificates = rows.Select(ToView).ToList();
        if (!Enabled)
        {
            return new CertificateListView(false, certificates, null, []);
        }

        var (passes, views) = await ReadEvidenceAsync(ct);
        CodingTrackView? shown = null;
        var closed = new List<string>();
        foreach (var track in Tracks())
        {
            var result = CodingCertificateRules.Evaluate(track.Keys, passes, views);
            var hasCertificate = rows.Any(row =>
                row.Kind == Certificate.CodingTrack && row.CareerProfileKey == track.ProfileKey);
            if (CodingCertificateRules.ClosedByDataDeletion(result, hasCertificate))
            {
                closed.Add(track.Name);
            }

            if (track.ProfileKey == careerProfileKey)
            {
                shown = new CodingTrackView(
                    track.ProfileKey,
                    track.Name,
                    CodingCertificateRules.State(result, hasCertificate),
                    result.Total,
                    result.PassedKeys,
                    result.OwnPassed,
                    result.OwnNeeded,
                    result.OpenedBeforePass,
                    result.NextChallengeKey);
            }
        }

        return new CertificateListView(true, certificates, shown, closed);
    }

    public async Task<DocumentOutcome<CreatedCertificate>> CreateAsync(CreateCertificateInput? input, CancellationToken ct)
    {
        var name = CodingCertificateRules.NormalizeName(input?.HolderName);
        var errors = new Dictionary<string, string[]>();
        if (input?.Kind is not (Certificate.CodingTrack or Certificate.KnowledgeCheck))
        {
            errors["kind"] = ["Only a coding track or Knowledge Check certificate can be created."];
        }

        if (input?.TargetLevel is not null)
        {
            errors["targetLevel"] = ["This certificate has no target level."];
        }

        if (name is null)
        {
            errors["holderName"] = [NameMessage];
        }

        if (errors.Count > 0)
        {
            return new DocumentOutcome<CreatedCertificate>.Invalid(errors);
        }

        // PostgreSQL refuses a NUL character, and no profile has one.
        var kind = input!.Kind!;
        var profileKey = input!.CareerProfileKey is { } key && !key.Contains('\0') ? key : null;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await ScoreEventWriter.LockAsync(db, db.RequireUserId(), ct);
        var existing = await db.Certificates.AsNoTracking().FirstOrDefaultAsync(
            row => row.Kind == kind && row.CareerProfileKey == profileKey,
            ct);
        if (existing is not null)
        {
            return new DocumentOutcome<CreatedCertificate>.Ok(new CreatedCertificate(ToView(existing), false));
        }

        var (facts, refused) = kind == Certificate.CodingTrack
            ? await EarnCodingTrackAsync(profileKey, ct)
            : await EarnKnowledgeCheckAsync(profileKey, ct);
        if (refused is { } error)
        {
            return Failed<CreatedCertificate>(error);
        }

        var certificate = new Certificate
        {
            Kind = kind,
            CareerProfileKey = profileKey!,
            HolderName = name!,
            Code = CodingCertificateRules.NewCode(),
            Facts = JsonSerializer.Serialize(facts, Json),
            RulesVersion = RulesVersion,
            IssuedAt = clock.GetUtcNow(),
        };
        db.Certificates.Add(certificate);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new DocumentOutcome<CreatedCertificate>.Ok(new CreatedCertificate(ToView(certificate), true));
    }

    private async Task<(object? Facts, (int Status, string Code, string Detail)? Refused)> EarnCodingTrackAsync(
        string? profileKey,
        CancellationToken ct)
    {
        if (!Enabled)
        {
            return (null, CertificateErrors.NotOffered);
        }

        var track = Tracks().FirstOrDefault(item => item.ProfileKey == profileKey);
        if (track is null)
        {
            return (null, CertificateErrors.NotEarned);
        }

        var (passes, views) = await ReadEvidenceAsync(ct);
        var result = CodingCertificateRules.Evaluate(track.Keys, passes, views);
        return result.Earned
            ? (new CodingCertificateFacts(
                track.Name,
                track.Languages,
                result.Total,
                result.OwnPassed,
                result.FirstPassAt!.Value,
                result.LastPassAt!.Value), null)
            : (null, CertificateErrors.NotEarned);
    }

    private async Task<(object? Facts, (int Status, string Code, string Detail)? Refused)> EarnKnowledgeCheckAsync(
        string? profileKey,
        CancellationToken ct)
    {
        var bank = profileKey is null ? null : KnowledgeCheckCatalog.ForProfile(profileKey);
        if (!KnowledgeCheckCatalog.IsOffered(configuration, bank))
        {
            return (null, CertificateErrors.NotOffered);
        }

        var pass = await db.KnowledgeCheckAttempts.AsNoTracking()
            .Where(row => row.CareerProfileKey == profileKey
                && row.SubmittedAt != null
                && row.CorrectCount >= KnowledgeCheckRules.PassMark)
            .OrderBy(row => row.SubmittedAt)
            .FirstOrDefaultAsync(ct);
        return pass is null
            ? (null, CertificateErrors.NotEarned)
            : (new KnowledgeCheckCertificateFacts(
                JsonSerializer.Deserialize<AttemptPaper>(pass.Questions, Json)!.ProfileName,
                KnowledgeCheckRules.QuestionCount,
                pass.CorrectCount!.Value,
                pass.SubmittedAt!.Value), null);
    }

    public async Task<DocumentOutcome<CertificateView>> GetAsync(Guid id, CancellationToken ct)
    {
        var row = await db.Certificates.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, ct);
        return row is null
            ? Failed<CertificateView>(CertificateErrors.NotFound)
            : new DocumentOutcome<CertificateView>.Ok(ToView(row));
    }

    public async Task<DocumentOutcome<CertificateView>> RenameAsync(Guid id, CertificateNameInput? input, CancellationToken ct)
    {
        var name = CodingCertificateRules.NormalizeName(input?.HolderName);
        if (name is null)
        {
            return new DocumentOutcome<CertificateView>.Invalid(
                new Dictionary<string, string[]> { ["holderName"] = [NameMessage] });
        }

        // One statement, so that a delete at the same moment gives "not found" and no error.
        await db.Certificates.Where(row => row.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.HolderName, name), ct);
        return await GetAsync(id, ct);
    }

    private static IEnumerable<Track> Tracks() => CodingChallengeCatalog.Challenges
        .GroupBy(challenge => challenge.CareerProfileKey, StringComparer.Ordinal)
        .Select(group => new Track(
            group.Key,
            group.First().CareerProfileDisplayName,
            group.Select(challenge => challenge.Language).Distinct().Order(StringComparer.Ordinal).ToList(),
            group.Select(challenge => challenge.Key).Order(StringComparer.Ordinal).ToList()));

    private static CertificateView ToView(Certificate row) => new(
        row.Id,
        row.Kind,
        row.CareerProfileKey,
        row.HolderName,
        row.Code,
        row.IssuedAt,
        row.Kind == Certificate.KnowledgeCheck
            ? JsonSerializer.Deserialize<KnowledgeCheckCertificateFacts>(row.Facts, Json)!
            : (object)JsonSerializer.Deserialize<CodingCertificateFacts>(row.Facts, Json)!);

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);

    // The first pass and the first view of each challenge.
    private async Task<(Dictionary<string, DateTimeOffset> Passes, Dictionary<string, DateTimeOffset> Views)> ReadEvidenceAsync(
        CancellationToken ct)
    {
        var passed = CodingStatus.ToWire(CodeExecutionStatus.Passed);
        var passes = await db.CodingAttempts
            .Where(attempt => attempt.Status == passed && attempt.PassedTests == attempt.TotalTests)
            .GroupBy(attempt => attempt.ChallengeKey)
            .Select(group => new { group.Key, At = group.Min(attempt => attempt.CreatedAt) })
            .ToDictionaryAsync(row => row.Key, row => row.At, ct);
        var views = await db.CodingSolutionOpens
            .GroupBy(open => open.ChallengeKey)
            .Select(group => new { group.Key, At = group.Min(open => open.FirstViewedAt) })
            .ToDictionaryAsync(row => row.Key, row => row.At, ct);
        return (passes, views);
    }

    private sealed record Track(string ProfileKey, string Name, IReadOnlyList<string> Languages, IReadOnlyList<string> Keys);
}
