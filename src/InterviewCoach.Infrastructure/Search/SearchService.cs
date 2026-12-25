using System.Text.Json;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Search;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Drills;
using InterviewCoach.Infrastructure.Glossary;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.PrepBank;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Search;

public sealed class SearchService(AppDbContext db)
{
    public async Task<DocumentOutcome<SearchView>> SearchAsync(
        string? queryString,
        CancellationToken cancellationToken)
    {
        var basic = SearchRules.ParseQuery(queryString, null);
        var rawProfile = SearchRules.ReadRawValue(queryString, "profile")?.Trim() ?? string.Empty;
        var hasConcreteProfile = rawProfile.Length > 0
            && !string.Equals(rawProfile, SearchRules.All, StringComparison.Ordinal);
        if (basic.Errors.Count > 0 && !hasConcreteProfile)
        {
            return Invalid(basic.Errors);
        }

        var metadata = await LoadMetadataAsync(cancellationToken);
        var validation = SearchRules.ParseQuery(queryString, metadata.PublishedProfileKeys);
        if (!validation.IsValid)
        {
            return Invalid(validation.Errors);
        }

        var query = validation.Query!;
        var candidates = new Dictionary<string, IReadOnlyList<SearchItemView>>(StringComparer.Ordinal);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var terms = SearchRules.ExpandTerms(
            query.Q,
            GlossaryCatalog.All.Select(entry => (IReadOnlyList<string>)[entry.Term, .. entry.Aliases]));
        AddStaticCandidates(candidates, counts, query, terms, metadata);
        await AddUserCandidatesAsync(candidates, counts, query, metadata, cancellationToken);
        var rank = await ProfileRankAsync(metadata, cancellationToken);
        return new DocumentOutcome<SearchView>.Ok(
            SearchRules.BuildView(candidates, counts, query.Limit, query.Offset, rank));
    }

    /// <summary>
    /// Primary Career Profile first, then other selected profiles, then the rest. Items with no profile are the
    /// learner's own study content, so they are never demoted.
    /// </summary>
    private async Task<Func<SearchItemView, int>> ProfileRankAsync(
        ProfileMetadata metadata,
        CancellationToken cancellationToken)
    {
        var selected = await db.UserCareerProfiles
            .AsNoTracking()
            .OrderByDescending(row => row.IsPrimary)
            .ThenBy(row => row.SelectedAt)
            .ThenBy(row => row.CareerProfileId)
            .Select(row => row.CareerProfileId)
            .ToListAsync(cancellationToken);
        var ranks = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var profileId in selected)
        {
            if (metadata.ById.TryGetValue(profileId, out var profile))
            {
                ranks[profile.ProfileKey] = ranks.Count;
            }
        }

