using System.Text.Json;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Progress;

public sealed class ProgressService(AppDbContext db, TimeProvider clock)
{
    public async Task<DocumentOutcome<ProgressOverviewView>> GetOverviewAsync(
        string? careerProfileKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(careerProfileKey))
        {
            return Invalid<ProgressOverviewView>(
                "careerProfileKey",
                ProgressErrors.CareerProfileRequired);
        }

        var profile = await ProgressProfileContext.LoadAsync(
            db,
            careerProfileKey.Trim(),
            cancellationToken);
        if (profile is null)
        {
            return Failed<ProgressOverviewView>(ProgressErrors.CareerProfileNotFound);
        }

        var interviews = await db.Interviews
            .AsNoTracking()
            .Where(interview => interview.CareerProfileId == profile.ProfileId
                && interview.Status == InterviewStatuses.Ended
                && interview.EndedAt != null)
            .Select(interview => new
            {
                interview.Id,
                interview.EndedAt,
                interview.TargetLevel,
                interview.RubricVersion,
                interview.Mode,
                interview.Format,
            })
            .ToListAsync(cancellationToken);

        var completed = new List<CompletedProgressReport>();
        if (interviews.Count > 0)
        {
            var interviewIds = interviews.Select(interview => interview.Id).ToList();
            var reports = await db.InterviewReports
                .AsNoTracking()
                .Where(report => interviewIds.Contains(report.InterviewId))
                .Select(report => new { report.InterviewId, report.Version, report.Status, report.Report })
                .ToListAsync(cancellationToken);
            var latestByInterview = reports
                .GroupBy(report => report.InterviewId)
                .ToDictionary(group => group.Key, group => group.MaxBy(report => report.Version)!);

            foreach (var interview in interviews)
            {
                if (!latestByInterview.TryGetValue(interview.Id, out var report)
                    || report.Status != ReportStatuses.Completed)
                {
                    continue;
                }

                var parsed = ParseReport(report.Report);
                if (parsed is null)
                {
                    continue;
                }

                completed.Add(new CompletedProgressReport(
                    interview.Id,
                    interview.EndedAt!.Value,
                    interview.TargetLevel,
                    interview.RubricVersion,
                    interview.Mode,
                    parsed.Overall,
                    parsed.Dimensions,
                    parsed.Weaknesses,
                    interview.Format));
            }
        }

