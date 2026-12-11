using FluentValidation;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Features.Academic;
using IAmReady.Application.Features.Assessment;
using IAmReady.Application.Features.Commercial;
using IAmReady.Application.Features.Content;
using IAmReady.Domain.Enums;

namespace IAmReady.Application.Features.Practical;

public sealed record ExerciseDto(
    Guid Id,
    Guid CourseId,
    string CourseCode,
    string CourseTitle,
    Guid CreatedByUserId,
    string Title,
    string Description,
    string Requirements,
    string DefaultLanguage,
    string? StarterCode,
    int SubmissionCount,
    DateTime CreatedAtUtc);

public sealed record UpsertExerciseRequest(
    Guid CourseId,
    string Title,
    string Description,
    string Requirements,
    string DefaultLanguage,
    string? StarterCode = null);

public sealed record SubmissionReviewDto(
    Guid Id,
    Guid SubmissionId,
    Guid InstructorId,
    string InstructorName,
    decimal Score,
    string Comments,
    ReviewResultStatus ResultStatus,
    DateTime ReviewDateUtc);

public sealed record SubmissionSummaryDto(
    Guid Id,
    Guid StudentId,
    string StudentName,
    Guid CourseId,
    string CourseCode,
    Guid ExerciseId,
    string ExerciseTitle,
    string Language,
    SubmissionStatus Status,
    int AttemptNumber,
    decimal? LatestScore,
    DateTime SubmittedAtUtc);

public sealed record SubmissionDetailDto(
    Guid Id,
    Guid StudentId,
    string StudentName,
    Guid CourseId,
    string CourseCode,
    Guid ExerciseId,
    string ExerciseTitle,
    string Language,
    string? SourceCode,
    string? OriginalFileName,
    bool HasUploadedFile,
    string? Notes,
    SubmissionStatus Status,
    int AttemptNumber,
    DateTime SubmittedAtUtc,
    IReadOnlyList<SubmissionReviewDto> Reviews);

public sealed record CreateReviewRequest(
    Guid SubmissionId,
    decimal Score,
    string Comments,
    ReviewResultStatus ResultStatus);

public sealed record EarnedBadgeDto(string Code, string Title, string Description, bool IsUnlocked);

public sealed record StudentDashboardDto(
    decimal OverallProgressPercent,
    int ActiveTracksCount,
    int CompletedMaterialsCount,
    int LearningStreakDays,
    IReadOnlyList<StudentTrackProgressDto> ActiveTracks,
    IReadOnlyList<CourseSummaryDto> EnrolledCourses,
    IReadOnlyList<QuizSummaryDto> AvailableQuizzes,
    IReadOnlyList<QuizAttemptSummaryDto> RecentAttempts,
    IReadOnlyList<SubmissionSummaryDto> RecentSubmissions,
    SubscriptionDto? CurrentSubscription,
    int UnreadNotificationsCount,
    IReadOnlyList<EarnedBadgeDto> Badges);

public sealed record InstructorDashboardDto(
    IReadOnlyList<CourseSummaryDto> MyCourses,
    int MyMaterialsCount,
    int MyQuestionsCount,
    int MyQuizzesCount,
    int PendingSubmissionsCount,
    int ReviewedSubmissionsCount,
    IReadOnlyList<SubmissionSummaryDto> PendingSubmissionsQueue);

public sealed record AdminDashboardDto(
    int TotalStudents,
    int TotalInstructors,
    int TotalCourses,
    int TotalTracks,
    int TotalMaterials,
    int TotalQuizzes,
    int TotalSubmissions,
    int ActiveSubscriptions,
    int TotalPayments,
    decimal TotalPaidRevenueEgp);

public sealed record CourseEnrollmentReportItem(Guid CourseId, string CourseCode, string CourseTitle, int ActiveEnrollments);
public sealed record QuizPerformanceReportItem(Guid QuizId, string QuizTitle, int AttemptCount, decimal AverageScore);
public sealed record StatusCountItem(string Status, int Count);

public sealed record AdminReportDto(
    int TotalStudents,
    int ActiveStudents,
    IReadOnlyList<CourseEnrollmentReportItem> CourseEnrollments,
    IReadOnlyList<QuizPerformanceReportItem> QuizPerformance,
    IReadOnlyList<StatusCountItem> SubmissionStats,
    IReadOnlyList<StatusCountItem> SubscriptionStats,
    IReadOnlyList<StatusCountItem> PaymentStats,
    decimal TotalPaidRevenueEgp);

