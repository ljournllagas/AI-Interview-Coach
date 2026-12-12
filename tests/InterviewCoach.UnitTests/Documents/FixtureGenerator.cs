using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using PdfPageSize = UglyToad.PdfPig.Content.PageSize;

namespace InterviewCoach.UnitTests.Documents;

public sealed class FixtureGenerator
{
    private const string OnePixelPng =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    [Fact(Explicit = true)]
    public void Regenerate_fixtures()
    {
        var directory = FixturesDirectory();
        Directory.CreateDirectory(directory);

        WriteTextPdf(Path.Combine(directory, "text.pdf"));
        WriteResumeDocx(Path.Combine(directory, "resume.docx"));
        WriteImageOnlyPdf(Path.Combine(directory, "image-only.pdf"));
        File.WriteAllBytes(Path.Combine(directory, "corrupt.pdf"), CorruptPdf());
        WriteLongTextPdf(Path.Combine(directory, "long-text.pdf"));
    }

    private static void WriteTextPdf(string path)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PdfPageSize.A4);

        page.AddText("Jane Doe", 12, new PdfPoint(50, 780), font);
        page.AddText("Senior .NET Engineer", 12, new PdfPoint(50, 760), font);
        page.AddText("Built APIs with EF Core.", 12, new PdfPoint(50, 740), font);

        File.WriteAllBytes(path, builder.Build());
    }

    private static void WriteResumeDocx(string path)
    {
        using var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        document.AddMainDocumentPart().Document = new Document(
            new Body(
                new Paragraph(new Run(new Text("Jane Doe"))),
                new Paragraph(new Run(new Text("Senior .NET Engineer"))),
                new Paragraph(new Run(new Text("Built APIs with EF Core.")))));
    }

    private static void WriteImageOnlyPdf(string path)
    {
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(PdfPageSize.A4);

        using var png = new MemoryStream(Convert.FromBase64String(OnePixelPng));
        page.AddPng(png, new PdfRectangle(50, 700, 100, 750));

        File.WriteAllBytes(path, builder.Build());
    }

    private static byte[] CorruptPdf()
    {
        var header = "%PDF-1.7\n"u8.ToArray();
        var content = new byte[header.Length + 512];
        header.CopyTo(content, 0);
        content.AsSpan(header.Length).Fill(0xFF);

        return content;
    }

    private static void WriteLongTextPdf(string path)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);

        for (var number = 1; number <= 51; number++)
        {
            var page = builder.AddPage(PdfPageSize.A4);
            page.AddText($"Page {number}", 12, new PdfPoint(50, 780), font);
        }

        File.WriteAllBytes(path, builder.Build());
    }

    private static string FixturesDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (directory.Name == "InterviewCoach.UnitTests")
            {
                return Path.Combine(directory.FullName, "Documents", "Fixtures");
            }
        }

        throw new DirectoryNotFoundException($"Could not find 'InterviewCoach.UnitTests' above '{AppContext.BaseDirectory}'.");
    }
}
