using InterviewCoach.Api.Testing;
using InterviewCoach.Domain.Documents;

namespace InterviewCoach.Api.Endpoints;

public static class TestStorageEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapPut("/api/v1/test-storage/{**key}", Upload).AllowAnonymous();
    }

    private static async Task<IResult> Upload(
        string? key,
        HttpRequest request,
        InMemoryTestDocumentStorage storage,
        CancellationToken cancellationToken)
    {
        if (!IsIncomingKey(key))
        {
            return Results.NotFound();
        }

        if (request.ContentLength is > DocumentLimits.MaxFileBytes)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        long total = 0;
        while (true)
        {
            var read = await request.Body.ReadAsync(chunk, cancellationToken);
            if (read == 0)
            {
                break;
            }

            total += read;
            if (total > DocumentLimits.MaxFileBytes)
            {
                return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        await storage.WriteAsync(
            key!,
            buffer.ToArray(),
            request.ContentType ?? "application/octet-stream",
            cancellationToken);
        return Results.NoContent();
    }

    private static bool IsIncomingKey(string? key) =>
        key is { Length: > 9 }
        && key.StartsWith("incoming/", StringComparison.Ordinal)
        && !key.Contains("..", StringComparison.Ordinal)
        && !key.Contains('\\');
}
