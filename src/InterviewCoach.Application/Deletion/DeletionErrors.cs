namespace InterviewCoach.Application.Deletion;

// Fixed status, code and detail per error, from the plan's Global Constraints.
public static class DeletionErrors
{
    public static readonly (int Status, string Code, string Detail) InterviewNotClosed =
        (409, "INTERVIEW_NOT_CLOSED", "Finish or abandon the interview first.");

    public static readonly (int Status, string Code, string Detail) DocumentInUse =
        (409, "DOCUMENT_IN_USE", "This document is used by an interview.");

    public static readonly (int Status, string Code, string Detail) ConfirmationRequired =
        (400, "CONFIRMATION_REQUIRED", "Type DELETE to confirm.");

    public static readonly (int Status, string Code, string Detail) ReauthRequired =
        (403, "REAUTH_REQUIRED", "Sign in again to continue.");

    public static readonly (int Status, string Code, string Detail) TombstoneFailed =
        (502, "DELETION_TOMBSTONE_FAILED", "Couldn't record the deletion. Try again.");

    public static readonly (int Status, string Code, string Detail) StorageFailed =
        (502, "DELETION_STORAGE_FAILED", "Couldn't delete the files. Try again.");
}
