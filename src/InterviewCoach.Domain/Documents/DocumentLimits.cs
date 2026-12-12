namespace InterviewCoach.Domain.Documents;

public static class DocumentLimits
{
    public const int MaxTextLength = 50_000;

    public const long MaxFileBytes = 5_242_880;

    public const int MaxPdfPages = 50;

    public const long MaxDocxUncompressedBytes = 52_428_800;

    public const int MaxNameLength = 200;

    public static readonly TimeSpan ExtractionTimeout = TimeSpan.FromSeconds(20);

    public static readonly TimeSpan UploadUrlLifetime = TimeSpan.FromMinutes(10);
}

public static class ExtractionErrors
{
    public const string NoText = "NO_TEXT";

    public const string TooLong = "TOO_LONG";

    public const string Unreadable = "UNREADABLE";
}
