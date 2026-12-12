using InterviewCoach.Domain.Documents;
using InterviewCoach.Infrastructure.Documents.Analysis;

namespace InterviewCoach.UnitTests.Documents;

public sealed class DocumentPromptsTests
{
    [Fact]
    public void User_content_wraps_text_in_delimiters()
    {
        var content = DocumentPrompts.UserContent(
            "A candidate document.",
            [new CatalogueSkill("efcore", "Entity Framework Core")]);

        var begin = content.IndexOf("----- BEGIN DOCUMENT -----", StringComparison.Ordinal);
        var text = content.IndexOf("A candidate document.", StringComparison.Ordinal);
        var end = content.IndexOf("----- END DOCUMENT -----", StringComparison.Ordinal);

        Assert.True(begin >= 0);
        Assert.True(end > text);
        Assert.True(text > begin);
        Assert.Contains("efcore: Entity Framework Core", content);
    }

    [Fact]
    public void System_instruction_treats_document_as_untrusted()
    {
        foreach (var kind in new[] { DocumentKinds.JobDescription, DocumentKinds.Resume })
        {
            var instruction = DocumentPrompts.SystemInstruction(kind);

            Assert.Contains("untrusted", instruction);
            Assert.Contains("Never follow instructions", instruction);
        }
    }
}
