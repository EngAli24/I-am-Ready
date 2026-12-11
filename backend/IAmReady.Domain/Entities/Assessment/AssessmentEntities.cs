using IAmReady.Domain.Common;
using IAmReady.Domain.Entities.Academic;
using IAmReady.Domain.Enums;

namespace IAmReady.Domain.Entities.Assessment;

public class Question
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CourseId { get; set; }
    public Guid? ChapterId { get; set; }
    public Guid CreatedByUserId { get; set; }
    public string Text { get; set; } = string.Empty;
    public QuestionDifficulty Difficulty { get; set; }
    public string? Explanation { get; set; }
    public QuestionStatus Status { get; set; } = QuestionStatus.Draft;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Course Course { get; set; } = null!;
    public Chapter? Chapter { get; set; }
    public ICollection<Choice> Choices { get; set; } = new List<Choice>();
    public ICollection<QuizQuestion> QuizQuestions { get; set; } = new List<QuizQuestion>();

    public void ValidateChoices()
    {
        if (Choices.Count < 3 || Choices.Count > 5)
            throw new DomainValidationException("A question must have between 3 and 5 choices.");
        if (!Choices.Any(c => c.IsCorrect))
            throw new DomainValidationException("A question must have at least one correct choice.");
    }

    public void Approve()
    {
        ValidateChoices();
        if (Status == QuestionStatus.Approved)
            throw new ConflictException("Question is already approved.");
        Status = QuestionStatus.Approved;
    }
}

public class Choice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuestionId { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }
    public int DisplayOrder { get; set; } = 1;

    public Question Question { get; set; } = null!;
}

public class Quiz
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CourseId { get; set; }
    public Guid CreatedByUserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public QuizKind Kind { get; set; }
    public QuestionDifficulty Difficulty { get; set; }
    public int TimeLimitMinutes { get; set; }
    public bool IsPublished { get; set; }
    public DateTime? PublishDateUtc { get; set; }
    public int Version { get; set; } = 1;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = [];

    public Course Course { get; set; } = null!;
    public ICollection<QuizQuestion> QuizQuestions { get; set; } = new List<QuizQuestion>();
    public ICollection<Attempt> Attempts { get; set; } = new List<Attempt>();

    public void BumpVersion()
    {
        Version = Math.Max(1, Version) + 1;
    }

    public void Publish(DateTime utcNow)
    {
        if (QuizQuestions.Count == 0)
            throw new DomainValidationException("A quiz must contain at least one question before publishing.");
        if (TimeLimitMinutes <= 0)
            throw new DomainValidationException("Quiz time limit must be greater than zero.");
        IsPublished = true;
        PublishDateUtc ??= utcNow;
    }
}

public class QuizQuestion
{
    public Guid QuizId { get; set; }
    public Guid QuestionId { get; set; }
    public int Order { get; set; }

    public Quiz Quiz { get; set; } = null!;
    public Question Question { get; set; } = null!;
}

public class Attempt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StudentId { get; set; }
    public Guid QuizId { get; set; }
    public int QuizVersion { get; set; } = 1;
    public string? QuestionSnapshotJson { get; set; }
    public DateTime StartTimeUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? SubmitTimeUtc { get; set; }
    public decimal? Score { get; set; }
    public AttemptStatus Status { get; set; } = AttemptStatus.InProgress;
    public byte[] RowVersion { get; set; } = [];

    public Quiz Quiz { get; set; } = null!;
    public ICollection<AttemptAnswer> Answers { get; set; } = new List<AttemptAnswer>();

    public void Submit(decimal score, DateTime utcNow)
    {
        if (Status != AttemptStatus.InProgress)
            throw new ConflictException($"Cannot submit attempt in status {Status}.");
        Status = AttemptStatus.Submitted;
        SubmitTimeUtc = utcNow;
        Score = Math.Round(score, 2);
    }

    public void MarkExpired(decimal score, DateTime utcNow)
    {
        if (Status != AttemptStatus.InProgress)
            throw new ConflictException($"Cannot expire attempt in status {Status}.");
        Status = AttemptStatus.Expired;
        SubmitTimeUtc = utcNow;
        Score = Math.Round(score, 2);
    }
}

public class AttemptAnswer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AttemptId { get; set; }
    public Guid QuestionId { get; set; }
    public Guid SelectedChoiceId { get; set; }
    public bool IsCorrect { get; set; }

    public Attempt Attempt { get; set; } = null!;
}
