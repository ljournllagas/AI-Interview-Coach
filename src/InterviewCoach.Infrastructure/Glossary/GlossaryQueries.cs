using InterviewCoach.Application.Glossary;
using InterviewCoach.Application.PrepBank;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.PrepBank;
using InterviewCoach.Infrastructure.Progress;

namespace InterviewCoach.Infrastructure.Glossary;

public sealed class GlossaryQueries(AppDbContext db, CareerProfileQueries profiles)
{
    public async Task<IReadOnlyList<GlossaryEntryView>> ListAsync(CancellationToken cancellationToken)
    {
        var resolvedProfiles = new Dictionary<string, ResolvedProfile>(StringComparer.Ordinal);
        foreach (var summary in await profiles.ListAsync(cancellationToken))
        {
            var context = await ProgressProfileContext.LoadAsync(db, summary.Key, cancellationToken);
            var competencies = await profiles.GetCompetenciesAsync(summary.Key, null, cancellationToken);
            if (context is null || competencies is null || context.VersionNumber != competencies.Version)
            {
                continue;
            }

            resolvedProfiles[summary.Key] = new ResolvedProfile(
                summary.DisplayName,
                context.VersionNumber,
                competencies.Competencies.ToDictionary(
                    competency => competency.Key,
                    competency => competency.DisplayName,
                    StringComparer.Ordinal));
        }

        var banks = new Dictionary<string, PrepBankView?>(StringComparer.Ordinal);
        return GlossaryCatalog.All
            .OrderBy(entry => entry.Term, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Id, StringComparer.Ordinal)
            .Select(entry => MapEntry(entry, resolvedProfiles, banks))
            .ToList();
    }

    private static GlossaryEntryView MapEntry(
        GlossarySeedEntry entry,
        IReadOnlyDictionary<string, ResolvedProfile> resolvedProfiles,
        Dictionary<string, PrepBankView?> banks)
    {
        var relatedCompetencies = new List<GlossaryRelatedCompetencyView>();
        foreach (var related in entry.RelatedCompetencies)
        {
            if (!resolvedProfiles.TryGetValue(related.ProfileKey, out var profile)
                || !profile.Competencies.TryGetValue(related.CompetencyKey, out var competencyDisplayName))
            {
                continue;
            }

            relatedCompetencies.Add(new GlossaryRelatedCompetencyView(
                related.ProfileKey,
                profile.DisplayName,
                related.CompetencyKey,
                competencyDisplayName,
                $"/career-profiles/{Uri.EscapeDataString(related.ProfileKey)}/competencies/{Uri.EscapeDataString(related.CompetencyKey)}"));
        }

        var relatedQuestions = new List<GlossaryRelatedQuestionView>();
        foreach (var sourceQuestionId in entry.SourceQuestionIds)
        {
            foreach (var relatedProfileKey in entry.RelatedCompetencies.Select(item => item.ProfileKey).Distinct(StringComparer.Ordinal))
            {
                if (!resolvedProfiles.TryGetValue(relatedProfileKey, out var profile))
                {
                    continue;
                }

                if (!banks.TryGetValue(relatedProfileKey, out var bank))
                {
                    bank = PrepBankCatalog.Get(relatedProfileKey);
                    banks[relatedProfileKey] = bank;
                }

                if (bank is null || bank.ProfileVersion != profile.Version)
                {
                    continue;
                }

                var item = bank.Items.FirstOrDefault(candidate => string.Equals(candidate.Id, sourceQuestionId, StringComparison.Ordinal));
                if (item is null || !profile.Competencies.TryGetValue(item.CompetencyKey, out var competencyDisplayName))
                {
                    continue;
                }

                relatedQuestions.Add(new GlossaryRelatedQuestionView(
                    item.Id,
                    item.Question,
                    item.Level,
                    relatedProfileKey,
                    profile.DisplayName,
                    item.CompetencyKey,
                    competencyDisplayName,
                    $"/drills?profile={Uri.EscapeDataString(relatedProfileKey)}&competency={Uri.EscapeDataString(item.CompetencyKey)}&question={Uri.EscapeDataString(item.Id)}#prep-bank"));
                break;
            }
        }

        return new GlossaryEntryView(
            entry.Id,
            entry.Term,
            entry.Aliases.ToList(),
            entry.Definition,
            entry.Example,
            entry.RelatedTermIds.ToList(),
            relatedCompetencies,
            relatedQuestions);
    }

    private sealed record ResolvedProfile(
        string DisplayName,
        int Version,
        IReadOnlyDictionary<string, string> Competencies);
}
