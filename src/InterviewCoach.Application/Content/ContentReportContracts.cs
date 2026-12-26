namespace InterviewCoach.Application.Content;

public sealed record ContentReportInput(string? ContentType, string? ContentId, string? Reason, string? Note);

public static class ContentReportErrors
{
    public static readonly (int Status, string Code, string Detail) NotFound =
        (404, "CONTENT_NOT_FOUND", "This item is no longer available. Reload the page.");

    public static readonly (int Status, string Code, string Detail) Limit =
        (429, "CONTENT_REPORT_LIMIT", "You can send 20 reports a day. Try again tomorrow.");
}
