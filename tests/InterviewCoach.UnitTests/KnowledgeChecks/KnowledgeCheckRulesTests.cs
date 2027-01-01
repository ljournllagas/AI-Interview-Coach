using InterviewCoach.Application.KnowledgeChecks;

namespace InterviewCoach.UnitTests.KnowledgeChecks;

public sealed class KnowledgeCheckRulesTests
{
    private static readonly IReadOnlyDictionary<string, int> NothingSeen = new Dictionary<string, int>();

    [Fact]
    public void Pick_takes_each_competency_once_and_a_second_question_from_the_highest_weights()
    {
        // c15 to c22 weigh more than the rest.
        var competencies = Competencies(22, index => index > 14 ? 0.06m : 0.03m);

        var picked = KnowledgeCheckRules.Pick(competencies, Bank(competencies), NothingSeen, new Random(1));

        Assert.Equal(30, picked.Count);
        Assert.Equal(30, picked.Select(question => question.Id).Distinct().Count());
        Assert.Equal(22, picked.Select(question => question.CompetencyKey).Distinct().Count());
        Assert.Equal(
            ["c15", "c16", "c17", "c18", "c19", "c20", "c21", "c22"],
            Twice(picked));
        Assert.All(picked, question => Assert.Equal($"Name {question.CompetencyKey}", question.CompetencyName));
    }

    [Fact]
    public void Pick_breaks_equal_weights_by_competency_key()
    {
        var competencies = Competencies(22, _ => 0.04m);

        var picked = KnowledgeCheckRules.Pick(
            competencies.Reverse().ToList(), Bank(competencies), NothingSeen, new Random(1));

        Assert.Equal(["c01", "c02", "c03", "c04", "c05", "c06", "c07", "c08"], Twice(picked));
    }

    [Fact]
    public void Pick_takes_the_questions_seen_the_fewest_times()
    {
        var competencies = Competencies(30, _ => 0.03m);
        var bank = Bank(competencies);
        var seen = new Dictionary<string, int> { ["c01-1"] = 1, ["c01-2"] = 2, ["c01-3"] = 1, ["c01-4"] = 1 };

        for (var seed = 0; seed < 20; seed++)
        {
            var picked = KnowledgeCheckRules.Pick(competencies, bank, seen, new Random(seed));

            Assert.Equal("c01-5", picked.Single(question => question.CompetencyKey == "c01").Id);
        }
    }

    [Fact]
    public void Pick_chooses_among_equals_and_orders_the_questions_at_random()
    {
        var competencies = Competencies(30, _ => 0.03m);
        var bank = Bank(competencies);

        var picks = Enumerable.Range(0, 20)
            .Select(seed => KnowledgeCheckRules.Pick(competencies, bank, NothingSeen, new Random(seed)))
            .ToList();

        Assert.True(picks.Select(p => p.Single(question => question.CompetencyKey == "c01").Id).Distinct().Count() > 1);
        Assert.True(picks.Select(p => p[0].CompetencyKey).Distinct().Count() > 1);
    }

    [Fact]
    public void Pick_shuffles_the_options_and_keeps_the_correct_one()
    {
        var competencies = Competencies(30, _ => 0.03m);
        var bank = Bank(competencies);
        var moved = false;

        for (var seed = 0; seed < 20; seed++)
        {
            foreach (var picked in KnowledgeCheckRules.Pick(competencies, bank, NothingSeen, new Random(seed)))
            {
                var original = bank.Single(question => question.Id == picked.Id);
                Assert.Equal(original.Options.Order(), picked.Options.Order());
                Assert.Equal(original.Options[original.CorrectIndex], picked.Options[picked.CorrectIndex]);
                moved |= !original.Options.SequenceEqual(picked.Options);
            }
        }

        Assert.True(moved);
    }

    [Theory]
    [InlineData(24, true)]
    [InlineData(23, false)]
    public void Grade_passes_at_24_correct(int right, bool passed)
    {
        var paper = Paper();

        var grade = KnowledgeCheckRules.Grade(paper, Answers(paper, right));

        Assert.Equal(right, grade.CorrectCount);
        Assert.Equal(passed, grade.Passed);
    }

    [Fact]
    public void Grade_counts_each_competency_and_lists_the_wrong_answers()
    {
        var paper = Paper();
        var answers = Answers(paper, 24);

        var grade = KnowledgeCheckRules.Grade(paper, answers);

        Assert.Equal(30, grade.Competencies.Sum(score => score.Total));
        Assert.Equal(24, grade.Competencies.Sum(score => score.Correct));
        Assert.Equal(paper.Questions.Select(q => q.CompetencyKey).Distinct(), grade.Competencies.Select(s => s.Key));
        Assert.Equal(paper.Questions.Skip(24).Select(q => q.Id), grade.Wrong.Select(wrong => wrong.QuestionId));
        var first = grade.Wrong[0];
        var question = paper.Questions[24];
        Assert.Equal(answers[question.Id], first.Chosen);
        Assert.Equal(question.CorrectIndex, first.Correct);
        Assert.Equal(question.Explanation, first.Explanation);
        Assert.Equal(question.Source, first.Source);
        Assert.Equal(question.Options, first.Options);
    }

    [Fact]
    public void Grade_counts_a_missing_answer_as_wrong_without_listing_it()
    {
        var paper = Paper();
        var answers = Answers(paper, 30);
        answers.Remove(paper.Questions[0].Id);

        var grade = KnowledgeCheckRules.Grade(paper, answers);

        Assert.Equal(29, grade.CorrectCount);
        Assert.Empty(grade.Wrong);
    }

    private static IReadOnlyList<PickCompetency> Competencies(int count, Func<int, decimal> weight) =>
        Enumerable.Range(1, count).Select(index => new PickCompetency($"c{index:00}", $"Name c{index:00}", weight(index))).ToList();

    private static IReadOnlyList<BankQuestion> Bank(IReadOnlyList<PickCompetency> competencies) =>
        competencies
            .SelectMany(competency => Enumerable.Range(1, 5).Select(index => new BankQuestion(
                $"{competency.Key}-{index}", competency.Key, "Text", ["a", "b", "c", "d"], 1, "Why",
                new BankSource("Title", "Publisher", "https://example.test/doc"))))
            .ToList();

    private static List<string> Twice(IReadOnlyList<AttemptQuestion> picked) =>
        picked.GroupBy(question => question.CompetencyKey).Where(group => group.Count() == 2)
            .Select(group => group.Key).Order(StringComparer.Ordinal).ToList();

    private static AttemptPaper Paper()
    {
        var competencies = Competencies(10, _ => 0.1m);
        return new AttemptPaper("Profile", KnowledgeCheckRules.Pick(competencies, Bank(competencies), NothingSeen, new Random(3)));
    }

    private static Dictionary<string, int> Answers(AttemptPaper paper, int right) =>
        paper.Questions
            .Select((question, index) => (question.Id, Option: index < right ? question.CorrectIndex : (question.CorrectIndex + 1) % 4))
            .ToDictionary(answer => answer.Id, answer => answer.Option);
}
