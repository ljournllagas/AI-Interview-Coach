using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.Api.CareerProfiles;

public static class PublishCareerProfilesCommand
{
    public static async Task<int> RunAsync(string[] args, IConfiguration configuration, TextWriter stdout, TextWriter stderr)
    {
        string? contentDirectory = null;
        for (var index = 0; index < args.Length; index++)
        {
            if (args[index] == "--content" && index + 1 < args.Length)
            {
                contentDirectory = args[++index];
            }
            else
            {
                await stderr.WriteLineAsync(Usage);
                return 2;
            }
        }

        if (contentDirectory is null)
        {
            await stderr.WriteLineAsync(Usage);
            return 2;
        }

        var connectionString = configuration.GetConnectionString("Postgres");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            await stderr.WriteLineAsync("ConnectionStrings__Postgres is not set.");
            return 2;
        }

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

        await using var db = new AppDbContext(
            options,
            new InterviewCoach.Infrastructure.Persistence.SystemCurrentUser(null));
        var result = await new CareerProfilePublisher(db, TimeProvider.System).PublishAsync(contentDirectory, CancellationToken.None);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                await stderr.WriteLineAsync(error);
            }

            return 1;
        }

        if (result.Published.Count == 0)
        {
            await stdout.WriteLineAsync("Career Profiles already up to date.");
        }
        else
        {
            foreach (var published in result.Published)
            {
                await stdout.WriteLineAsync(published);
            }
        }

        return 0;
    }

    private const string Usage = "Usage: publish-career-profiles --content <dir>";
}
