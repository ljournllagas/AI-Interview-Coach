using InterviewCoach.Application.Drills;
using InterviewCoach.Application.PrepBank;

namespace InterviewCoach.UnitTests.Drills;

public sealed class InterviewDrillDraftRulesTests
{
    [Fact]
    public void Max_length_matches_prep_bank_drafts()
    {
        Assert.Equal(PrepBankProgressRules.MaxAnswerDraftLength, InterviewDrillDraftRules.MaxAnswerDraftLength);
        Assert.Equal(2000, InterviewDrillDraftRules.MaxAnswerDraftLength);
    }

    [Theory]
    [InlineData(null, true, null)]
    [InlineData("", true, null)]
    [InlineData("   \n\t", true, null)]
    [InlineData(" First I would check the thread pool. ", true, "First I would check the thread pool.")]
    public void TryNormalizeAnswerDraft_trims_or_clears(string? raw, bool expected, string? expectedDraft)
    {
        var result = InterviewDrillDraftRules.TryNormalizeAnswerDraft(raw, out var draft);

        Assert.Equal(expected, result);
        Assert.Equal(expectedDraft, draft);
    }

    [Fact]
    public void TryNormalizeAnswerDraft_accepts_the_limit_after_trimming_and_rejects_longer()
    {
        var atLimit = new string('a', InterviewDrillDraftRules.MaxAnswerDraftLength);
        Assert.True(InterviewDrillDraftRules.TryNormalizeAnswerDraft($"  {atLimit}  ", out var trimmed));
        Assert.Equal(atLimit, trimmed);

        Assert.False(InterviewDrillDraftRules.TryNormalizeAnswerDraft(atLimit + "a", out var rejected));
        Assert.Null(rejected);
    }
}
