namespace InterviewCoach.GradingCheck;

// Not top-level statements: the unit tests already see the Api's global Program.
internal static class GradingCheckProgram
{
    private static async Task<int> Main(string[] args)
    {
        string repoRoot;
        try
        {
            repoRoot = CheckSets.FindRepoRoot(Directory.GetCurrentDirectory());
        }
        catch (CheckFileException error)
        {
            Console.WriteLine(error.Message);
            return 2;
        }

        return await Cli.RunAsync(
            args, Environment.GetEnvironmentVariable, repoRoot, GradingCheckProviders.Create, Console.Out,
            CancellationToken.None);
    }
}
