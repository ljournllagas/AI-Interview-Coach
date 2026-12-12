using System.IO.Compression;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Infrastructure.Documents.Extraction;

namespace InterviewCoach.UnitTests.Documents;

public sealed class ResumeTextExtractorTests
{
    private const string Pdf = "application/pdf";
    private const string Docx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private static readonly ResumeTextExtractor DefaultExtractor = new(DocumentLimits.ExtractionTimeout);

    [Fact]
    public async Task Text_pdf_completes_with_normalised_text()
    {
        var result = await DefaultExtractor.ExtractAsync(Fixture("text.pdf"), Pdf, CancellationToken.None);

        Assert.Equal("completed", result.Status);
        Assert.Null(result.Error);
        Assert.Equal("Jane Doe\nSenior .NET Engineer\nBuilt APIs with EF Core.", result.Text);
        Assert.StartsWith("pdfpig-", result.ParserVersion);
    }

    [Fact]
    public async Task Docx_completes()
    {
        var result = await DefaultExtractor.ExtractAsync(Fixture("resume.docx"), Docx, CancellationToken.None);

        Assert.Equal("completed", result.Status);
        Assert.Null(result.Error);
        Assert.Equal("Jane Doe\nSenior .NET Engineer\nBuilt APIs with EF Core.", result.Text);
        Assert.StartsWith("openxml-", result.ParserVersion);
    }

    [Fact]
    public async Task Image_only_pdf_is_NO_TEXT()
    {
        var result = await DefaultExtractor.ExtractAsync(Fixture("image-only.pdf"), Pdf, CancellationToken.None);

        Assert.Equal("failed", result.Status);
        Assert.Equal("NO_TEXT", result.Error);
        Assert.Null(result.Text);
        Assert.StartsWith("pdfpig-", result.ParserVersion);
    }

    [Fact]
    public async Task Corrupt_pdf_is_UNREADABLE()
    {
        var result = await DefaultExtractor.ExtractAsync(Fixture("corrupt.pdf"), Pdf, CancellationToken.None);

        Assert.Equal("failed", result.Status);
        Assert.Equal("UNREADABLE", result.Error);
        Assert.Null(result.Text);
    }

    [Fact]
    public async Task Pdf_over_50_pages_is_TOO_LONG()
    {
        var result = await DefaultExtractor.ExtractAsync(Fixture("long-text.pdf"), Pdf, CancellationToken.None);

        Assert.Equal("failed", result.Status);
        Assert.Equal("TOO_LONG", result.Error);
        Assert.Null(result.Text);
    }

    [Fact]
    public async Task Docx_over_50000_characters_is_TOO_LONG()
    {
        var result = await DefaultExtractor.ExtractAsync(DocxWithText(new string('a', 50_001)), Docx, CancellationToken.None);

        Assert.Equal("failed", result.Status);
        Assert.Equal("TOO_LONG", result.Error);
        Assert.Null(result.Text);
    }

    [Fact]
    public async Task Docx_declaring_over_50MB_uncompressed_is_UNREADABLE()
    {
        var result = await DefaultExtractor.ExtractAsync(
            ZipWithZeroEntry("word/document.xml", 52_428_801),
            Docx,
            CancellationToken.None);

        Assert.Equal("failed", result.Status);
        Assert.Equal("UNREADABLE", result.Error);
        Assert.Null(result.Text);
    }

    [Fact]
    public async Task Zip_that_is_not_docx_is_UNREADABLE()
    {
        var result = await DefaultExtractor.ExtractAsync(ZipWithTextEntry("a.txt", "hello"), Docx, CancellationToken.None);

        Assert.Equal("failed", result.Status);
        Assert.Equal("UNREADABLE", result.Error);
        Assert.Null(result.Text);
    }

    [Fact]
    public async Task Parse_past_timeout_is_UNREADABLE()
    {
        var extractor = new ResumeTextExtractor(TimeSpan.FromTicks(1));

        var result = await extractor.ExtractAsync(Fixture("long-text.pdf"), Pdf, CancellationToken.None);

        Assert.Equal("failed", result.Status);
        Assert.Equal("UNREADABLE", result.Error);
        Assert.Null(result.Text);
    }

    private static byte[] Fixture(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Documents", "Fixtures", name));

    private static byte[] DocxWithText(string text)
    {
        using var stream = new MemoryStream();
        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            document.AddMainDocumentPart().Document = new Document(
                new Body(new Paragraph(new Run(new Text(text)))));
        }

        return stream.ToArray();
    }

    private static byte[] ZipWithZeroEntry(string name, long length)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry(name, CompressionLevel.Fastest);
            using var entryStream = entry.Open();
            var buffer = new byte[81_920];
            for (var remaining = length; remaining > 0; remaining -= buffer.Length)
            {
                entryStream.Write(buffer, 0, (int)Math.Min(buffer.Length, remaining));
            }
        }

        return stream.ToArray();
    }

    private static byte[] ZipWithTextEntry(string name, string text)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var entryStream = archive.CreateEntry(name).Open();
            using var writer = new StreamWriter(entryStream);
            writer.Write(text);
        }

        return stream.ToArray();
    }
}
