using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Search;
using InterviewCoach.Infrastructure.Drills;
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
        AddStaticCandidates(candidates, query, metadata);
        return new DocumentOutcome<SearchView>.Ok(SearchRules.BuildView(candidates, query.Limit, query.Offset));
    }

    private static void AddStaticCandidates(
        Dictionary<string, IReadOnlyList<SearchItemView>> candidates,
        SearchQuery query,
        ProfileMetadata metadata)
    {
        if (SearchRules.IncludesType("prep_question", query.Type, query.Level))
        {
            candidates["prep_question"] = Finalize(
                "prep_question",
                query.Profile,
                PrepCandidates(query, metadata));
        }

        if (SearchRules.IncludesType("drill", query.Type, query.Level))
        {
            candidates["drill"] = Finalize("drill", query.Profile, DrillCandidates(query, metadata));
        }

        if (SearchRules.IncludesType("coding_challenge", query.Type, query.Level))
        {
            candidates["coding_challenge"] = Finalize(
                "coding_challenge",
                query.Profile,
                CodingCandidates(query, metadata));
        }

        if (SearchRules.IncludesType("competency", query.Type, query.Level))
        {
            candidates["competency"] = Finalize(
                "competency",
                query.Profile,
                CompetencyCandidates(query, metadata));
        }
    }

    private static IReadOnlyList<SearchItemView> Finalize(
        string type,
        string profile,
        IEnumerable<SearchCandidate> candidates) =>
        SearchRules.SortCandidates(type, candidates.Where(candidate => SearchRules.MatchesProfile(candidate.Item.ProfileKey, profile)))
            .Select(candidate => candidate.Item)
            .ToList();

    private static IEnumerable<SearchCandidate> PrepCandidates(SearchQuery query, ProfileMetadata metadata)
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

                if (!item.Question.Contains(query.Q, StringComparison.OrdinalIgnoreCase))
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

    private static IEnumerable<SearchCandidate> DrillCandidates(SearchQuery query, ProfileMetadata metadata)
    {
        foreach (var entry in InterviewDrillCatalog.Entries)
        {
            if (!entry.Title.Contains(query.Q, StringComparison.OrdinalIgnoreCase))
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

    private static IEnumerable<SearchCandidate> CodingCandidates(SearchQuery query, ProfileMetadata metadata)
    {
        foreach (var challenge in CodingChallengeCatalog.Challenges)
        {
            var titleMatch = challenge.Title.Contains(query.Q, StringComparison.OrdinalIgnoreCase);
            var descriptionMatch = challenge.Description.Contains(query.Q, StringComparison.OrdinalIgnoreCase);
            if (!titleMatch && !descriptionMatch)
            {
                continue;
            }

            var published = metadata.ByKey.GetValueOrDefault(challenge.CareerProfileKey);
            var title = SearchRules.ClipTitle(challenge.Title);
            var snippet = descriptionMatch ? SearchRules.ClipSnippet(challenge.Description, query.Q) : title;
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

    private static IEnumerable<SearchCandidate> CompetencyCandidates(SearchQuery query, ProfileMetadata metadata)
    {
        foreach (var profile in metadata.Profiles)
        {
            foreach (var competency in profile.Competencies)
            {
                var titleMatch = competency.DisplayName.Contains(query.Q, StringComparison.OrdinalIgnoreCase);
                var descriptionMatch = competency.Description.Contains(query.Q, StringComparison.OrdinalIgnoreCase);
                if (!titleMatch && !descriptionMatch)
                {
                    continue;
                }

                var title = SearchRules.ClipTitle(competency.DisplayName);
                var snippet = descriptionMatch
                    ? SearchRules.ClipSnippet(competency.Description, query.Q)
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
