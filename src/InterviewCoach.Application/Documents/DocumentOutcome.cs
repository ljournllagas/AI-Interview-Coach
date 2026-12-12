using InterviewCoach.Application.Ai;

namespace InterviewCoach.Application.Documents;

public abstract record DocumentOutcome<T>
{
    public sealed record Ok(T Value) : DocumentOutcome<T>;

    public sealed record Failed(int Status, string Code, string Detail) : DocumentOutcome<T>;

    public sealed record Invalid(Dictionary<string, string[]> Errors) : DocumentOutcome<T>;

    public sealed record AiFailed(AiException Error) : DocumentOutcome<T>;
}
