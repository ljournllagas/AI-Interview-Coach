using InterviewCoach.Application.AnswerLibrary;

namespace InterviewCoach.UnitTests.AnswerLibrary;

public sealed class AnswerLibraryRulesTests
{
    [Fact]
    public void Constants_are_pinned()
    {
        Assert.Equal(20, AnswerLibraryRules.MaxItemsPerSource);
        Assert.Equal(120, AnswerLibraryRules.TitleMaxLength);
        Assert.Equal(240, AnswerLibraryRules.PreviewMaxLength);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData(" \t\r\n ", "")]
    [InlineData("  Hello\t\tworld\r\nagain  ", "Hello world again")]
    public void ClipTitle_and_ClipPreview_normalize_blank_and_whitespace(string? raw, string expected)
    {
        Assert.Equal(expected, AnswerLibraryRules.ClipTitle(raw));
        Assert.Equal(expected, AnswerLibraryRules.ClipPreview(raw));
    }

    [Fact]
    public void ClipTitle_and_ClipPreview_strip_control_and_format()
    {
        Assert.Equal("ABC", AnswerLibraryRules.ClipTitle("A\u0000B\u00ADC"));
        Assert.Equal("ABC", AnswerLibraryRules.ClipPreview("A\u0000B\u00ADC"));
        Assert.Equal("A B", AnswerLibraryRules.ClipTitle("A \u0000 B"));
        Assert.Equal("A B", AnswerLibraryRules.ClipPreview("A \u0000 B"));
        Assert.Equal("one two", AnswerLibraryRules.ClipTitle("one\u2028two"));
        Assert.Equal("one two", AnswerLibraryRules.ClipPreview("one\u2028two"));
    }

    [Fact]
    public void ClipTitle_and_ClipPreview_keep_exact_bounds()
    {
        var title = new string('a', 120);
        var preview = new string('a', 240);

        Assert.Equal(title, AnswerLibraryRules.ClipTitle(title));
        Assert.Equal(preview, AnswerLibraryRules.ClipPreview(preview));
    }

    [Fact]
    public void ClipTitle_and_ClipPreview_clip_over_bound_with_ellipsis_inside_bound_and_trim_trailing_space()
    {
        var titleOver = AnswerLibraryRules.ClipTitle(new string('a', 121));
        Assert.Equal(new string('a', 119) + "…", titleOver);
        Assert.True(titleOver.EnumerateRunes().Count() <= 120);
        Assert.Equal('…', titleOver[^1]);
        Assert.DoesNotContain(".", titleOver);

        var previewOver = AnswerLibraryRules.ClipPreview(new string('a', 241));
        Assert.Equal(new string('a', 239) + "…", previewOver);
        Assert.True(previewOver.EnumerateRunes().Count() <= 240);
        Assert.Equal('…', previewOver[^1]);

        var titleSpace = AnswerLibraryRules.ClipTitle(new string('a', 118) + " " + new string('b', 10));
        Assert.Equal(new string('a', 118) + "…", titleSpace);

        var previewSpace = AnswerLibraryRules.ClipPreview(new string('a', 238) + " " + "bbbb");
        Assert.Equal(new string('a', 238) + "…", previewSpace);
        Assert.DoesNotContain(" …", titleSpace);
        Assert.DoesNotContain(" …", previewSpace);
    }

    [Fact]
    public void ClipTitle_and_ClipPreview_cut_at_a_word_boundary_when_possible()
    {
        var title = AnswerLibraryRules.ClipTitle("alpha beta gamma " + new string('x', 120));
        var preview = AnswerLibraryRules.ClipPreview("alpha beta gamma " + new string('y', 260));

        Assert.Equal("alpha beta gamma…", title);
        Assert.Equal("alpha beta gamma…", preview);
        Assert.True(title.EnumerateRunes().Count() <= 120);
        Assert.True(preview.EnumerateRunes().Count() <= 240);
        Assert.Equal("alpha beta gamma", title[..^1]);
    }

    [Fact]
    public void ClipTitle_and_ClipPreview_handle_emoji_surrogates_and_unpaired_surrogates()
    {
        var exact = new string('a', 119) + "😀";
        Assert.Equal(exact, AnswerLibraryRules.ClipTitle(exact));
        Assert.Equal(exact, AnswerLibraryRules.ClipPreview(exact));

        var fits = new string('a', 118) + "😀b";
        Assert.Equal(fits, AnswerLibraryRules.ClipTitle(fits));

        var over = AnswerLibraryRules.ClipTitle(new string('a', 118) + "😀bc");
        Assert.Equal(new string('a', 118) + "😀…", over);

        var emojiOver = AnswerLibraryRules.ClipTitle(new string('a', 120) + "😀");
        Assert.Equal(new string('a', 119) + "…", emojiOver);
        Assert.Equal(120, emojiOver.EnumerateRunes().Count());

        var unpaired = AnswerLibraryRules.ClipTitle("a\uD83Db");
        Assert.Equal("a\uFFFDb", unpaired);
        Assert.Equal(-1, unpaired.IndexOf('\uD83D'));

        var alone = AnswerLibraryRules.ClipPreview("\uD83D");
        Assert.Equal("\uFFFD", alone);
        Assert.Equal(-1, alone.IndexOf('\uD83D'));
    }

    [Fact]
    public void ClipTitle_and_ClipPreview_preserve_literal_markup()
    {
        const string raw = "<script>alert(1)</script> **bold** &amp;";

        var title = AnswerLibraryRules.ClipTitle(raw);
        var preview = AnswerLibraryRules.ClipPreview(raw);

        Assert.Equal(raw, title);
        Assert.Equal(raw, preview);
        Assert.Contains("<script>", title);
    }
}