public sealed record InstructorStudentPerformanceItem(
    Guid StudentId, string StudentName, string CourseCode, int AttemptsCount, decimal? AverageQuizScore, int AcceptedSubmissions);

public sealed record InstructorReportDto(
    IReadOnlyList<InstructorStudentPerformanceItem> StudentPerformance,
    IReadOnlyList<QuizPerformanceReportItem> QuizResults,
    IReadOnlyList<StatusCountItem> SubmissionScoresBreakdown,
    IReadOnlyList<SubmissionReviewDto> ReviewHistory);

public sealed record StudentReportDto(
    IReadOnlyList<CourseProgressDto> CourseProgress,
    IReadOnlyList<QuizAttemptSummaryDto> QuizHistory,
    IReadOnlyList<SubmissionSummaryDto> SubmissionHistory);

public interface IPracticalAndReportingService
{
    Task<PagedResult<ExerciseDto>> GetExercisesAsync(Guid? courseId, string? search, PagedQuery query, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<ExerciseDto> GetExerciseByIdAsync(Guid id, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<ExerciseDto> CreateExerciseAsync(UpsertExerciseRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<ExerciseDto> UpdateExerciseAsync(Guid id, UpsertExerciseRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task DeleteExerciseAsync(Guid id, Guid actorUserId, string actorRole, CancellationToken ct = default);

    Task<SubmissionDetailDto> CreateSubmissionAsync(
        Guid studentId, Guid exerciseId, string language, string? sourceCode,
        Stream? fileStream, string? fileName, string? notes, CancellationToken ct = default, string? fileContentType = null);
    Task<PagedResult<SubmissionSummaryDto>> GetMySubmissionsAsync(Guid studentId, Guid? courseId, Guid? exerciseId, SubmissionStatus? status, PagedQuery query, CancellationToken ct = default);
    Task<PagedResult<SubmissionSummaryDto>> GetSubmissionsForReviewAsync(Guid actorUserId, string actorRole, Guid? courseId, SubmissionStatus? status, Guid? studentId, PagedQuery query, CancellationToken ct = default);
    Task<SubmissionDetailDto> GetSubmissionByIdAsync(Guid submissionId, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<(Stream Stream, string ContentType, string FileName)> GetSubmissionFileAsync(Guid submissionId, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<SubmissionDetailDto> StartSubmissionReviewAsync(Guid submissionId, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<SubmissionReviewDto> CreateReviewAsync(CreateReviewRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<IReadOnlyList<SubmissionReviewDto>> GetReviewsForSubmissionAsync(Guid submissionId, Guid actorUserId, string actorRole, CancellationToken ct = default);

    Task<StudentDashboardDto> GetStudentDashboardAsync(Guid studentId, CancellationToken ct = default);
    Task<InstructorDashboardDto> GetInstructorDashboardAsync(Guid instructorId, CancellationToken ct = default);
    Task<AdminDashboardDto> GetAdminDashboardAsync(CancellationToken ct = default);

    Task<AdminReportDto> GetAdminReportAsync(DateTime? fromUtc, DateTime? toUtc, Guid? trackId, CancellationToken ct = default);
    Task<InstructorReportDto> GetInstructorReportAsync(Guid actorUserId, string actorRole, Guid? courseId, CancellationToken ct = default);
    Task<StudentReportDto> GetStudentReportAsync(Guid studentId, CancellationToken ct = default);
}

public sealed class UpsertExerciseRequestValidator : AbstractValidator<UpsertExerciseRequest>
{
    public UpsertExerciseRequestValidator()
    {
        RuleFor(x => x.CourseId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty();
        RuleFor(x => x.Requirements).NotEmpty();
        RuleFor(x => x.DefaultLanguage).NotEmpty().MaximumLength(40);
    }
}

public sealed class CreateReviewRequestValidator : AbstractValidator<CreateReviewRequest>
{
    public CreateReviewRequestValidator()
    {
        RuleFor(x => x.SubmissionId).NotEmpty();
        RuleFor(x => x.Score).InclusiveBetween(0m, 100m);
        RuleFor(x => x.Comments).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.ResultStatus).IsInEnum();
    }
}
