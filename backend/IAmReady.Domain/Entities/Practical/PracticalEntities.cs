using IAmReady.Domain.Common;
using IAmReady.Domain.Entities.Academic;
using IAmReady.Domain.Enums;

namespace IAmReady.Domain.Entities.Practical;

public class Exercise
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CourseId { get; set; }
    public Guid CreatedByUserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Requirements { get; set; } = string.Empty;
    public string DefaultLanguage { get; set; } = "TypeScript";
    public string? StarterCode { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Course Course { get; set; } = null!;
    public ICollection<Submission> Submissions { get; set; } = new List<Submission>();
}

public class Submission
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StudentId { get; set; }
    public Guid CourseId { get; set; }
    public Guid ExerciseId { get; set; }
    public string ExerciseTitle { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public string? SourceCode { get; set; }
    public string? FilePath { get; set; }
    public string? OriginalFileName { get; set; }
    public string? Notes { get; set; }
    public SubmissionStatus Status { get; set; } = SubmissionStatus.Submitted;
    public int AttemptNumber { get; set; } = 1;
    public DateTime SubmittedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = [];

    public Exercise Exercise { get; set; } = null!;
    public Course Course { get; set; } = null!;
    public ICollection<SubmissionReview> Reviews { get; set; } = new List<SubmissionReview>();

    public void StartReview()
    {
        if (Status != SubmissionStatus.Submitted && Status != SubmissionStatus.UnderReview)
            throw new ConflictException($"Cannot start review from status {Status}.");
        Status = SubmissionStatus.UnderReview;
    }

    public void ApplyReviewResult(ReviewResultStatus resultStatus)
    {
        if (Status != SubmissionStatus.Submitted && Status != SubmissionStatus.UnderReview)
            throw new ConflictException($"Cannot complete review when submission status is {Status}.");
        Status = (SubmissionStatus)resultStatus;
    }
}

public class SubmissionReview
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SubmissionId { get; set; }
    public Guid InstructorId { get; set; }
    public decimal Score { get; set; }
    public string Comments { get; set; } = string.Empty;
    public ReviewResultStatus ResultStatus { get; set; }
    public DateTime ReviewDateUtc { get; set; } = DateTime.UtcNow;

    public Submission Submission { get; set; } = null!;
}
