using FluentValidation;
using IAmReady.Application.Common.Models;
using IAmReady.Domain.Enums;

namespace IAmReady.Application.Features.Assessment;

public sealed record ChoiceDto(Guid Id, string Text, bool IsCorrect, int DisplayOrder);
public sealed record StudentChoiceDto(Guid Id, string Text, int DisplayOrder);

public sealed record UpsertChoiceRequest(string Text, bool IsCorrect, int DisplayOrder = 1);

public sealed record QuestionDto(
    Guid Id,
    Guid CourseId,
    string CourseCode,
    Guid? ChapterId,
    string? ChapterTitle,
    string Text,
    QuestionDifficulty Difficulty,
    QuestionStatus Status,
    int ChoiceCount,
    DateTime CreatedAtUtc);

public sealed record QuestionDetailDto(
    Guid Id,
    Guid CourseId,
    string CourseCode,
    Guid? ChapterId,
    string? ChapterTitle,
    Guid CreatedByUserId,
    string Text,
    QuestionDifficulty Difficulty,
    string? Explanation,
    QuestionStatus Status,
    IReadOnlyList<ChoiceDto> Choices,
    DateTime CreatedAtUtc);

public sealed record QuestionFilterQuery : PagedQuery
{
    public Guid? CourseId { get; init; }
    public Guid? ChapterId { get; init; }
    public QuestionDifficulty? Difficulty { get; init; }
    public QuestionStatus? Status { get; init; }
}

public sealed record UpsertQuestionRequest(
    Guid CourseId,
    Guid? ChapterId,
    string Text,
    QuestionDifficulty Difficulty,
    string? Explanation,
    IReadOnlyList<UpsertChoiceRequest> Choices);

public sealed record QuizSummaryDto(
    Guid Id,
    Guid CourseId,
    string CourseCode,
    string CourseTitle,
    string Title,
    QuizKind Kind,
    QuestionDifficulty Difficulty,
    int TimeLimitMinutes,
    bool IsPublished,
    DateTime? PublishDateUtc,
    int QuestionCount,
    DateTime CreatedAtUtc,
    int Version = 1);

public sealed record QuizQuestionItemDto(
    Guid QuestionId,
    int Order,
    string Text,
    QuestionDifficulty Difficulty,
    bool AllowMultiple,
    IReadOnlyList<StudentChoiceDto> Choices);

public sealed record QuizDetailDto(
    Guid Id,
    Guid CourseId,
    string CourseCode,
    string CourseTitle,
    string Title,
    QuizKind Kind,
    QuestionDifficulty Difficulty,
    int TimeLimitMinutes,
    bool IsPublished,
    DateTime? PublishDateUtc,
    IReadOnlyList<QuizQuestionItemDto> Questions,
    DateTime CreatedAtUtc,
    int Version = 1);

public sealed record QuizFilterQuery : PagedQuery
{
    public Guid? CourseId { get; init; }
    public QuizKind? Kind { get; init; }
    public QuestionDifficulty? Difficulty { get; init; }
    public bool? PublishedOnly { get; init; }
}

public sealed record UpsertQuizRequest(
    Guid CourseId,
    string Title,
    QuizKind Kind,
    QuestionDifficulty Difficulty,
    int TimeLimitMinutes);

public sealed record QuizQuestionOrderItem(Guid QuestionId, int Order);
public sealed record SetQuizQuestionsRequest(IReadOnlyList<QuizQuestionOrderItem> Items);

public sealed record StartQuizAttemptRequest(Guid QuizId);
public sealed record AttemptQuestionAnswerInput(Guid QuestionId, IReadOnlyList<Guid> SelectedChoiceIds);
public sealed record SubmitQuizAttemptRequest(IReadOnlyList<AttemptQuestionAnswerInput> Answers);

public sealed record ActiveQuizAttemptDto(
    Guid AttemptId,
    Guid QuizId,
    string QuizTitle,
    QuizKind Kind,
    int TimeLimitMinutes,
    DateTime StartTimeUtc,
    DateTime ExpiresAtUtc,
    int RemainingDailyPracticeAttempts,
    bool IsUnlimitedPractice,
    IReadOnlyList<QuizQuestionItemDto> Questions,
    int QuizVersion = 1);

public sealed record AttemptChoiceResultDto(
    Guid ChoiceId,
    string Text,
    bool IsSelected,
    bool IsCorrect);

public sealed record AttemptQuestionResultDto(
    Guid QuestionId,
    string QuestionText,
    string? Explanation,
    IReadOnlyList<Guid> SelectedChoiceIds,
    IReadOnlyList<Guid> CorrectChoiceIds,
    bool IsCorrect,
    IReadOnlyList<AttemptChoiceResultDto>? Choices = null);

