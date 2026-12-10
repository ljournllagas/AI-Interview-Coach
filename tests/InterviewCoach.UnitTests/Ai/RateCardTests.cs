using InterviewCoach.Infrastructure.Ai;

namespace InterviewCoach.UnitTests.Ai;

public sealed class RateCardTests
{
    [Fact]
    public void Thinking_priced_as_output()
    {
        var card = new RateCard(
            new Dictionary<string, RateCardEntry>
            {
                ["model"] = new() { InputPerMillionUsd = 1m, OutputPerMillionUsd = 2m },
            },
            "card-1");

        var (usd, version) = card.Estimate("model", 1_000_000, 1_000_000, 1_000_000);

        Assert.Equal(5m, usd);
        Assert.Equal("card-1", version);
    }
}
