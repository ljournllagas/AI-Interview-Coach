namespace InterviewCoach.Application.KnowledgeChecks;

public sealed record PickCompetency(string Key, string Name, decimal Weight);

/// <summary>A question as one attempt holds it, with its options in the order that the learner sees.</summary>
public sealed record AttemptQuestion(
    string Id,
    string CompetencyKey,
    string CompetencyName,
    string Text,
    IReadOnlyList<string> Options,
    int CorrectIndex,
    string Explanation,
    BankSource Source);

public sealed record AttemptPaper(string ProfileName, IReadOnlyList<AttemptQuestion> Questions);

public sealed record CompetencyScore(string Key, string Name, int Correct, int Total);

public sealed record WrongAnswer(
    string QuestionId,
    string CompetencyKey,
    string CompetencyName,
    string Text,
    IReadOnlyList<string> Options,
    int Chosen,
    int Correct,
    string Explanation,
    BankSource Source);

public sealed record KnowledgeCheckGrade(
    int CorrectCount,
    bool Passed,
    IReadOnlyList<CompetencyScore> Competencies,
    IReadOnlyList<WrongAnswer> Wrong);

public static class KnowledgeCheckRules
{
    public const int QuestionCount = 30;

    public const int PassMark = 24;

    public static readonly TimeSpan RetryWait = TimeSpan.FromHours(24);

    /// <summary>
    /// Takes one question from each competency in turn, the heaviest first, until the attempt is full. Within a
    /// competency it takes the question that the learner has seen the fewest times.
    /// </summary>
    public static IReadOnlyList<AttemptQuestion> Pick(
        IReadOnlyList<PickCompetency> competencies,
        IReadOnlyList<BankQuestion> bank,
        IReadOnlyDictionary<string, int> timesSeen,
        Random random)
    {
        var queues = competencies
            .OrderByDescending(competency => competency.Weight)
            .ThenBy(competency => competency.Key, StringComparer.Ordinal)
            .Select(competency => (competency.Name, Questions: new Queue<BankQuestion>(bank
                .Where(question => question.CompetencyKey == competency.Key)
                .OrderBy(question => timesSeen.GetValueOrDefault(question.Id))
                .ThenBy(_ => random.Next()))))
            .ToList();

        var picked = new List<AttemptQuestion>();
        var added = true;
        while (added && picked.Count < QuestionCount)
        {
            added = false;
            foreach (var (name, questions) in queues)
            {
                if (picked.Count < QuestionCount && questions.TryDequeue(out var question))
                {
                    picked.Add(Shuffle(question, name, random));
                    added = true;
                }
            }
        }

        return picked.OrderBy(_ => random.Next()).ToList();
    }

    public static KnowledgeCheckGrade Grade(AttemptPaper paper, IReadOnlyDictionary<string, int> answers)
    {
        bool IsRight(AttemptQuestion question) =>
            answers.TryGetValue(question.Id, out var chosen) && chosen == question.CorrectIndex;

        var competencies = paper.Questions
            .GroupBy(question => question.CompetencyKey)
            .Select(group => new CompetencyScore(
                group.Key, group.First().CompetencyName, group.Count(IsRight), group.Count()))
            .ToList();
        var wrong = paper.Questions
            .Where(question => answers.ContainsKey(question.Id) && !IsRight(question))
            .Select(question => new WrongAnswer(
                question.Id, question.CompetencyKey, question.CompetencyName, question.Text, question.Options,
                answers[question.Id], question.CorrectIndex, question.Explanation, question.Source))
            .ToList();
        var correct = paper.Questions.Count(IsRight);
        return new KnowledgeCheckGrade(correct, correct >= PassMark, competencies, wrong);
    }

    private static AttemptQuestion Shuffle(BankQuestion question, string competencyName, Random random)
    {
        var order = Enumerable.Range(0, question.Options.Count).OrderBy(_ => random.Next()).ToList();
        return new AttemptQuestion(
            question.Id,
            question.CompetencyKey,
            competencyName,
            question.Text,
            order.Select(index => question.Options[index]).ToList(),
            order.IndexOf(question.CorrectIndex),
            question.Explanation,
            question.Source);
    }
}
