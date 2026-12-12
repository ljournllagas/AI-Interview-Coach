using System.IO.Compression;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using InterviewCoach.Domain.Documents;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace InterviewCoach.Infrastructure.Documents.Extraction;

public sealed class ResumeTextExtractor(TimeSpan timeout)
{
    private const string Completed = "completed";
    private const string Failed = "failed";

    public static string PdfParserVersion { get; } =
        "pdfpig-" + typeof(PdfDocument).Assembly.GetName().Version!.ToString(3);

    public static string DocxParserVersion { get; } =
        "openxml-" + typeof(WordprocessingDocument).Assembly.GetName().Version!.ToString(3);

    public async Task<ExtractionResult> ExtractAsync(byte[] content, string contentType, CancellationToken cancellationToken)
    {
        var isPdf = contentType == "application/pdf";
        var parserVersion = isPdf ? PdfParserVersion : DocxParserVersion;

        string normalised;
        try
        {
            var (text, error) = await Task
                .Run(() => Parse(content, isPdf), cancellationToken)
                .WaitAsync(timeout, cancellationToken);

            if (error is not null)
            {
                return new ExtractionResult(Failed, error, null, parserVersion);
            }

            normalised = TextNormalizer.Normalize(text!);
        }
        catch (TimeoutException)
        {
            return new ExtractionResult(Failed, ExtractionErrors.Unreadable, null, parserVersion);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new ExtractionResult(Failed, ExtractionErrors.Unreadable, null, parserVersion);
        }

        if (normalised.Length == 0)
        {
            return new ExtractionResult(Failed, ExtractionErrors.NoText, null, parserVersion);
        }

        if (normalised.Length > DocumentLimits.MaxTextLength)
        {
            return new ExtractionResult(Failed, ExtractionErrors.TooLong, null, parserVersion);
        }

        return new ExtractionResult(Completed, null, normalised, parserVersion);
    }

    private static (string? Text, string? Error) Parse(byte[] content, bool isPdf)
    {
        return isPdf ? ParsePdf(content) : ParseDocx(content);
    }

    private static (string? Text, string? Error) ParsePdf(byte[] content)
    {
        using var document = PdfDocument.Open(content);
        if (document.NumberOfPages > DocumentLimits.MaxPdfPages)
        {
            return (null, ExtractionErrors.TooLong);
        }

        var text = string.Join("\n\n", document.GetPages().Select(page => ContentOrderTextExtractor.GetText(page)));

        return (text, null);
    }

    private static (string? Text, string? Error) ParseDocx(byte[] content)
    {
        using (var stream = new MemoryStream(content))
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
        {
            if (archive.Entries.Sum(entry => entry.Length) > DocumentLimits.MaxDocxUncompressedBytes)
            {
                return (null, ExtractionErrors.Unreadable);
            }
        }

        using var documentStream = new MemoryStream(content);
        using var document = WordprocessingDocument.Open(documentStream, false);

        var body = document.MainDocumentPart?.Document?.Body;
        if (body is null)
        {
            return (null, ExtractionErrors.Unreadable);
        }

        var text = string.Join('\n', body.Descendants<Paragraph>().Select(paragraph => paragraph.InnerText));

        return (text, null);
    }
}