public sealed record QuizAttemptSummaryDto(
    Guid AttemptId,
    Guid QuizId,
    string QuizTitle,
    string CourseCode,
    QuizKind Kind,
    DateTime StartTimeUtc,
    DateTime? SubmitTimeUtc,
    decimal? Score,
    AttemptStatus Status);

public sealed record QuizAttemptResultDto(
    Guid AttemptId,
    Guid QuizId,
    string QuizTitle,
    QuizKind Kind,
    DateTime StartTimeUtc,
    DateTime ExpiresAtUtc,
    DateTime? SubmitTimeUtc,
    decimal? Score,
    AttemptStatus Status,
    IReadOnlyList<AttemptQuestionResultDto> QuestionResults,
    int QuizVersion = 1);

public sealed record NotificationDto(
    Guid Id,
    Guid UserId,
    string Type,
    string Title,
    string Body,
    bool IsRead,
    DateTime CreatedAtUtc);

public sealed record CreateNotificationRequest(
    Guid UserId,
    string Type,
    string Title,
    string Body);

public interface IAssessmentService
{
    Task<PagedResult<QuestionDto>> GetQuestionsAsync(QuestionFilterQuery query, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<QuestionDetailDto> GetQuestionByIdAsync(Guid id, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<QuestionDetailDto> CreateQuestionAsync(UpsertQuestionRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<QuestionDetailDto> UpdateQuestionAsync(Guid id, UpsertQuestionRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<QuestionDetailDto> ApproveQuestionAsync(Guid id, Guid actorUserId, string? ipAddress, CancellationToken ct = default);
    Task DeleteQuestionAsync(Guid id, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<ChoiceDto> AddChoiceAsync(Guid questionId, UpsertChoiceRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<ChoiceDto> UpdateChoiceAsync(Guid choiceId, UpsertChoiceRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task DeleteChoiceAsync(Guid choiceId, Guid actorUserId, string actorRole, CancellationToken ct = default);

    Task<PagedResult<QuizSummaryDto>> GetQuizzesAsync(QuizFilterQuery query, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<QuizDetailDto> GetQuizByIdAsync(Guid id, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<QuizDetailDto> CreateQuizAsync(UpsertQuizRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<QuizDetailDto> UpdateQuizAsync(Guid id, UpsertQuizRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<QuizDetailDto> SetQuizQuestionsAsync(Guid quizId, SetQuizQuestionsRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<QuizDetailDto> PublishQuizAsync(Guid quizId, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task DeleteQuizAsync(Guid quizId, Guid actorUserId, string actorRole, CancellationToken ct = default);

    Task<ActiveQuizAttemptDto> StartAttemptAsync(Guid studentId, StartQuizAttemptRequest request, CancellationToken ct = default);
    Task<QuizAttemptResultDto> SubmitAttemptAsync(Guid attemptId, Guid studentId, SubmitQuizAttemptRequest request, CancellationToken ct = default);
    Task<PagedResult<QuizAttemptSummaryDto>> GetMyAttemptsAsync(Guid studentId, Guid? quizId, Guid? courseId, PagedQuery query, CancellationToken ct = default);
    Task<QuizAttemptResultDto> GetAttemptByIdAsync(Guid attemptId, Guid actorUserId, string actorRole, CancellationToken ct = default);
}

public interface INotificationService
{
    Task<PagedResult<NotificationDto>> GetMyNotificationsAsync(Guid userId, bool unreadOnly, PagedQuery query, CancellationToken ct = default);
    Task<NotificationDto> CreateNotificationAsync(CreateNotificationRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<NotificationDto> MarkAsReadAsync(Guid id, Guid userId, CancellationToken ct = default);
    Task<int> MarkAllAsReadAsync(Guid userId, CancellationToken ct = default);
}

public sealed class UpsertQuestionRequestValidator : AbstractValidator<UpsertQuestionRequest>
{
    public UpsertQuestionRequestValidator()
    {
        RuleFor(x => x.CourseId).NotEmpty();
        RuleFor(x => x.Text).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Difficulty).IsInEnum();
        RuleFor(x => x.Explanation).MaximumLength(2000);
        RuleFor(x => x.Choices)
            .NotNull()
            .Must(c => c.Count >= 3 && c.Count <= 5)
            .WithMessage("Each question must have between 3 and 5 choices.")
            .Must(c => c.Any(ch => ch.IsCorrect))
            .WithMessage("At least one choice must be marked correct.");
        RuleForEach(x => x.Choices).ChildRules(ch =>
        {
            ch.RuleFor(c => c.Text).NotEmpty().MaximumLength(1000);
        });
    }
}

public sealed class UpsertQuizRequestValidator : AbstractValidator<UpsertQuizRequest>
{
    public UpsertQuizRequestValidator()
    {
        RuleFor(x => x.CourseId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Difficulty).IsInEnum();
        RuleFor(x => x.TimeLimitMinutes).GreaterThan(0);
    }
}
