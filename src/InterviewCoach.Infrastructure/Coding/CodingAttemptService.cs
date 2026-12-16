using System.Text.Json;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Documents;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Coding;

public sealed class CodingAttemptService(
    AppDbContext db,
    ICodeExecutionRunner runner,
    TimeProvider clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<DocumentOutcome<CodingAttemptView>> SubmitAsync(
        CodingAttemptInput input,
        CancellationToken ct)
    {
        var challengeKey = input.ChallengeKey?.Trim();
        if (string.IsNullOrEmpty(challengeKey))
        {
            return Invalid<CodingAttemptView>("challengeKey", "Choose a coding challenge.");
        }

        var entry = CodingChallengeCatalog.Find(challengeKey);
        if (entry is null)
        {
            return Failed<CodingAttemptView>(CodingAttemptErrors.ChallengeNotFound);
        }

        var code = input.Code?.Trim() ?? string.Empty;
        if (code.Length == 0 || code.Length > 20_000)
        {
            return Invalid<CodingAttemptView>("code", "Write between 1 and 20,000 characters.");
        }

        CodeExecutionResult result;
        try
        {
            result = await runner.RunAsync(
                new CodeExecutionRequest(entry.Challenge.Key, code),
                ct);
        }
        catch (CodeRunnerUnavailableException)
        {
            return Failed<CodingAttemptView>(CodingAttemptErrors.RunnerUnavailable);
        }

        var status = CodingStatus.ToWire(result.Status);
        var storedResult = JsonSerializer.Serialize(
            new
            {
                status,
                passedTests = result.PassedTests,
                totalTests = result.TotalTests,
                tests = result.Tests,
                compileError = result.CompileError,
                runtimeError = result.RuntimeError,
                timedOut = result.TimedOut,
            },
            JsonOptions);
        var now = clock.GetUtcNow();
        var attempt = new CodingAttempt
        {
            Id = Guid.NewGuid(),
            ChallengeKey = entry.Challenge.Key,
            Language = entry.Challenge.Language,
            CareerProfileKey = entry.Challenge.CareerProfileKey,
            Code = code,
            Status = status,
            PassedTests = result.PassedTests,
            TotalTests = result.TotalTests,
            Result = storedResult,
            CreatedAt = now,
        };
        db.CodingAttempts.Add(attempt);
        await db.SaveChangesAsync(ct);

        return Ok(await ViewAsync(attempt, ct));
    }

    public async Task<DocumentOutcome<CodingAttemptView>> ReadAsync(Guid id, CancellationToken ct)
    {
        var attempt = await db.CodingAttempts
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == id, ct);
        return attempt is null
            ? Failed<CodingAttemptView>(CodingAttemptErrors.NotFound)
            : Ok(await ViewAsync(attempt, ct));
    }

    private async Task<CodingAttemptView> ViewAsync(CodingAttempt attempt, CancellationToken ct)
    {
        var previous = await db.CodingAttempts
            .AsNoTracking()
            .Where(row => row.CareerProfileKey == attempt.CareerProfileKey
                && row.ChallengeKey == attempt.ChallengeKey
                && row.Id != attempt.Id)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Select(row => new CodingAttemptPreviousView(
                row.Id,
                row.Status,
                row.PassedTests,
                row.TotalTests,
                row.CreatedAt))
            .FirstOrDefaultAsync(ct);
        var title = CodingChallengeCatalog.Find(attempt.ChallengeKey)?.Challenge.Title ?? attempt.ChallengeKey;
        var result = JsonSerializer.Deserialize<StoredResult>(attempt.Result, JsonOptions);
        return new CodingAttemptView(
            attempt.Id,
            attempt.ChallengeKey,
            title,
            attempt.Language,
            attempt.CareerProfileKey,
            attempt.Status,
            attempt.PassedTests,
            attempt.TotalTests,
            result?.Tests ?? [],
            result?.CompileError,
            result?.RuntimeError,
            result?.TimedOut ?? false,
            attempt.CreatedAt,
            previous);
    }

    private static DocumentOutcome<T> Ok<T>(T value) => new DocumentOutcome<T>.Ok(value);

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);

    private static DocumentOutcome<T> Invalid<T>(string field, string message) =>
        new DocumentOutcome<T>.Invalid(new Dictionary<string, string[]> { [field] = [message] });

    private sealed record StoredResult(
        string? Status,
        int PassedTests,
        int TotalTests,
        IReadOnlyList<CodeTestResult>? Tests,
        string? CompileError,
        string? RuntimeError,
        bool TimedOut);
}
