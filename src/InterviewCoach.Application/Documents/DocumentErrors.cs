namespace InterviewCoach.Application.Documents;

// Fixed status, code and detail per error, from the plan's Global Constraints.
public static class DocumentErrors
{
    public static readonly (int Status, string Code, string Detail) JobDescriptionNotFound =
        (404, "JOB_DESCRIPTION_NOT_FOUND", "Job description not found.");

    public static readonly (int Status, string Code, string Detail) ResumeNotFound =
        (404, "RESUME_NOT_FOUND", "Resume not found.");

    public static readonly (int Status, string Code, string Detail) DocumentVersionNotFound =
        (404, "DOCUMENT_VERSION_NOT_FOUND", "Document version not found.");

    public static readonly (int Status, string Code, string Detail) DocumentVersionNotLatest =
        (409, "DOCUMENT_VERSION_NOT_LATEST", "Only the latest version can be edited.");

    public static readonly (int Status, string Code, string Detail) DocumentExtractionFailed =
        (409, "DOCUMENT_EXTRACTION_FAILED", "This resume's text couldn't be extracted.");

    public static readonly (int Status, string Code, string Detail) UploadInvalidType =
        (400, "UPLOAD_INVALID_TYPE", "Upload a PDF or DOCX file.");

    public static readonly (int Status, string Code, string Detail) UploadTooLarge =
        (400, "UPLOAD_TOO_LARGE", "Files can be at most 5 MB.");

    public static readonly (int Status, string Code, string Detail) UploadInvalid =
        (400, "UPLOAD_INVALID", "This upload expired. Choose the file again.");
}
