using InterviewCoach.Application.PrepBank;
using InterviewCoach.Infrastructure.CareerProfiles;

namespace InterviewCoach.Infrastructure.PrepBank;

public sealed class PrepBankQueries(CareerProfileQueries profiles)
{
    public async Task<PrepBankView?> GetAsync(string profileKey, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(profileKey))
        {
            return null;
        }

        var bank = PrepBankCatalog.Get(profileKey);
        if (bank is null)
        {
            return null;
        }

        var competencies = await profiles.GetCompetenciesAsync(profileKey, null, cancellationToken);
        if (competencies is null || competencies.Version != bank.ProfileVersion)
        {
            return null;
        }

        var displayNames = competencies.Competencies.ToDictionary(
            competency => competency.Key,
            competency => competency.DisplayName,
            StringComparer.Ordinal);
        return bank with
        {
            Items = bank.Items
                .Select(item => item with
                {
                    CompetencyDisplayName = displayNames.GetValueOrDefault(item.CompetencyKey, item.CompetencyKey),
                })
                .ToList(),
        };
    }
}
