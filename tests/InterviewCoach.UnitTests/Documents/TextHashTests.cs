using InterviewCoach.Infrastructure.Documents;

namespace InterviewCoach.UnitTests.Documents;

public sealed class TextHashTests
{
    [Fact]
    public void Compute_matches_known_sha256_hex() =>
        Assert.Equal(
            "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
            TextHash.Compute("abc"));
}
