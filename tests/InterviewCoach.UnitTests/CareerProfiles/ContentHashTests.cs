using System.Security.Cryptography;
using System.Text;
using InterviewCoach.Infrastructure.CareerProfiles;

namespace InterviewCoach.UnitTests.CareerProfiles;

public sealed class ContentHashTests
{
    [Fact]
    public void Whitespace_and_line_endings_do_not_change_hash()
    {
        const string compact = """{"a":1,"b":[1,2]}""";
        const string formatted = "{\r\n  \"a\": 1,\r\n  \"b\": [\r\n    1,\r\n    2\r\n  ]\r\n}\r\n";

        Assert.Equal(ContentHash.Compute(compact), ContentHash.Compute(formatted));
    }

    [Fact]
    public void Number_literal_changes_hash()
    {
        Assert.NotEqual(ContentHash.Compute("""{"w":0.40}"""), ContentHash.Compute("""{"w":0.4}"""));
    }

    [Fact]
    public void Non_ascii_text_is_not_escaped()
    {
        var expected = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("""{"t":"é"}""")));

        Assert.Equal(expected, ContentHash.Compute("""{"t":"é"}"""));
    }

    [Fact]
    public void Hash_is_lowercase_hex_64()
    {
        Assert.Matches("^[0-9a-f]{64}$", ContentHash.Compute("""{"a":1}"""));
    }
}