        var derived = ProgressRules.BuildOverview(completed);
        return Ok(new ProgressOverviewView(
            profile.ProfileKey,
            profile.DisplayName,
            profile.VersionNumber,
            profile.RubricVersion,
            completed.Count,
            derived.RecentReports,
            derived.Comparable,
            derived.Latest,
            derived.Previous,
            derived.Delta,
            derived.Dimensions,
            derived.RecurringGaps));
    }

    public async Task<DocumentOutcome<SkillsProgressView>> GetSkillsAsync(
        string? careerProfileKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(careerProfileKey))
        {
            return Invalid<SkillsProgressView>(
                "careerProfileKey",
                ProgressErrors.CareerProfileRequired);
        }

        var profile = await ProgressProfileContext.LoadAsync(
            db,
            careerProfileKey.Trim(),
            cancellationToken);
        if (profile is null)
        {
            return Failed<SkillsProgressView>(ProgressErrors.CareerProfileNotFound);
        }

        var mappingRows = await LoadMappingsAsync(profile, null, cancellationToken);
        var catalogue = BuildCatalogue(mappingRows);
        var snapshots = await LoadSnapshotsAsync(
            profile,
            catalogue.Select(skill => skill.Id).ToList(),
            cancellationToken);
        var views = catalogue
            .Select(skill => BuildSkillView(
                skill,
                snapshots.GetValueOrDefault(skill.Id) ?? []))
            .ToList();
        return Ok(new SkillsProgressView(
            profile.ProfileKey,
            profile.DisplayName,
            profile.VersionNumber,
            profile.RubricVersion,
            views));
    }

    public async Task<DocumentOutcome<SkillProgressView>> SetManualLevelAsync(
        Guid skillId,
        ManualSkillLevelInput input,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.CareerProfileKey))
        {
            return Invalid<SkillProgressView>(
                "careerProfileKey",
                ProgressErrors.CareerProfileRequired);
        }

        var profile = await ProgressProfileContext.LoadAsync(
            db,
            input.CareerProfileKey.Trim(),
            cancellationToken);
        if (profile is null)
        {
            return Failed<SkillProgressView>(ProgressErrors.CareerProfileNotFound);
        }

        var mappingRows = await LoadMappingsAsync(profile, skillId, cancellationToken);
        var skill = BuildCatalogue(mappingRows).SingleOrDefault();
        if (skill is null)
        {
            return Failed<SkillProgressView>(ProgressErrors.SkillNotFound);
        }

        var errors = new Dictionary<string, string[]>();
        if (!SkillProficiencyRules.IsValidProficiency(input.Proficiency))
        {
            errors["proficiency"] = [ProgressErrors.ProficiencyRequired];
        }

        var explanation = input.Explanation?.Trim();
        if (string.IsNullOrEmpty(explanation) || explanation.Length > 500)
        {
            errors["explanation"] = [ProgressErrors.ExplanationInvalid];
        }

        if (errors.Count > 0)
        {
            return new DocumentOutcome<SkillProgressView>.Invalid(errors);
        }

        var now = clock.GetUtcNow();
        db.SkillAssessments.Add(new SkillAssessment
        {
            Id = Guid.NewGuid(),
            InterviewId = null,
            TurnId = null,
            CareerProfileId = profile.ProfileId,
            SkillId = skill.Id,
            CompetencyKey = null,
            Source = "manual",
            Proficiency = input.Proficiency!,
            Confidence = null,
            Evidence = null,
            Explanation = explanation,
            AssessedAt = now,
            CreatedAt = now,
        });
        await db.SaveChangesAsync(cancellationToken);

        var snapshots = await LoadSnapshotsAsync(profile, [skill.Id], cancellationToken);
        return Ok(BuildSkillView(skill, snapshots.GetValueOrDefault(skill.Id) ?? []));
    }

    private async Task<List<SkillMappingRow>> LoadMappingsAsync(
        ProgressProfileContext profile,
        Guid? skillId,
        CancellationToken cancellationToken)
    {
        var rows = await (
            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
            join mapping in db.ProfileCompetencySkills.AsNoTracking()
                on profileCompetency.Id equals mapping.ProfileCompetencyId
            join skill in db.SkillCatalog.AsNoTracking()
                on mapping.SkillId equals skill.Id
            join competency in db.CareerCompetencies.AsNoTracking()
                on profileCompetency.CompetencyId equals competency.Id
            where profileCompetency.CareerProfileVersionId == profile.VersionId
                && skill.Status == "active"
                && (skillId == null || skill.Id == skillId)
            orderby skill.DisplayName, skill.SkillKey
            select new
            {
                SkillId = skill.Id,
                skill.SkillKey,
                SkillDisplayName = skill.DisplayName,
                SkillCategory = skill.Category,
                CompetencyKey = competency.CompetencyKey,
                CompetencyDisplayName = competency.DisplayName,
            }).ToListAsync(cancellationToken);

        return rows
            .Select(row => new SkillMappingRow(
                row.SkillId,
                row.SkillKey,
                row.SkillDisplayName,
                row.SkillCategory,
                row.CompetencyKey,
                row.CompetencyDisplayName))
            .ToList();
    }

    private static List<CatalogueSkill> BuildCatalogue(IReadOnlyList<SkillMappingRow> rows) =>
        rows
            .GroupBy(row => row.SkillId)
            .Select(group =>
            {
                var first = group.First();
                var competencies = group
                    .Select(row => new SkillCompetencyView(row.CompetencyKey, row.CompetencyDisplayName))
                    .DistinctBy(competency => competency.Key)
                    .OrderBy(competency => competency.Key, StringComparer.Ordinal)
                    .ToList();
                return new CatalogueSkill(
                    first.SkillId,
                    first.SkillKey,
                    first.DisplayName,
                    first.Category,
                    competencies);
            })
            .OrderBy(skill => skill.DisplayName, StringComparer.Ordinal)
            .ThenBy(skill => skill.SkillKey, StringComparer.Ordinal)
            .ToList();

    private async Task<Dictionary<Guid, List<SkillAssessmentSnapshot>>> LoadSnapshotsAsync(
        ProgressProfileContext profile,
        IReadOnlyList<Guid> skillIds,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, List<SkillAssessmentSnapshot>>();
        if (skillIds.Count == 0)
        {
            return result;
        }

        var assessments = await db.SkillAssessments
            .AsNoTracking()
            .Where(assessment => assessment.CareerProfileId == profile.ProfileId
                && skillIds.Contains(assessment.SkillId))
            .ToListAsync(cancellationToken);
        var interviewIds = assessments
            .Where(assessment => assessment.InterviewId is not null)
            .Select(assessment => assessment.InterviewId!.Value)
            .Distinct()
            .ToList();
        var interviewInfo = interviewIds.Count == 0
            ? new Dictionary<Guid, (string Status, string Mode)>()
            : (await db.Interviews
                .AsNoTracking()
                .Where(interview => interviewIds.Contains(interview.Id))
                .Select(interview => new { interview.Id, interview.Status, interview.Mode })
                .ToListAsync(cancellationToken))
                .ToDictionary(
                    interview => interview.Id,
                    interview => (interview.Status, interview.Mode));

        foreach (var assessment in assessments)
        {
            var qualifying = false;
            if (assessment.Source == "ai"
                && assessment.InterviewId is { } interviewId
                && interviewInfo.TryGetValue(interviewId, out var info))
            {
                qualifying = info.Status == InterviewStatuses.Ended
                    && info.Mode == InterviewModes.Interview;
            }

            if (!result.TryGetValue(assessment.SkillId, out var list))
            {
                list = [];
                result[assessment.SkillId] = list;
            }

            list.Add(new SkillAssessmentSnapshot(
                assessment.Id,
                assessment.Source,
                assessment.Proficiency,
                assessment.Confidence,
                assessment.Evidence,
                assessment.Explanation,
                assessment.AssessedAt,
                assessment.CreatedAt,
                assessment.InterviewId,
                assessment.TurnId,
                assessment.CompetencyKey,
                qualifying));
        }

        return result;
    }

    private static SkillProgressView BuildSkillView(
        CatalogueSkill skill,
        IReadOnlyList<SkillAssessmentSnapshot> rows)
    {
        var ordered = SkillProficiencyRules.NewestFirst(rows);
        var level = SkillProficiencyRules.Resolve(ordered);
        return new SkillProgressView(
            skill.Id,
            skill.SkillKey,
            skill.DisplayName,
            skill.Category,
            skill.Competencies,
            level.Proficiency,
            level.Source,
            level.Confidence,
            ordered.Count(row => row.Source == "ai"),
            ordered.Count(SkillProficiencyRules.IsQualifying),
            ordered.Count > 0 ? ordered[0].AssessedAt : null,
            level.ManualExplanation,
            ordered
                .Take(20)
                .Select(row => new SkillHistoryView(
                    row.Id,
                    row.Source,
                    row.Proficiency,
                    row.Confidence,
                    row.Evidence,
                    row.Explanation,
                    row.AssessedAt,
                    row.InterviewId,
                    row.TurnId,
                    row.CompetencyKey))
                .ToList());
    }

    internal static ParsedReport? ParseReport(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("overall", out var overallElement)
                || overallElement.ValueKind != JsonValueKind.Number
                || !overallElement.TryGetDecimal(out var overall))
            {
                return null;
            }

            var dimensions = new List<ReportDimensionView>();
            if (root.TryGetProperty("dimensions", out var dimensionsElement)
                && dimensionsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in dimensionsElement.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    var key = ReadString(item, "key");
                    if (string.IsNullOrEmpty(key))
                    {
                        continue;
                    }

                    int? score = null;
                    if (item.TryGetProperty("score", out var scoreElement)
                        && scoreElement.ValueKind == JsonValueKind.Number
                        && scoreElement.TryGetDecimal(out var scoreValue))
                    {
                        score = (int)Math.Round(scoreValue, MidpointRounding.AwayFromZero);
                    }

                    var assessed = item.TryGetProperty("assessed", out var assessedElement)
                        && assessedElement.ValueKind == JsonValueKind.True;
                    var weight = 0m;
                    if (item.TryGetProperty("weight", out var weightElement)
                        && weightElement.ValueKind == JsonValueKind.Number)
                    {
                        weightElement.TryGetDecimal(out weight);
                    }

                    dimensions.Add(new ReportDimensionView(
                        key,
                        ReadString(item, "displayName") ?? key,
                        score,
                        assessed,
                        weight,
                        ReadString(item, "evidence") ?? string.Empty));
                }
            }

            var weaknesses = new List<string>();
            if (root.TryGetProperty("weaknesses", out var weaknessesElement)
                && weaknessesElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in weaknessesElement.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String && item.GetString() is { } weakness)
                    {
                        weaknesses.Add(weakness);
                    }
                }
            }

            return new ParsedReport(overall, dimensions, weaknesses);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static DocumentOutcome<T> Ok<T>(T value) => new DocumentOutcome<T>.Ok(value);

    private static DocumentOutcome<T> Invalid<T>(string field, string message) =>
        new DocumentOutcome<T>.Invalid(new Dictionary<string, string[]> { [field] = [message] });

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);

    private sealed record SkillMappingRow(
        Guid SkillId,
        string SkillKey,
        string DisplayName,
        string Category,
        string CompetencyKey,
        string CompetencyDisplayName);

    private sealed record CatalogueSkill(
        Guid Id,
        string SkillKey,
        string DisplayName,
        string Category,
        IReadOnlyList<SkillCompetencyView> Competencies);

    internal sealed record ParsedReport(
        decimal Overall,
        IReadOnlyList<ReportDimensionView> Dimensions,
        IReadOnlyList<string> Weaknesses);
}