        return item => item.ProfileKey is null ? 0 : ranks.GetValueOrDefault(item.ProfileKey, ranks.Count);
    }

    private static void AddStaticCandidates(
        Dictionary<string, IReadOnlyList<SearchItemView>> candidates,
        Dictionary<string, int> counts,
        SearchQuery query,
        IReadOnlyList<string> terms,
        ProfileMetadata metadata)
    {
        if (SearchRules.IncludesType("prep_question", query.Type, query.Level))
        {
            AddStatic(candidates, counts, "prep_question", PrepCandidates(query, terms, metadata), query.Profile);
        }

        if (SearchRules.IncludesType("drill", query.Type, query.Level))
        {
            AddStatic(candidates, counts, "drill", DrillCandidates(query, terms, metadata), query.Profile);
        }

        if (SearchRules.IncludesType("coding_challenge", query.Type, query.Level))
        {
            AddStatic(candidates, counts, "coding_challenge", CodingCandidates(query, terms, metadata), query.Profile);
        }

        if (SearchRules.IncludesType("competency", query.Type, query.Level))
        {
            AddStatic(candidates, counts, "competency", CompetencyCandidates(query, terms, metadata), query.Profile);
        }
    }

    private static void AddStatic(
        Dictionary<string, IReadOnlyList<SearchItemView>> candidates,
        Dictionary<string, int> counts,
        string type,
        IEnumerable<SearchCandidate> source,
        string profile)
    {
        var items = SearchRules.SortCandidates(
                type,
                source.Where(candidate => SearchRules.MatchesProfile(candidate.Item.ProfileKey, profile)))
            .Select(candidate => candidate.Item)
            .ToList();
        if (items.Count > 0)
        {
            candidates[type] = items;
            counts[type] = items.Count;
        }
    }

    private async Task AddUserCandidatesAsync(
        Dictionary<string, IReadOnlyList<SearchItemView>> candidates,
        Dictionary<string, int> counts,
        SearchQuery query,
        ProfileMetadata metadata,
        CancellationToken cancellationToken)
    {
        Guid? profileId = null;
        if (query.Profile != SearchRules.All)
        {
            profileId = metadata.ByKey[query.Profile].ProfileId;
        }

        if (SearchRules.IncludesType("study_workspace", query.Type, query.Level))
        {
            await AddUserTypeAsync(
                candidates,
                counts,
                "study_workspace",
                () => SearchWorkspacesAsync(query, metadata, profileId, cancellationToken));
        }

        if (SearchRules.IncludesType("study_lesson", query.Type, query.Level))
        {
            await AddUserTypeAsync(
                candidates,
                counts,
                "study_lesson",
                () => SearchLessonsAsync(query, metadata, profileId, cancellationToken));
        }

        if (SearchRules.IncludesType("study_resource", query.Type, query.Level))
        {
            await AddUserTypeAsync(
                candidates,
                counts,
                "study_resource",
                () => SearchResourcesAsync(query, metadata, profileId, cancellationToken));
        }

        if (SearchRules.IncludesType("study_learning_record", query.Type, query.Level))
        {
            await AddUserTypeAsync(
                candidates,
                counts,
                "study_learning_record",
                () => SearchRecordsAsync(query, metadata, profileId, cancellationToken));
        }

        if (SearchRules.IncludesType("study_reference_doc", query.Type, query.Level))
        {
            await AddUserTypeAsync(
                candidates,
                counts,
                "study_reference_doc",
                () => SearchReferencesAsync(query, metadata, profileId, cancellationToken));
        }

        if (SearchRules.IncludesType("interview_report", query.Type, query.Level))
        {
            await AddUserTypeAsync(
                candidates,
                counts,
                "interview_report",
                () => SearchReportsAsync(query, metadata, cancellationToken));
        }
    }

    private static async Task AddUserTypeAsync(
        Dictionary<string, IReadOnlyList<SearchItemView>> candidates,
        Dictionary<string, int> counts,
        string type,
        Func<Task<(IReadOnlyList<SearchItemView> Items, int Count)>> search)
    {
        var (items, count) = await search();
        if (count > 0)
        {
            candidates[type] = items;
            counts[type] = count;
        }
    }

    private static IEnumerable<SearchCandidate> PrepCandidates(
        SearchQuery query,
        IReadOnlyList<string> terms,
        ProfileMetadata metadata)
    {
        foreach (var profile in metadata.Profiles)
        {
            var bank = PrepBankCatalog.Get(profile.ProfileKey);
            if (bank is null || bank.ProfileVersion != profile.VersionNumber)
            {
                continue;
            }

            foreach (var item in bank.Items)
            {
                if (query.Level != SearchRules.All
                    && !string.Equals(item.Level, query.Level, StringComparison.Ordinal))
                {
                    continue;
                }

                if (SearchRules.MatchedTerm(item.Question, terms) is null)
                {
                    continue;
                }

                var title = SearchRules.ClipTitle(item.Question);
                var competencyDisplayName = profile.CompetencyDisplayNames.GetValueOrDefault(
                    item.CompetencyKey,
                    item.CompetencyKey);
                var view = new SearchItemView(
                    item.Id,
                    "prep_question",
                    title,
                    title,
                    profile.ProfileKey,
                    profile.DisplayName,
                    item.CompetencyKey,
                    competencyDisplayName,
                    item.Level,
                    null,
                    null,
                    SearchRules.BuildDeepLink("prep_question", item.Id, profile.ProfileKey, item.CompetencyKey));
                yield return new SearchCandidate(view, SearchRules.MatchTier(item.Question, query.Q));
            }
        }
    }

    private static IEnumerable<SearchCandidate> DrillCandidates(
        SearchQuery query,
        IReadOnlyList<string> terms,
        ProfileMetadata metadata)
    {
        foreach (var entry in InterviewDrillCatalog.Entries)
        {
            if (SearchRules.MatchedTerm(entry.Title, terms) is null)
            {
                continue;
            }

            var published = metadata.ByKey.GetValueOrDefault(entry.ProfileKey);
            var title = SearchRules.ClipTitle(entry.Title);
            var view = new SearchItemView(
                entry.DrillId,
                "drill",
                title,
                title,
                entry.ProfileKey,
                published?.DisplayName ?? entry.ProfileKey,
                entry.CompetencyKey,
                published?.CompetencyDisplayNames.GetValueOrDefault(entry.CompetencyKey),
                null,
                null,
                null,
                SearchRules.BuildDeepLink("drill", entry.DrillId, entry.ProfileKey));
            yield return new SearchCandidate(view, SearchRules.MatchTier(entry.Title, query.Q));
        }
    }

    private static IEnumerable<SearchCandidate> CodingCandidates(
        SearchQuery query,
        IReadOnlyList<string> terms,
        ProfileMetadata metadata)
    {
        foreach (var challenge in CodingChallengeCatalog.Challenges)
        {
            var titleMatch = SearchRules.MatchedTerm(challenge.Title, terms) is not null;
            var descriptionTerm = SearchRules.MatchedTerm(challenge.Description, terms);
            if (!titleMatch && descriptionTerm is null)
            {
                continue;
            }

            var published = metadata.ByKey.GetValueOrDefault(challenge.CareerProfileKey);
            var title = SearchRules.ClipTitle(challenge.Title);
            var snippet = descriptionTerm is not null
                ? SearchRules.ClipSnippet(challenge.Description, descriptionTerm)
                : title;
            string? competencyKey = challenge.CompetencyKeys.Count > 0 ? challenge.CompetencyKeys[0] : null;
            var competencyDisplayName = competencyKey is not null && published is not null
                ? published.CompetencyDisplayNames.GetValueOrDefault(competencyKey)
                : null;
            var view = new SearchItemView(
                challenge.Key,
                "coding_challenge",
                title,
                snippet,
                challenge.CareerProfileKey,
                published?.DisplayName ?? challenge.CareerProfileKey,
                competencyKey,
                competencyDisplayName,
                null,
                challenge.Difficulty,
                challenge.Language,
                SearchRules.BuildDeepLink("coding_challenge", challenge.Key, challenge.CareerProfileKey));
            yield return new SearchCandidate(view, titleMatch ? 0 : 1);
        }
    }

    private static IEnumerable<SearchCandidate> CompetencyCandidates(
        SearchQuery query,
        IReadOnlyList<string> terms,
        ProfileMetadata metadata)
    {
        foreach (var profile in metadata.Profiles)
        {
            foreach (var competency in profile.Competencies)
            {
                var titleMatch = SearchRules.MatchedTerm(competency.DisplayName, terms) is not null;
                var descriptionTerm = SearchRules.MatchedTerm(competency.Description, terms);
                if (!titleMatch && descriptionTerm is null)
                {
                    continue;
                }

                var title = SearchRules.ClipTitle(competency.DisplayName);
                var snippet = descriptionTerm is not null
                    ? SearchRules.ClipSnippet(competency.Description, descriptionTerm)
                    : title;
                var id = $"{profile.ProfileKey}:{competency.Key}";
                var view = new SearchItemView(
                    id,
                    "competency",
                    title,
                    snippet,
                    profile.ProfileKey,
                    profile.DisplayName,
                    competency.Key,
                    competency.DisplayName,
                    null,
                    null,
                    null,
                    SearchRules.BuildDeepLink("competency", id, profile.ProfileKey, competency.Key));
                yield return new SearchCandidate(view, titleMatch ? 0 : 1, CompetencyOrder: competency.Order);
            }
        }
    }

    private async Task<(IReadOnlyList<SearchItemView> Items, int Count)> SearchWorkspacesAsync(
        SearchQuery query,
        ProfileMetadata metadata,
        Guid? profileId,
        CancellationToken cancellationToken)
    {
        var pattern = SearchRules.BuildPattern(query.Q);
        var filtered = db.StudyWorkspaces
            .AsNoTracking()
            .Where(row => EF.Functions.ILike(row.Topic, pattern, "\\")
                || EF.Functions.ILike(row.MissionMarkdown, pattern, "\\")
                || EF.Functions.ILike(row.NotesMarkdown, pattern, "\\"));
        if (profileId is not null)
        {
            var targetProfileId = profileId.Value;
            filtered = filtered.Where(row => row.CareerProfileId == targetProfileId);
        }

        var count = await filtered.CountAsync(cancellationToken);
        if (count == 0)
        {
            return ([], 0);
        }

        var rows = await filtered
            .OrderBy(row => EF.Functions.ILike(row.Topic, pattern, "\\") ? 0 : 1)
            .ThenByDescending(row => row.UpdatedAt)
            .ThenBy(row => row.Id)
            .Take(SearchRules.MaxWindow)
            .Select(row => new StudyRow(
                row.Id,
                row.Id,
                row.Topic,
                row.MissionMarkdown,
                row.NotesMarkdown,
                row.UpdatedAt,
                row.CareerProfileId,
                row.CompetencyKey))
            .ToListAsync(cancellationToken);
        return (rows.Select(row => BuildStudyItem("study_workspace", row, metadata, query.Q)).ToList(), count);
    }

    private async Task<(IReadOnlyList<SearchItemView> Items, int Count)> SearchLessonsAsync(
        SearchQuery query,
        ProfileMetadata metadata,
        Guid? profileId,
        CancellationToken cancellationToken)
    {
        var pattern = SearchRules.BuildPattern(query.Q);
        var joined = db.StudyLessons
            .AsNoTracking()
            .Join(
                db.StudyWorkspaces.AsNoTracking(),
                lesson => lesson.StudyWorkspaceId,
                workspace => workspace.Id,
                (lesson, workspace) => new { Lesson = lesson, Workspace = workspace });
        var filtered = joined.Where(pair => EF.Functions.ILike(pair.Lesson.Title, pattern, "\\")
            || EF.Functions.ILike(pair.Lesson.OneWin, pattern, "\\")
            || EF.Functions.ILike(pair.Lesson.BodyMarkdown, pattern, "\\"));
        if (profileId is not null)
        {
            var targetProfileId = profileId.Value;
            filtered = filtered.Where(pair => pair.Workspace.CareerProfileId == targetProfileId);
        }

        var count = await filtered.CountAsync(cancellationToken);
        if (count == 0)
        {
            return ([], 0);
        }

        var rows = await filtered
            .OrderBy(pair => EF.Functions.ILike(pair.Lesson.Title, pattern, "\\") ? 0 : 1)
            .ThenByDescending(pair => pair.Lesson.UpdatedAt)
            .ThenBy(pair => pair.Lesson.Id)
            .Take(SearchRules.MaxWindow)
            .Select(pair => new StudyRow(
                pair.Lesson.Id,
                pair.Lesson.StudyWorkspaceId,
                pair.Lesson.Title,
                pair.Lesson.OneWin,
                pair.Lesson.BodyMarkdown,
                pair.Lesson.UpdatedAt,
                pair.Workspace.CareerProfileId,
                pair.Workspace.CompetencyKey))
            .ToListAsync(cancellationToken);
        return (rows.Select(row => BuildStudyItem("study_lesson", row, metadata, query.Q)).ToList(), count);
    }

    private async Task<(IReadOnlyList<SearchItemView> Items, int Count)> SearchResourcesAsync(
        SearchQuery query,
        ProfileMetadata metadata,
        Guid? profileId,
        CancellationToken cancellationToken)
    {
        var pattern = SearchRules.BuildPattern(query.Q);
        var joined = db.StudyResources
            .AsNoTracking()
            .Join(
                db.StudyWorkspaces.AsNoTracking(),
                resource => resource.StudyWorkspaceId,
                workspace => workspace.Id,
                (resource, workspace) => new { Resource = resource, Workspace = workspace });
        var filtered = joined.Where(pair => EF.Functions.ILike(pair.Resource.Title, pattern, "\\")
            || EF.Functions.ILike(pair.Resource.Notes, pattern, "\\"));
        if (profileId is not null)
        {
            var targetProfileId = profileId.Value;
            filtered = filtered.Where(pair => pair.Workspace.CareerProfileId == targetProfileId);
        }

        var count = await filtered.CountAsync(cancellationToken);
        if (count == 0)
        {
            return ([], 0);
        }

        var rows = await filtered
            .OrderBy(pair => EF.Functions.ILike(pair.Resource.Title, pattern, "\\") ? 0 : 1)
            .ThenByDescending(pair => pair.Resource.UpdatedAt)
            .ThenBy(pair => pair.Resource.Id)
            .Take(SearchRules.MaxWindow)
            .Select(pair => new StudyRow(
                pair.Resource.Id,
                pair.Resource.StudyWorkspaceId,
                pair.Resource.Title,
                pair.Resource.Notes,
                null,
                pair.Resource.UpdatedAt,
                pair.Workspace.CareerProfileId,
                pair.Workspace.CompetencyKey))
            .ToListAsync(cancellationToken);
        return (rows.Select(row => BuildStudyItem("study_resource", row, metadata, query.Q)).ToList(), count);
    }

    private async Task<(IReadOnlyList<SearchItemView> Items, int Count)> SearchRecordsAsync(
        SearchQuery query,
        ProfileMetadata metadata,
        Guid? profileId,
        CancellationToken cancellationToken)
    {
        var pattern = SearchRules.BuildPattern(query.Q);
        var joined = db.StudyLearningRecords
            .AsNoTracking()
            .Join(
                db.StudyWorkspaces.AsNoTracking(),
                record => record.StudyWorkspaceId,
                workspace => workspace.Id,
                (record, workspace) => new { Record = record, Workspace = workspace });
        var filtered = joined.Where(pair => EF.Functions.ILike(pair.Record.Title, pattern, "\\")
            || EF.Functions.ILike(pair.Record.BodyMarkdown, pattern, "\\"));
        if (profileId is not null)
        {
            var targetProfileId = profileId.Value;
            filtered = filtered.Where(pair => pair.Workspace.CareerProfileId == targetProfileId);
        }

        var count = await filtered.CountAsync(cancellationToken);
        if (count == 0)
        {
            return ([], 0);
        }

        var rows = await filtered
            .OrderBy(pair => EF.Functions.ILike(pair.Record.Title, pattern, "\\") ? 0 : 1)
            .ThenByDescending(pair => pair.Record.UpdatedAt)
            .ThenBy(pair => pair.Record.Id)
            .Take(SearchRules.MaxWindow)
            .Select(pair => new StudyRow(
                pair.Record.Id,
                pair.Record.StudyWorkspaceId,
                pair.Record.Title,
                pair.Record.BodyMarkdown,
                null,
                pair.Record.UpdatedAt,
                pair.Workspace.CareerProfileId,
                pair.Workspace.CompetencyKey))
            .ToListAsync(cancellationToken);
        return (rows.Select(row => BuildStudyItem("study_learning_record", row, metadata, query.Q)).ToList(), count);
    }

    private async Task<(IReadOnlyList<SearchItemView> Items, int Count)> SearchReferencesAsync(
        SearchQuery query,
        ProfileMetadata metadata,
        Guid? profileId,
        CancellationToken cancellationToken)
    {
        var pattern = SearchRules.BuildPattern(query.Q);
        var joined = db.StudyReferenceDocs
            .AsNoTracking()
            .Join(
                db.StudyWorkspaces.AsNoTracking(),
                doc => doc.StudyWorkspaceId,
                workspace => workspace.Id,
                (doc, workspace) => new { Doc = doc, Workspace = workspace });
        var filtered = joined.Where(pair => EF.Functions.ILike(pair.Doc.Title, pattern, "\\")
            || EF.Functions.ILike(pair.Doc.BodyMarkdown, pattern, "\\"));
        if (profileId is not null)
        {
            var targetProfileId = profileId.Value;
            filtered = filtered.Where(pair => pair.Workspace.CareerProfileId == targetProfileId);
        }

        var count = await filtered.CountAsync(cancellationToken);
        if (count == 0)
        {
            return ([], 0);
        }

        var rows = await filtered
            .OrderBy(pair => EF.Functions.ILike(pair.Doc.Title, pattern, "\\") ? 0 : 1)
            .ThenByDescending(pair => pair.Doc.UpdatedAt)
            .ThenBy(pair => pair.Doc.Id)
            .Take(SearchRules.MaxWindow)
            .Select(pair => new StudyRow(
                pair.Doc.Id,
                pair.Doc.StudyWorkspaceId,
                pair.Doc.Title,
                pair.Doc.BodyMarkdown,
                null,
                pair.Doc.UpdatedAt,
                pair.Workspace.CareerProfileId,
                pair.Workspace.CompetencyKey))
            .ToListAsync(cancellationToken);
        return (rows.Select(row => BuildStudyItem("study_reference_doc", row, metadata, query.Q)).ToList(), count);
    }

    private static SearchItemView BuildStudyItem(
        string type,
        StudyRow row,
        ProfileMetadata metadata,
        string q)
    {
        var title = SearchRules.ClipTitle(row.Title);
        var snippet = title;
        if (row.Secondary1 is not null && row.Secondary1.Contains(q, StringComparison.OrdinalIgnoreCase))
        {
            snippet = SearchRules.ClipSnippet(row.Secondary1, q);
        }
        else if (row.Secondary2 is not null && row.Secondary2.Contains(q, StringComparison.OrdinalIgnoreCase))
        {
            snippet = SearchRules.ClipSnippet(row.Secondary2, q);
        }

        var (profileKey, profileDisplayName, competencyKey, competencyDisplayName) =
            ResolveStudyLink(metadata, row.CareerProfileId, row.CompetencyKey);
        var id = row.Id.ToString("D");
        var deepLink = SearchRules.BuildDeepLink(
            type,
            id,
            workspaceId: type == "study_workspace" ? id : row.WorkspaceId.ToString("D"));
        return new SearchItemView(
            id,
            type,
            title,
            snippet,
            profileKey,
            profileDisplayName,
            competencyKey,
            competencyDisplayName,
            null,
            null,
            null,
            deepLink);
    }

    private static (string? ProfileKey, string? ProfileDisplayName, string? CompetencyKey, string? CompetencyDisplayName)
        ResolveStudyLink(ProfileMetadata metadata, Guid? careerProfileId, string? competencyKey)
    {
        if (careerProfileId is null || !metadata.ById.TryGetValue(careerProfileId.Value, out var profile))
        {
            return (null, null, null, null);
        }

        if (string.IsNullOrEmpty(competencyKey))
        {
            return (profile.ProfileKey, profile.DisplayName, null, null);
        }

        return (
            profile.ProfileKey,
            profile.DisplayName,
            competencyKey,
            profile.CompetencyDisplayNames.GetValueOrDefault(competencyKey));
    }

    private async Task<(IReadOnlyList<SearchItemView> Items, int Count)> SearchReportsAsync(
        SearchQuery query,
        ProfileMetadata metadata,
        CancellationToken cancellationToken)
    {
        var latestReports = db.InterviewReports
            .AsNoTracking()
            .Where(report => report.Version == db.InterviewReports
                .Where(other => other.InterviewId == report.InterviewId)
                .Max(other => other.Version))
            .Where(report => report.Status == ReportStatuses.Completed && report.Report != null);
        var interviews = db.Interviews
            .AsNoTracking()
            .Where(interview => interview.Status == InterviewStatuses.Ended);
        if (query.Profile != SearchRules.All)
        {
            var targetKey = query.Profile;
            interviews = interviews.Where(interview => interview.CareerProfileKey == targetKey);
        }

        var rows = await latestReports
            .Join(
                interviews,
                report => report.InterviewId,
                interview => interview.Id,
                (report, interview) => new ReportRow(
                    interview.Id,
                    interview.TargetRoleTitle,
                    interview.CareerProfileKey,
                    interview.EndedAt,
                    report.Report))
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return ([], 0);
        }

        var candidates = new List<SearchCandidate>();
        foreach (var row in rows)
        {
            var parsed = ParseReport(row.Report);
            if (parsed is null)
            {
                continue;
            }

            var published = metadata.ByKey.GetValueOrDefault(row.CareerProfileKey);
            var targetRole = row.TargetRoleTitle.Trim();
            var titleSource = targetRole.Length > 0
                ? targetRole
                : published?.DisplayName ?? row.CareerProfileKey;
            var titleMatch = titleSource.Contains(query.Q, StringComparison.OrdinalIgnoreCase);
            string? matchedSecondary = null;
            foreach (var field in parsed.Fields)
            {
                if (field.Contains(query.Q, StringComparison.OrdinalIgnoreCase))
                {
                    matchedSecondary = field;
                    break;
                }
            }

            if (!titleMatch && matchedSecondary is null)
            {
                continue;
            }

            var title = SearchRules.ClipTitle(titleSource);
            var snippet = matchedSecondary is not null
                ? SearchRules.ClipSnippet(matchedSecondary, query.Q)
                : title;
            var id = row.InterviewId.ToString("D");
            var view = new SearchItemView(
                id,
                "interview_report",
                title,
                snippet,
                row.CareerProfileKey,
                published?.DisplayName ?? row.CareerProfileKey,
                null,
                null,
                null,
                null,
                null,
                SearchRules.BuildDeepLink("interview_report", id));
            candidates.Add(new SearchCandidate(view, titleMatch ? 0 : 1, EndedAt: row.EndedAt));
        }

        if (candidates.Count == 0)
        {
            return ([], 0);
        }

        var items = SearchRules.SortCandidates("interview_report", candidates)
            .Select(candidate => candidate.Item)
            .ToList();
        return (items, items.Count);
    }

    private static ParsedReport? ParseReport(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var fields = new List<string>();
            AppendStringArray(root, "strengths", fields);
            AppendStringArray(root, "weaknesses", fields);
            AppendString(root, "recommendedPractice", fields);
            if (root.TryGetProperty("dimensions", out var dimensions)
                && dimensions.ValueKind == JsonValueKind.Array)
            {
                foreach (var dimension in dimensions.EnumerateArray())
                {
                    if (dimension.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    AppendString(dimension, "displayName", fields);
                    AppendString(dimension, "evidence", fields);
                }
            }

            if (root.TryGetProperty("recommendations", out var recommendations)
                && recommendations.ValueKind == JsonValueKind.Array)
            {
                foreach (var recommendation in recommendations.EnumerateArray())
                {
                    if (recommendation.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    AppendString(recommendation, "title", fields);
                    AppendString(recommendation, "activity", fields);
                    AppendString(recommendation, "rationale", fields);
                }
            }

            return new ParsedReport(fields);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void AppendStringArray(JsonElement root, string propertyName, List<string> fields)
    {
        if (!root.TryGetProperty(propertyName, out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var element in array.EnumerateArray())
        {
            if (element.ValueKind == JsonValueKind.String && element.GetString() is { } value)
            {
                fields.Add(value);
            }
        }
    }

    private static void AppendString(JsonElement root, string propertyName, List<string> fields)
    {
        if (root.TryGetProperty(propertyName, out var element)
            && element.ValueKind == JsonValueKind.String
            && element.GetString() is { } value)
        {
            fields.Add(value);
        }
    }

    private async Task<ProfileMetadata> LoadMetadataAsync(CancellationToken cancellationToken)
    {
        var versions = await db.CareerProfileVersions
            .AsNoTracking()
            .Where(version => version.CareerProfile.LifecycleStatus == "active"
                && version.CareerProfile.CurrentVersionNumber == version.VersionNumber
                && version.Status == "published")
            .Select(version => new
            {
                version.CareerProfileId,
                VersionId = version.Id,
                version.CareerProfile.ProfileKey,
                version.DisplayName,
                version.VersionNumber,
            })
            .ToListAsync(cancellationToken);

        var versionIds = versions.Select(version => version.VersionId).ToList();
        var competencies = await db.ProfileCompetencies
            .AsNoTracking()
            .Where(row => versionIds.Contains(row.CareerProfileVersionId))
            .OrderBy(row => row.CareerProfileVersionId)
            .ThenBy(row => row.SortOrder)
            .Select(row => new
            {
                row.CareerProfileVersionId,
                CompetencyKey = row.Competency.CompetencyKey,
                row.Competency.DisplayName,
                row.Competency.Description,
            })
            .ToListAsync(cancellationToken);

        var byVersion = competencies
            .GroupBy(row => row.CareerProfileVersionId)
            .ToDictionary(group => group.Key, group => group.ToList());
        var profiles = versions
            .OrderBy(version => version.ProfileKey, StringComparer.Ordinal)
            .Select(version =>
            {
                var rows = byVersion.GetValueOrDefault(version.VersionId) ?? [];
                var items = rows
                    .Select((row, index) => new CompetencyMetadata(
                        row.CompetencyKey,
                        row.DisplayName,
                        row.Description,
                        index))
                    .ToList();
                return new ProfileContext(
                    version.CareerProfileId,
                    version.VersionId,
                    version.ProfileKey,
                    version.DisplayName,
                    version.VersionNumber,
                    items,
                    items.ToDictionary(item => item.Key, item => item.DisplayName, StringComparer.Ordinal));
            })
            .ToList();

        return new ProfileMetadata(
            profiles,
            profiles.ToDictionary(profile => profile.ProfileKey, StringComparer.Ordinal),
            profiles.ToDictionary(profile => profile.ProfileId),
            new HashSet<string>(profiles.Select(profile => profile.ProfileKey), StringComparer.Ordinal));
    }

    private static DocumentOutcome<SearchView> Invalid(Dictionary<string, string[]> errors) =>
        new DocumentOutcome<SearchView>.Invalid(errors);

    private sealed record StudyRow(
        Guid Id,
        Guid WorkspaceId,
        string Title,
        string? Secondary1,
        string? Secondary2,
        DateTimeOffset UpdatedAt,
        Guid? CareerProfileId,
        string? CompetencyKey);

    private sealed record ReportRow(
        Guid InterviewId,
        string TargetRoleTitle,
        string CareerProfileKey,
        DateTimeOffset? EndedAt,
        string? Report);

    private sealed record ParsedReport(IReadOnlyList<string> Fields);

    private sealed record CompetencyMetadata(string Key, string DisplayName, string Description, int Order);

    private sealed record ProfileContext(
        Guid ProfileId,
        Guid VersionId,
        string ProfileKey,
        string DisplayName,
        int VersionNumber,
        IReadOnlyList<CompetencyMetadata> Competencies,
        IReadOnlyDictionary<string, string> CompetencyDisplayNames);

    private sealed record ProfileMetadata(
        IReadOnlyList<ProfileContext> Profiles,
        IReadOnlyDictionary<string, ProfileContext> ByKey,
        IReadOnlyDictionary<Guid, ProfileContext> ById,
        IReadOnlySet<string> PublishedProfileKeys);
}
