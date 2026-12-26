using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.PrepBriefs;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.PrepBriefs;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Progress;
using InterviewCoach.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.PrepBriefs;

public sealed class PrepBriefService(
    AppDbContext db,
    IGenerativeAIProvider ai,
    SettingsService settings,
    ProgressService progress,
    GeminiOptions gemini,
    TimeProvider clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<DocumentOutcome<PrepBriefView>> GenerateAsync(
        Guid jobDescriptionId,
        PrepBriefInput input,
        CancellationToken ct)
    {
        var (context, failure) = await LoadContextAsync(
            jobDescriptionId,
            input.CareerProfileKey,
            input.ResumeVersionId,
            requireConsent: true,
            ct);
        if (context is null)
        {
            return failure!;
        }

        PrepBriefModel model;
        string modelId;
        try
        {
            var result = await ai.GenerateStructuredAsync<PrepBriefModel>(
                new StructuredRequest(
                    PrepBriefPrompts.OperationId(context.Version.Id),
                    TaskAliases.TextReasoning,
                    PrepBriefPrompts.SystemInstruction,
                    context.UserContent,
                    PrepBriefPrompts.SchemaJson,
                    InterviewId: null),
                ct);
            model = result.Value;
            modelId = result.ModelId;
        }
        catch (AiException error)
        {
            return new DocumentOutcome<PrepBriefView>.AiFailed(error);
        }

        var content = PrepBriefValidation.Normalize(model);
        if (content is null)
        {
            return Failed<PrepBriefView>(EvaluationErrors.AiOutputInvalid);
        }

        var now = clock.GetUtcNow();
        var brief = new PrepBrief
        {
            Id = Guid.NewGuid(),
            JobDescriptionVersionId = context.Version.Id,
            ResumeVersionId = context.ResumeVersion?.Id,
            CareerProfileId = context.Profile.ProfileId,
            InputHash = context.InputHash,
            PromptVersion = PrepBriefPrompts.PromptVersion,
            ModelId = modelId,
            Content = JsonSerializer.Serialize(content, JsonOptions),
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.PrepBriefs.Add(brief);
        await db.SaveChangesAsync(ct);

        return Ok(await ViewAsync(brief, ct));
    }

    public async Task<DocumentOutcome<PrepBriefView>> ReadLatestAsync(
        Guid jobDescriptionId,
        string? careerProfileKey,
        Guid? resumeVersionId,
        CancellationToken ct)
    {
        var (context, failure) = await LoadContextAsync(
            jobDescriptionId,
            careerProfileKey,
            resumeVersionId,
            requireConsent: false,
            ct);
        if (context is null)
        {
            return failure!;
        }

        var resumeId = context.ResumeVersion?.Id;
        var brief = await db.PrepBriefs
            .AsNoTracking()
            .Where(row => row.JobDescriptionVersionId == context.Version.Id
                && row.CareerProfileId == context.Profile.ProfileId
                && row.ResumeVersionId == resumeId
                && row.InputHash == context.InputHash
                && row.PromptVersion == PrepBriefPrompts.PromptVersion
                && row.ModelId == gemini.ReasoningModelId)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .FirstOrDefaultAsync(ct);
        if (brief is null)
        {
            return Failed<PrepBriefView>(PrepBriefErrors.NotFound);
        }

        return Ok(await ViewAsync(brief, ct));
    }

    public async Task<DocumentOutcome<PrepBriefView>> ReadAsync(
        Guid id,
        CancellationToken ct)
    {
        var brief = await db.PrepBriefs
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == id, ct);
        return brief is null
            ? Failed<PrepBriefView>(PrepBriefErrors.NotFound)
            : Ok(await ViewAsync(brief, ct));
    }

    private async Task<(Context? Value, DocumentOutcome<PrepBriefView>? Failure)> LoadContextAsync(
        Guid jobDescriptionId,
        string? careerProfileKey,
        Guid? resumeVersionId,
        bool requireConsent,
        CancellationToken ct)
    {
        var key = careerProfileKey?.Trim();
        if (string.IsNullOrEmpty(key))
        {
            return (null, Invalid<PrepBriefView>("careerProfileKey", ProgressErrors.CareerProfileRequired));
        }

        var job = await db.JobDescriptions
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == jobDescriptionId, ct);
        if (job is null)
        {
            return (null, Failed<PrepBriefView>(DocumentErrors.JobDescriptionNotFound));
        }

        var profile = await ProgressProfileContext.LoadAsync(db, key, ct);
        if (profile is null)
        {
            return (null, Failed<PrepBriefView>(ProgressErrors.CareerProfileNotFound));
        }

        if (requireConsent && await settings.GetStateAsync(ct) != AiConsentState.Current)
        {
            return (null, Failed<PrepBriefView>(InterviewErrors.ConsentRequired));
        }

        var version = await db.JobDescriptionVersions
            .AsNoTracking()
            .FirstOrDefaultAsync(
                row => row.JobDescriptionId == job.Id && row.VersionNumber == job.LatestVersionNumber,
                ct);
        if (version is null
            || version.AnalysisStatus != AnalysisStatuses.Completed
            || version.Analysis is null)
        {
            return (null, Failed<PrepBriefView>(PrepBriefErrors.InputNotReady));
        }

        ResumeVersion? resumeVersion = null;
        string? resumeName = null;
        if (resumeVersionId is { } resumeId)
        {
            resumeVersion = await db.ResumeVersions
                .AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == resumeId, ct);
            if (resumeVersion is null)
            {
                return (null, Failed<PrepBriefView>(DocumentErrors.DocumentVersionNotFound));
            }

            if (resumeVersion.AnalysisStatus != AnalysisStatuses.Completed
                || resumeVersion.Analysis is null)
            {
                return (null, Failed<PrepBriefView>(PrepBriefErrors.InputNotReady));
            }

            resumeName = await db.Resumes
                .AsNoTracking()
                .Where(row => row.Id == resumeVersion.ResumeId)
                .Select(row => row.DisplayName)
                .FirstOrDefaultAsync(ct) ?? string.Empty;
        }

        var overview = Unwrap(
            await progress.GetOverviewAsync(profile.ProfileKey, ct),
            out var overviewFailure);
        if (overview is null)
        {
            return (null, overviewFailure);
        }

        var skills = Unwrap(
            await progress.GetSkillsAsync(profile.ProfileKey, ct),
            out var skillsFailure);
        if (skills is null)
        {
            return (null, skillsFailure);
        }

        var practiceDrills = await LoadPracticeDrillsAsync(profile.ProfileId, ct);
        var codingRows = await db.CodingAttempts
            .AsNoTracking()
            .Where(row => row.CareerProfileKey == profile.ProfileKey)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Take(3)
            .Select(row => new
            {
                row.ChallengeKey,
                row.Language,
                row.Status,
                row.PassedTests,
                row.TotalTests,
                row.Feedback,
                row.Result,
            })
            .ToListAsync(ct);
        var codingAttempts = codingRows
            .Select(row => PrepBriefCodingEvidence.Normalize(
                row.ChallengeKey,
                CodingChallengeCatalog.Find(row.ChallengeKey)?.Challenge.Title,
                row.Language,
                row.Status,
                row.PassedTests,
                row.TotalTests,
                CodingAttemptDetail.Build(row.Feedback, row.Result)))
            .ToList();
        var frameworkRows = await db.ProfileCompetencies
            .AsNoTracking()
            .Where(row => row.CareerProfileVersionId == profile.VersionId)
            .OrderBy(row => row.SortOrder)
            .Select(row => new
            {
                row.Competency.CompetencyKey,
                row.Competency.DisplayName,
                row.Competency.Category,
                row.CoverageWeight,
                row.Competency.Description,
                row.LevelExpectations,
            })
            .ToListAsync(ct);
        var framework = frameworkRows
            .Select(row => new PrepBriefFrameworkCompetency(
                row.CompetencyKey,
                row.DisplayName,
                row.Category,
                row.CoverageWeight,
                row.Description,
                ProfileCompetencyGuidance.ParseLevelExpectations(row.LevelExpectations)))
            .ToList();
        var promptInput = new PrepBriefPromptInput(
            job.Title?.Trim() ?? string.Empty,
            job.Company?.Trim() ?? string.Empty,
            version.VersionNumber,
            version.RawText,
            version.Analysis,
            resumeVersion is null ? null : resumeName ?? string.Empty,
            resumeVersion?.VersionNumber,
            resumeVersion?.ExtractedText,
            resumeVersion?.Analysis,
            profile.DisplayName,
            overview,
            skills,
            practiceDrills,
            codingAttempts,
            framework);
        var userContent = PrepBriefPrompts.UserContent(promptInput);
        var inputHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(userContent))).ToLowerInvariant();
        return (new Context(job, version, resumeVersion, profile, promptInput, userContent, inputHash), null);
    }

    private async Task<IReadOnlyList<PrepBriefDrillEvidence>> LoadPracticeDrillsAsync(
        Guid profileId,
        CancellationToken ct)
    {
        var rows = await db.PracticeDrills
            .AsNoTracking()
            .Where(row => row.CareerProfileId == profileId
                && row.Status == PracticeDrillStatuses.Evaluated
                && row.Evaluation != null
                && row.EvaluatedAt != null)
            .OrderByDescending(row => row.EvaluatedAt)
            .ThenByDescending(row => row.Id)
            .Take(PrepBriefPrompts.MaxPracticeDrills)
            .Select(row => new { row.Question, row.QuestionType, row.Evaluation })
            .ToListAsync(ct);

        var drills = new List<PrepBriefDrillEvidence>();
        foreach (var row in rows)
        {
            var weaknesses = new List<string>();
            var scores = new List<string>();
            try
            {
                var evaluation = JsonSerializer.Deserialize<PracticeDrillEvaluationView>(
                    row.Evaluation!,
                    JsonOptions);
                if (evaluation is not null)
                {
                    if (evaluation.Weaknesses is not null)
                    {
                        var seen = new HashSet<string>(StringComparer.Ordinal);
                        foreach (var raw in evaluation.Weaknesses)
                        {
                            var value = raw?.Trim();
                            if (string.IsNullOrEmpty(value) || !seen.Add(value))
                            {
                                continue;
                            }

                            weaknesses.Add(value);
                            if (weaknesses.Count == PrepBriefPrompts.MaxDrillWeaknesses)
                            {
                                break;
                            }
                        }
                    }

                    if (evaluation.Dimensions is not null)
                    {
                        foreach (var dimension in evaluation.Dimensions)
                        {
                            if (dimension is null)
                            {
                                continue;
                            }

                            var displayName = dimension.DisplayName?.Trim();
                            if (!dimension.Assessed
                                || dimension.Score is null
                                || string.IsNullOrEmpty(displayName))
                            {
                                continue;
                            }

                            scores.Add(
                                $"{displayName}: {dimension.Score.Value.ToString("0.0", CultureInfo.InvariantCulture)}");
                            if (scores.Count == PrepBriefPrompts.MaxDrillScores)
                            {
                                break;
                            }
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Unusable stored output contributes no weaknesses or scores.
            }
            catch (NotSupportedException)
            {
                // Unusable stored output contributes no weaknesses or scores.
            }

            drills.Add(new PrepBriefDrillEvidence(
                row.Question ?? string.Empty,
                row.QuestionType ?? string.Empty,
                weaknesses,
                scores));
        }

        return drills;
    }

    private async Task<PrepBriefView> ViewAsync(PrepBrief brief, CancellationToken ct)
    {
        var version = await db.JobDescriptionVersions
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == brief.JobDescriptionVersionId, ct);
        var job = version is null
            ? null
            : await db.JobDescriptions
                .AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == version.JobDescriptionId, ct);
        var profile = await db.CareerProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == brief.CareerProfileId, ct);
        var currentDisplayName = profile is null
            ? null
            : await db.CareerProfileVersions
                .AsNoTracking()
                .Where(row => row.CareerProfileId == profile.Id
                    && row.Status == "published"
                    && row.VersionNumber == profile.CurrentVersionNumber)
                .Select(row => row.DisplayName)
                .FirstOrDefaultAsync(ct);
        var careerProfileDisplayName = currentDisplayName
            ?? await db.CareerProfileVersions
                .AsNoTracking()
                .Where(row => row.CareerProfileId == brief.CareerProfileId)
                .OrderByDescending(row => row.VersionNumber)
                .ThenByDescending(row => row.PublishedAt)
                .Select(row => row.DisplayName)
                .FirstOrDefaultAsync(ct)
            ?? profile?.DisplayName
            ?? string.Empty;

        Guid? resumeId = null;
        Guid? resumeVersionId = brief.ResumeVersionId;
        string? resumeName = null;
        int? resumeVersionNumber = null;
        if (brief.ResumeVersionId is { } linkedResumeVersionId)
        {
            var resumeVersion = await db.ResumeVersions
                .AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == linkedResumeVersionId, ct);
            if (resumeVersion is not null)
            {
                resumeId = resumeVersion.ResumeId;
                resumeVersionNumber = resumeVersion.VersionNumber;
                resumeName = await db.Resumes
                    .AsNoTracking()
                    .Where(row => row.Id == resumeVersion.ResumeId)
                    .Select(row => row.DisplayName)
                    .FirstOrDefaultAsync(ct);
            }
        }

        var content = JsonSerializer.Deserialize<PrepBriefContent>(brief.Content, JsonOptions)
            ?? new PrepBriefContent(string.Empty, [], [], [], []);
        var careerProfileKey = profile?.ProfileKey ?? string.Empty;
        var plannedChallenges = PrepBriefCodingPlan.Build(careerProfileKey, content);
        var recommendedCodingChallenges = new List<PrepBriefCodingRecommendationView>(plannedChallenges.Count);
        foreach (var challenge in plannedChallenges)
        {
            var latestAttempt = await db.CodingAttempts
                .AsNoTracking()
                .Where(row => row.CareerProfileKey == careerProfileKey
                    && row.ChallengeKey == challenge.ChallengeKey)
                .OrderByDescending(row => row.CreatedAt)
                .ThenByDescending(row => row.Id)
                .Select(row => new PrepBriefCodingAttemptView(
                    row.Id,
                    row.Status,
                    row.PassedTests,
                    row.TotalTests,
                    row.CreatedAt))
                .FirstOrDefaultAsync(ct);
            recommendedCodingChallenges.Add(challenge with { LatestAttempt = latestAttempt });
        }
        var recommendedCodingChallengeKey = recommendedCodingChallenges.Count == 0
            ? null
            : recommendedCodingChallenges[0].ChallengeKey;
        var studyLinks = await BuildStudyLinksAsync(careerProfileKey, content, ct);
        return new PrepBriefView(
            brief.Id,
            version?.JobDescriptionId ?? Guid.Empty,
            brief.JobDescriptionVersionId,
            string.IsNullOrWhiteSpace(job?.Title) ? "Untitled job description" : job.Title.Trim(),
            version?.VersionNumber ?? 0,
            resumeId,
            resumeVersionId,
            resumeName,
            resumeVersionNumber,
            careerProfileKey,
            careerProfileDisplayName,
            content,
            brief.CreatedAt,
            brief.UpdatedAt,
            recommendedCodingChallengeKey,
            recommendedCodingChallenges,
            studyLinks);
    }

    private async Task<IReadOnlyList<PrepBriefStudyLinkView>> BuildStudyLinksAsync(
        string careerProfileKey,
        PrepBriefContent content,
        CancellationToken ct)
    {
        var context = await ProgressProfileContext.LoadAsync(db, careerProfileKey, ct);
        if (context is null)
        {
            return [];
        }

        var options = await db.ProfileCompetencies
            .AsNoTracking()
            .Where(row => row.CareerProfileVersionId == context.VersionId)
            .OrderBy(row => row.SortOrder)
            .Select(row => new PrepBriefCompetencyOption(
                row.Competency.CompetencyKey,
                row.Competency.DisplayName,
                row.Competency.Description,
                row.LevelExpectations,
                row.SortOrder))
            .ToListAsync(ct);
        return MatchStudyLinks(content, options);
    }

    internal static IReadOnlyList<PrepBriefStudyLinkView> MatchStudyLinks(
        PrepBriefContent content,
        IReadOnlyList<PrepBriefCompetencyOption> options)
    {
        if (options.Count == 0)
        {
            return [];
        }

        var links = new List<PrepBriefStudyLinkView>();
        for (var index = 0; index < content.Gaps.Count; index++)
        {
            var matched = PrepBriefCompetencyMatcher.MatchConfident(content.Gaps[index].Title, options);
            if (matched is not null)
            {
                links.Add(new PrepBriefStudyLinkView("gap", index, matched.Key, matched.DisplayName));
            }
        }

        for (var index = 0; index < content.Requirements.Count; index++)
        {
            var requirement = content.Requirements[index];
            if (!string.Equals(requirement.Status, "gap", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(requirement.Status, "partial", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var matched = PrepBriefCompetencyMatcher.MatchConfident(requirement.Requirement, options);
            if (matched is not null)
            {
                links.Add(new PrepBriefStudyLinkView("requirement", index, matched.Key, matched.DisplayName));
            }
        }

        for (var index = 0; index < content.StudyActions.Count; index++)
        {
            var matched = PrepBriefCompetencyMatcher.MatchConfident(content.StudyActions[index], options);
            if (matched is not null)
            {
                links.Add(new PrepBriefStudyLinkView("study_action", index, matched.Key, matched.DisplayName));
            }
        }

        return links;
    }

    private static T? Unwrap<T>(
        DocumentOutcome<T> outcome,
        out DocumentOutcome<PrepBriefView>? failure)
    {
        switch (outcome)
        {
            case DocumentOutcome<T>.Ok ok:
                failure = null;
                return ok.Value;
            case DocumentOutcome<T>.Failed failed:
                failure = Failed<PrepBriefView>((failed.Status, failed.Code, failed.Detail));
                return default;
            case DocumentOutcome<T>.Invalid invalid:
                failure = new DocumentOutcome<PrepBriefView>.Invalid(invalid.Errors);
                return default;
            case DocumentOutcome<T>.AiFailed aiFailed:
                failure = new DocumentOutcome<PrepBriefView>.AiFailed(aiFailed.Error);
                return default;
            default:
                failure = Failed<PrepBriefView>(PrepBriefErrors.InputNotReady);
                return default;
        }
    }

    private static DocumentOutcome<T> Ok<T>(T value) => new DocumentOutcome<T>.Ok(value);

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);

    private static DocumentOutcome<T> Invalid<T>(string field, string message) =>
        new DocumentOutcome<T>.Invalid(new Dictionary<string, string[]> { [field] = [message] });

    private sealed record Context(
        JobDescription Job,
        JobDescriptionVersion Version,
        ResumeVersion? ResumeVersion,
        ProgressProfileContext Profile,
        PrepBriefPromptInput PromptInput,
        string UserContent,
        string InputHash);
}
