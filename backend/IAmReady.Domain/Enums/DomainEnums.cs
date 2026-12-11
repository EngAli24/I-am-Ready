namespace IAmReady.Domain.Enums;

public enum UserRole
{
    Student = 1,
    Instructor = 2,
    Admin = 3
}

public enum UserStatus
{
    Active = 1,
    Inactive = 2
}

public enum MaterialType
{
    Lecture = 1,
    Syllabus = 2,
    PastExam = 3,
    Reference = 4,
    CodeTemplate = 5
}

public enum MaterialAccessLevel
{
    Free = 1,
    Premium = 2
}

public enum MaterialStatus
{
    Pending = 1,
    Approved = 2,
    Cancelled = 3
}

public enum QuestionDifficulty
{
    Easy = 1,
    Medium = 2,
    Hard = 3
}

public enum QuestionStatus
{
    Draft = 1,
    Approved = 2
}

public enum QuizKind
{
    Official = 1,
    Practice = 2
}

public enum AttemptStatus
{
    InProgress = 1,
    Submitted = 2,
    Expired = 3
}

public enum SubmissionStatus
{
    Submitted = 1,
    UnderReview = 2,
    Accepted = 3,
    Rejected = 4,
    NeedsRevision = 5
}

public enum ReviewResultStatus
{
    Accepted = 3,
    Rejected = 4,
    NeedsRevision = 5
}

public enum PlanTier
{
    Free = 1,
    Premium = 2
}

public enum SubscriptionStatus
{
    PendingPayment = 1,
    Active = 2,
    Cancelled = 3,
    Expired = 4
}

public enum PaymentStatus
{
    Pending = 1,
    Paid = 2,
    Failed = 3,
    Refunded = 4,
    Cancelled = 5
}

public enum AdCampaignStatus
{
    Draft = 1,
    Active = 2,
    Paused = 3,
    Ended = 4
}

public enum AdEventType
{
    Impression = 1,
    Click = 2
}
