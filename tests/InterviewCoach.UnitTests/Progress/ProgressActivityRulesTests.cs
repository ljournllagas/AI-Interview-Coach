using System.Globalization;
using InterviewCoach.Application.Progress;

namespace InterviewCoach.UnitTests.Progress;

public sealed class ProgressActivityRulesTests
{
    [Fact]
    public void Constants_are_pinned()
    {
        Assert.Equal(20, ProgressActivityRules.MaxTimelineItems);
        Assert.Equal(TimeSpan.FromHours(8), ProgressActivityRules.ManilaOffset);
        Assert.Equal("review_completed", ProgressActivityRules.TypeReviewCompleted);
        Assert.Equal("lesson_completed", ProgressActivityRules.TypeLessonCompleted);
        Assert.Equal("quiz_attempt", ProgressActivityRules.TypeQuizAttempt);
        Assert.Equal("drill_rated", ProgressActivityRules.TypeDrillRated);
        Assert.Equal("prep_bank_rated", ProgressActivityRules.TypePrepBankRated);
        Assert.Equal("glossary_rated", ProgressActivityRules.TypeGlossaryRated);
        Assert.Equal("coding_attempt", ProgressActivityRules.TypeCodingAttempt);
        Assert.Equal("practice_drill_started", ProgressActivityRules.TypePracticeDrillStarted);
        Assert.Equal("interview_ended", ProgressActivityRules.TypeInterviewEnded);
        Assert.Equal(
            [
                "review_completed",
                "lesson_completed",
                "quiz_attempt",
                "drill_rated",
                "prep_bank_rated",
                "glossary_rated",
                "coding_attempt",
                "practice_drill_started",
                "interview_ended",
            ],
            ProgressActivityRules.KnownTypes);
    }

    [Fact]
    public void ManilaWeek_uses_fixed_utc_plus_eight_monday_half_open_week()
    {
        var midweekManila = new DateTimeOffset(2026, 12, 22, 17, 30, 0, TimeSpan.FromHours(8));
        AssertWeek(
            midweekManila,
            "2026-12-21T00:00:00+08:00",
            "2026-12-28T00:00:00+08:00");
        AssertWeek(
            new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero),
            "2026-12-21T00:00:00+08:00",
            "2026-12-28T00:00:00+08:00");
        AssertWeek(
            new DateTimeOffset(2026, 12, 27, 23, 59, 59, TimeSpan.FromHours(8)),
            "2026-12-21T00:00:00+08:00",
            "2026-12-28T00:00:00+08:00");
        AssertWeek(
            new DateTimeOffset(2026, 12, 20, 15, 59, 59, 999, TimeSpan.Zero),
            "2026-12-14T00:00:00+08:00",
            "2026-12-21T00:00:00+08:00");
        AssertWeek(
            new DateTimeOffset(2026, 12, 20, 16, 0, 0, TimeSpan.Zero),
            "2026-12-21T00:00:00+08:00",
            "2026-12-28T00:00:00+08:00");
        AssertWeek(
            new DateTimeOffset(2026, 12, 27, 15, 59, 59, TimeSpan.Zero),
            "2026-12-21T00:00:00+08:00",
            "2026-12-28T00:00:00+08:00");
        AssertWeek(
            new DateTimeOffset(2026, 12, 27, 16, 0, 0, TimeSpan.Zero),
            "2026-12-28T00:00:00+08:00",
            "2027-01-04T00:00:00+08:00");
        AssertWeek(
            new DateTimeOffset(2026, 12, 20, 16, 0, 0, TimeSpan.Zero).AddTicks(-1),
            "2026-12-14T00:00:00+08:00",
            "2026-12-21T00:00:00+08:00");
    }

    [Fact]
    public void EventId_uses_lowercase_composite()
    {
        var id = Guid.Parse("ABCDEF01-2345-6789-ABCD-EF0123456789");

        Assert.Equal(
            "review_completed:abcdef01-2345-6789-abcd-ef0123456789",
            ProgressActivityRules.EventId(ProgressActivityRules.TypeReviewCompleted, id));
    }

    [Fact]
    public void Href_builders_emit_exact_paths_and_escape_keys()
    {
        var workspace = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var lesson = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var drill = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var interview = Guid.Parse("44444444-4444-4444-4444-444444444444");

        Assert.Equal("/review", ProgressActivityRules.ReviewHref());
        Assert.Equal(
            $"/study/{workspace:D}#study-lesson-{lesson:D}",
            ProgressActivityRules.LessonHref(workspace, lesson));
        Assert.Equal($"/practice/{drill:D}", ProgressActivityRules.PracticeDrillHref(drill));
        Assert.Equal($"/interviews/{interview:D}", ProgressActivityRules.InterviewHref(interview));

        Assert.Equal(
            "/drills?profile=ai-engineer&drill=a%2Fb%20c%23d",
            ProgressActivityRules.DrillHref("ai-engineer", "a/b c#d"));
        Assert.Equal(
            "/drills?profile=dotnet-backend-engineer&competency=dotnet.csharp-type-system&question=q%2F1%20%23#prep-bank",
            ProgressActivityRules.PrepBankHref(
                "dotnet-backend-engineer",
                "dotnet.csharp-type-system",
                "q/1 #"));
        Assert.Equal(
            "/glossary?practice=a%20b%23",
            ProgressActivityRules.GlossaryHref("a b#"));
        Assert.Equal(
            "/coding?challenge=a%2Fb%23c#challenge-a%2Fb%23c",
            ProgressActivityRules.CodingHref("a/b#c"));

        Assert.Equal(
            $"/drills?profile={Uri.EscapeDataString("a/b")}&drill={Uri.EscapeDataString("c d#e")}",
            ProgressActivityRules.DrillHref("a/b", "c d#e"));
        Assert.Equal(
            $"/drills?profile={Uri.EscapeDataString("a/b")}&competency={Uri.EscapeDataString("c d#e")}&question={Uri.EscapeDataString("f g#h")}#prep-bank",
            ProgressActivityRules.PrepBankHref("a/b", "c d#e", "f g#h"));
        Assert.Equal(
            $"/glossary?practice={Uri.EscapeDataString("a/b c#d")}",
            ProgressActivityRules.GlossaryHref("a/b c#d"));
        Assert.Equal(
            $"/coding?challenge={Uri.EscapeDataString("a/b c#d")}#challenge-{Uri.EscapeDataString("a/b c#d")}",
            ProgressActivityRules.CodingHref("a/b c#d"));
    }

    private static void AssertWeek(DateTimeOffset now, string expectedStart, string expectedEnd)
    {
        var (weekStart, weekEnd) = ProgressActivityRules.ManilaWeek(now);

        Assert.Equal(expectedStart, Format(weekStart));
        Assert.Equal(expectedEnd, Format(weekEnd));
        Assert.Equal(TimeSpan.FromHours(8), weekStart.Offset);
        Assert.Equal(TimeSpan.FromHours(8), weekEnd.Offset);
        Assert.Equal(TimeSpan.FromDays(7), weekEnd - weekStart);
    }

    private static string Format(DateTimeOffset value) =>
        value.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture);
}
