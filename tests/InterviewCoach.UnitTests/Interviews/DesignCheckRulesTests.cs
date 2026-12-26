using InterviewCoach.Application.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class DesignCheckRulesTests
{
    private static readonly IReadOnlyList<DesignChecklistItem> Items =
    [
        new("a", "Item A", DesignStages.Requirements, ["mid"], "lead"),
        new("b", "Item B", DesignStages.HighLevel, ["mid"], "support"),
        new("c", "Item C", DesignStages.Failure, ["mid"], "lead"),
    ];

    private static readonly HashSet<string> Answered = [DesignStages.Requirements, DesignStages.HighLevel];

    private static IReadOnlyList<DesignCheckItemView> Normalize(params DesignCheckModelItem[] items) =>
        DesignCheckRules.Normalize(new DesignCheckModel(items), Items, Answered);

    [Fact]
    public void There_is_one_entry_for_each_level_item_in_checklist_order_and_unknown_ids_are_dropped()
    {
        var views = Normalize(
            new("b", "partial", "The API box."),
            new("zz", "met", "Invented."),
            new("a", "met", "The first answer."),
            new("a", "missing", "A second mark."));

        Assert.Equal(["a", "b", "c"], views.Select(view => view.Id));
        Assert.Equal(
            new DesignCheckItemView("a", "Item A", DesignStages.Requirements, "lead", "met", "The first answer."),
            views[0]);
        Assert.Equal(("partial", "The API box."), (views[1].Status, views[1].Evidence));
    }

    [Theory]
    [InlineData("done")]
    [InlineData("Met")]
    [InlineData(null)]
    public void A_bad_status_and_a_left_out_item_are_not_checked(string? status)
    {
        var views = Normalize(new DesignCheckModelItem("a", status, "Text."));

        Assert.All(views.Take(2), view => Assert.Equal(("missing", "Not checked"), (view.Status, view.Evidence)));
    }

    [Fact]
    public void An_item_of_a_stage_with_no_answer_is_missing_whatever_the_model_says()
    {
        var views = Normalize(new DesignCheckModelItem("c", "met", "Claimed."));

        Assert.Equal(("missing", "You ended before this stage."), (views[2].Status, views[2].Evidence));
    }

    [Fact]
    public void Evidence_is_cut_to_300_characters_without_half_a_surrogate_pair_or_a_nul()
    {
        var long301 = new string('e', 301);
        var split = new string('e', 299) + "😀";

        var views = Normalize(new("a", "met", long301), new("b", "met", split));
        var nul = Normalize(new DesignCheckModelItem("a", "met", "be\0fore"));

        Assert.Equal(new string('e', 300), views[0].Evidence);
        Assert.Equal(new string('e', 299), views[1].Evidence);
        Assert.Equal("before", nul[0].Evidence);
    }

    [Fact]
    public void A_model_with_no_items_or_null_items_marks_everything_not_checked()
    {
        Assert.All(
            DesignCheckRules.Normalize(new DesignCheckModel(null), Items, Answered).Take(2),
            view => Assert.Equal("Not checked", view.Evidence));
        Assert.Equal(3, Normalize(null!, new DesignCheckModelItem(null, "met", null)).Count);
        Assert.Equal(string.Empty, Normalize(new DesignCheckModelItem("a", "met", null))[0].Evidence);
    }
}
