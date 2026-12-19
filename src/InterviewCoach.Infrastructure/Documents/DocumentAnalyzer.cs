using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Documents.Analysis;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.Infrastructure.Documents;

public sealed record AnalysisKey(string TextHash, string ParserVersion, string PromptVersion, string ModelId);

public sealed record AnalysisRun(AnalysisKey Key, string? AnalysisJson, bool Edited, AiException? Error)
{
    public bool Succeeded => Error is null;

    public string FailureStatus =>
        Error is AiConsentRequiredException ? AnalysisStatuses.ConsentRequired : AnalysisStatuses.Failed;
}

public sealed class DocumentAnalyzer(
    AppDbContext db,
    IGenerativeAIProvider ai,
    GeminiOptions gemini,
    TimeProvider time,
    ILogger<DocumentAnalyzer> logger)
{
    public async Task<IReadOnlyList<CatalogueSkill>> ActiveCatalogueAsync(CancellationToken ct) =>
        await db.SkillCatalog
            .AsNoTracking()
            .Where(skill => skill.Status == "active")
            .OrderBy(skill => skill.DisplayName)
            .Select(skill => new CatalogueSkill(skill.SkillKey, skill.DisplayName))
            .ToListAsync(ct);

    public async Task<AnalysisRun> RunAsync(
        string kind,
        string text,
        string parserVersion,
        bool useCache,
        CancellationToken ct)
    {
        var key = Key(kind, text, parserVersion);
        var catalogue = await ActiveCatalogueAsync(ct);
        var catalogueKeys = catalogue.Select(skill => skill.Key).ToHashSet(StringComparer.Ordinal);

        if (useCache)
        {
            var cached = await db.DocumentAnalysisCache
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    entry => entry.Kind == kind
                        && entry.TextHash == key.TextHash
                        && entry.ParserVersion == key.ParserVersion
                        && entry.PromptVersion == key.PromptVersion
                        && entry.ModelId == key.ModelId,
                    ct);

            if (cached is not null)
            {
                return new AnalysisRun(
                    key,
                    AnalysisNormalizer.NormalizeJson(kind, cached.Analysis, catalogueKeys),
                    cached.Edited,
                    null);
            }
        }

        var request = new StructuredRequest(
            $"document-analysis:{kind}:{key.TextHash}",
            TaskAliases.TextEconomy,
            DocumentPrompts.SystemInstruction(kind),
            DocumentPrompts.UserContent(text, catalogue),
            AnalysisSchemas.GeminiSchema(kind),
            InterviewId: null);

        try
        {
            string analysisJson;
            if (kind == DocumentKinds.JobDescription)
            {
                var result = await ai.GenerateStructuredAsync<JobDescriptionAnalysis>(request, ct);
                analysisJson = JsonSerializer.Serialize(
                    AnalysisNormalizer.Normalize(result.Value, catalogueKeys),
                    JsonSerializerOptions.Web);
            }
            else if (kind == DocumentKinds.Resume)
            {
                var result = await ai.GenerateStructuredAsync<ResumeAnalysis>(request, ct);
                analysisJson = JsonSerializer.Serialize(
                    AnalysisNormalizer.Normalize(result.Value, catalogueKeys),
                    JsonSerializerOptions.Web);
            }
            else
            {
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown document kind.");
            }

            await UpsertCacheAsync(kind, key, analysisJson, edited: false, ct);

            return new AnalysisRun(key, analysisJson, false, null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (AiException error)
        {
            return new AnalysisRun(key, null, false, error);
        }
        catch (Exception error)
        {
            // The document is already saved; an unexpected provider/schema failure must not
            // surface as a 500 that makes the saved write look lost.
            logger.LogError(error, "Document analysis failed unexpectedly for {Kind}.", kind);
            return new AnalysisRun(key, null, false, new AiProviderException());
        }
    }

    public async Task<AnalysisKey> SaveEditAsync(
        string kind,
        string text,
        string parserVersion,
        string analysisJson,
        CancellationToken ct)
    {
        var key = Key(kind, text, parserVersion);
        await UpsertCacheAsync(kind, key, analysisJson, edited: true, ct);

        return key;
    }

    private AnalysisKey Key(string kind, string text, string parserVersion) =>
        new(TextHash.Compute(text), parserVersion, DocumentPrompts.PromptVersion(kind), gemini.EconomyModelId);

    private Task UpsertCacheAsync(string kind, AnalysisKey key, string analysisJson, bool edited, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var userId = db.RequireUserId();

        // The cache key is a unique index, not a constraint, so the conflict target is the column list.
        return db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO document_analysis_cache (
                user_id, kind, text_hash, parser_version, prompt_version, model_id, analysis, edited, created_at, updated_at)
            VALUES ({userId}, {kind}, {key.TextHash}, {key.ParserVersion}, {key.PromptVersion}, {key.ModelId},
                {analysisJson}::jsonb, {edited}, {now}, {now})
            ON CONFLICT (user_id, kind, text_hash, parser_version, prompt_version, model_id)
            DO UPDATE SET analysis = excluded.analysis, edited = excluded.edited, updated_at = excluded.updated_at
            """,
            ct);
    }
}
