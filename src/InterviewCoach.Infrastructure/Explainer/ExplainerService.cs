using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Explainer;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.Study;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.PrepBank;
using InterviewCoach.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Explainer;

public sealed class ExplainerService(
    AppDbContext db,
    IGenerativeAIProvider ai,
    SettingsService settings,
    PrepBankQueries prepBanks)
{
    public async Task<DocumentOutcome<ExplainerView>> ExplainLessonAsync(
        Guid lessonId,
        ExplainerRequestInput? input,
        CancellationToken ct)
    {
        var lesson = await db.StudyLessons.AsNoTracking().FirstOrDefaultAsync(row => row.Id == lessonId, ct);
        if (lesson is null)
        {
            return Failed<ExplainerView>(StudyErrors.LessonNotFound);
        }

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (!ExplainerRules.TryNormalizeMode(input?.Mode, out var mode))
        {
            errors["mode"] = ["Choose an explanation type."];
        }

        ExplainerSection? section = null;
        if (input?.SectionIndex is int sectionIndex)
        {
            var sections = ExplainerRules.SplitLessonSections(lesson.BodyMarkdown);
            if (sectionIndex < 0 || sectionIndex >= sections.Count)
            {
                errors["sectionIndex"] = ["Choose a lesson section."];
            }
            else
            {
                section = sections[sectionIndex];
            }
        }

        if (errors.Count > 0)
        {
            return new DocumentOutcome<ExplainerView>.Invalid(errors);
        }

        if (await settings.GetStateAsync(ct) != AiConsentState.Current)
        {
            return Failed<ExplainerView>(InterviewErrors.ConsentRequired);
        }

        var citation = ExplainerRules.CreateCitation(
            ExplainerSources.Lesson,
            $"lesson:{lesson.Id:D}",
            $"Lesson {lesson.LessonNumber}: {lesson.Title}");
        ExplainerPromptInput promptInput = section is null
            ? new(
                ExplainerSources.Lesson,
                mode,
                lesson.Title,
                lesson.OneWin,
                null,
                null,
                lesson.BodyMarkdown,
                null,
                null,
                null,
                [citation])
            : new(
                ExplainerSources.Lesson,
                mode,
                lesson.Title,
                null,
                section.Label,
                section.Text,
                null,
                null,
                null,
                null,
                [citation]);

        return await GenerateAsync(
            ExplainerPrompts.LessonOperationId(lesson.Id, mode),
            promptInput,
            citation,
            ct);
    }

    public async Task<DocumentOutcome<ExplainerView>> ExplainReferenceAsync(
        Guid referenceId,
        ExplainerRequestInput? input,
        CancellationToken ct)
    {
        var document = await db.StudyReferenceDocs.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == referenceId, ct);
        if (document is null)
        {
            return Failed<ExplainerView>(StudyErrors.ReferenceDocNotFound);
        }

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (!ExplainerRules.TryNormalizeMode(input?.Mode, out var mode))
        {
            errors["mode"] = ["Choose an explanation type."];
        }

        if (input?.SectionIndex is not null)
        {
            errors["sectionIndex"] = ["Choose a lesson section."];
        }

        if (errors.Count > 0)
        {
            return new DocumentOutcome<ExplainerView>.Invalid(errors);
        }

        if (await settings.GetStateAsync(ct) != AiConsentState.Current)
        {
            return Failed<ExplainerView>(InterviewErrors.ConsentRequired);
        }

        var citation = ExplainerRules.CreateCitation(
            ExplainerSources.Reference,
            $"reference:{document.Id:D}",
            $"Reference: {document.Title}");
        var promptInput = new ExplainerPromptInput(
            ExplainerSources.Reference,
            mode,
            document.Title,
            null,
            null,
            null,
            document.BodyMarkdown,
            null,
            null,
            null,
            [citation]);

        return await GenerateAsync(
            ExplainerPrompts.ReferenceOperationId(document.Id, mode),
            promptInput,
            citation,
            ct);
    }

    public async Task<DocumentOutcome<ExplainerView>> ExplainPrepBankAsync(
        string profileKey,
        string questionId,
        ExplainerRequestInput? input,
        CancellationToken ct)
    {
        var bank = await prepBanks.GetAsync(profileKey, ct);
        if (bank is null)
        {
            return Failed<ExplainerView>(ExplainerErrors.CareerProfileNotFound);
        }

        var item = bank.Items.FirstOrDefault(
            candidate => string.Equals(candidate.Id, questionId, StringComparison.Ordinal));
        if (item is null)
        {
            return Invalid<ExplainerView>("questionId", "Choose an interview prep question.");
        }

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (!ExplainerRules.TryNormalizeMode(input?.Mode, out var mode))
        {
            errors["mode"] = ["Choose an explanation type."];
        }

        if (input?.SectionIndex is not null)
        {
            errors["sectionIndex"] = ["Choose a lesson section."];
        }

        if (errors.Count > 0)
        {
            return new DocumentOutcome<ExplainerView>.Invalid(errors);
        }

        if (await settings.GetStateAsync(ct) != AiConsentState.Current)
        {
            return Failed<ExplainerView>(InterviewErrors.ConsentRequired);
        }

        var citation = ExplainerRules.CreateCitation(
            ExplainerSources.PrepBank,
            $"prep_bank:{bank.ProfileKey}:{item.Id}",
            $"Prep Bank: {item.Question}");
        var promptInput = new ExplainerPromptInput(
            ExplainerSources.PrepBank,
            mode,
            string.Empty,
            null,
            null,
            null,
            null,
            item.Question,
            item.ModelAnswer,
            item.RubricSignal,
            [citation]);

        return await GenerateAsync(
            ExplainerPrompts.PrepBankOperationId(bank.ProfileKey, item.Id, mode),
            promptInput,
            citation,
            ct);
    }

    private async Task<DocumentOutcome<ExplainerView>> GenerateAsync(
        string operationId,
        ExplainerPromptInput promptInput,
        ExplainerCitation citation,
        CancellationToken ct)
    {
        try
        {
            var result = await ai.GenerateStructuredAsync<ExplainerModel>(
                new StructuredRequest(
                    operationId,
                    TaskAliases.TextEconomy,
                    ExplainerPrompts.SystemInstruction,
                    ExplainerPrompts.UserContent(promptInput),
                    ExplainerPrompts.SchemaJson,
                    InterviewId: null),
                ct);
            var normalized = ExplainerValidation.Normalize(result.Value, [citation]);
            if (normalized is null)
            {
                return Failed<ExplainerView>(StudyErrors.AiOutputInvalid);
            }

            return Ok(new ExplainerView(promptInput.Mode, normalized.Explanation, normalized.Citations));
        }
        catch (AiException error)
        {
            return new DocumentOutcome<ExplainerView>.AiFailed(error);
        }
    }

    private static DocumentOutcome<T> Ok<T>(T value) => new DocumentOutcome<T>.Ok(value);

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);

    private static DocumentOutcome<T> Invalid<T>(string field, string message) =>
        new DocumentOutcome<T>.Invalid(new Dictionary<string, string[]> { [field] = [message] });
}
