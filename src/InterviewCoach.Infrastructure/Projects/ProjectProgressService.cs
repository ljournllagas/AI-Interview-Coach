using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Drills;
using InterviewCoach.Application.Projects;
using InterviewCoach.Domain.Projects;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace InterviewCoach.Infrastructure.Projects;

public sealed class ProjectProgressService(AppDbContext db, TimeProvider clock, IConfiguration configuration)
{
    private const int MaxAttempts = 5;

    public IReadOnlyList<ProjectSummary> ListOffered() =>
        ProjectCatalog.All
            .Where(IsOffered)
            .Select(project => new ProjectSummary(project.ProfileKey, project.ProjectKey))
            .ToList();

    public async Task<DocumentOutcome<ProjectProgressView>> GetAsync(string profileKey, CancellationToken ct)
    {
        var project = ProjectCatalog.ForProfile(profileKey);
        if (project is null || !IsOffered(project))
        {
            return NotFound<ProjectProgressView>();
        }

        var rows = await db.ProjectProgressItems.AsNoTracking()
            .Where(item => item.ProjectKey == project.ProjectKey)
            .ToListAsync(ct);

        // Rows of an item that the content no longer has stay in the table and are not returned.
        var ticked = rows.Where(row => row.Kind == ProjectProgressItem.Check)
            .Select(row => row.ItemId)
            .ToHashSet(StringComparer.Ordinal);
        var doneIds = CheckIds(project).Where(ticked.Contains).ToList();
        var questionIds = project.Questions.Select(question => question.Id).ToHashSet(StringComparer.Ordinal);
        var answers = rows
            .Where(row => row.Kind == ProjectProgressItem.Answer && questionIds.Contains(row.ItemId))
            .ToDictionary(row => row.ItemId, row => row.AnswerText ?? string.Empty);
        return new DocumentOutcome<ProjectProgressView>.Ok(new ProjectProgressView(project, doneIds, answers));
    }

    public async Task<DocumentOutcome<ProjectCheckView>> SetCheckAsync(
        string projectKey,
        string itemId,
        ProjectCheckInput? input,
        CancellationToken ct)
    {
        var project = ProjectCatalog.Find(projectKey);
        if (project is null || !IsOffered(project))
        {
            return NotFound<ProjectCheckView>();
        }

        if (!CheckIds(project).Contains(itemId, StringComparer.Ordinal))
        {
            return Invalid<ProjectCheckView>("itemId", "Choose a check of this project.");
        }

        if (input?.Done is not { } done)
        {
            return Invalid<ProjectCheckView>("done", "Send true or false.");
        }

        if (done)
        {
            await SaveAsync(projectKey, itemId, ProjectProgressItem.Check, null, ct);
        }
        else
        {
            await RemoveAsync(projectKey, itemId, ct);
        }

        return new DocumentOutcome<ProjectCheckView>.Ok(new ProjectCheckView(itemId, done));
    }

    public async Task<DocumentOutcome<ProjectAnswerView>> SetAnswerAsync(
        string projectKey,
        string itemId,
        ProjectAnswerInput? input,
        CancellationToken ct)
    {
        var project = ProjectCatalog.Find(projectKey);
        if (project is null || !IsOffered(project))
        {
            return NotFound<ProjectAnswerView>();
        }

        if (!project.Questions.Any(question => question.Id == itemId))
        {
            return Invalid<ProjectAnswerView>("itemId", "Choose a question of this project.");
        }

        if (input?.Answer is not { } raw)
        {
            return Invalid<ProjectAnswerView>("answer", "Send your notes as text.");
        }

        if (!InterviewDrillDraftRules.TryNormalizeAnswerDraft(raw, out var answer))
        {
            return Invalid<ProjectAnswerView>(
                "answer",
                $"Keep your notes to {InterviewDrillDraftRules.MaxAnswerDraftLength} characters or fewer.");
        }

        // PostgreSQL text cannot hold the NUL character.
        if (answer?.Contains('\0') == true)
        {
            return Invalid<ProjectAnswerView>("answer", "Remove the unsupported character from your notes.");
        }

        if (answer is null)
        {
            await RemoveAsync(projectKey, itemId, ct);
        }
        else
        {
            await SaveAsync(projectKey, itemId, ProjectProgressItem.Answer, answer, ct);
        }

        return new DocumentOutcome<ProjectAnswerView>.Ok(new ProjectAnswerView(itemId, answer));
    }

    private bool IsOffered(ProjectContent project) =>
        IsOn("Features:GuidedProject")
        && (project.ReviewStatus == "reviewed" || IsOn("Features:DraftProjects"));

    private bool IsOn(string key) => bool.TryParse(configuration[key], out var on) && on;

    private async Task SaveAsync(string projectKey, string itemId, string kind, string? answer, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            var row = await db.ProjectProgressItems.FirstOrDefaultAsync(
                item => item.ProjectKey == projectKey && item.ItemId == itemId, ct);
            var now = clock.GetUtcNow();
            if (row is null)
            {
                db.ProjectProgressItems.Add(new ProjectProgressItem
                {
                    Id = Guid.NewGuid(),
                    ProjectKey = projectKey,
                    ItemId = itemId,
                    Kind = kind,
                    AnswerText = answer,
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }
            else if (kind == ProjectProgressItem.Check)
            {
                return;
            }
            else
            {
                row.AnswerText = answer;
                row.UpdatedAt = now;
            }

            try
            {
                await db.SaveChangesAsync(ct);
                return;
            }
            catch (DbUpdateException exception) when (attempt < MaxAttempts && LostARace(exception))
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    private Task RemoveAsync(string projectKey, string itemId, CancellationToken ct) =>
        db.ProjectProgressItems
            .Where(item => item.ProjectKey == projectKey && item.ItemId == itemId)
            .ExecuteDeleteAsync(ct);

    // Another request inserted the same row first, or removed the row that this one updates.
    private static bool LostARace(DbUpdateException exception) =>
        exception is DbUpdateConcurrencyException
        || exception.InnerException is PostgresException { SqlState: "23505" };

    private static IEnumerable<string> CheckIds(ProjectContent project) =>
        project.Steps.SelectMany(step => step.Checks).Select(check => check.Id);

    private static DocumentOutcome<T> NotFound<T>() =>
        new DocumentOutcome<T>.Failed(
            ProjectErrors.NotFound.Status, ProjectErrors.NotFound.Code, ProjectErrors.NotFound.Detail);

    private static DocumentOutcome<T> Invalid<T>(string field, string message) =>
        new DocumentOutcome<T>.Invalid(new Dictionary<string, string[]> { [field] = [message] });
}
