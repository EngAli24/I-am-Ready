using FluentValidation;
using IAmReady.Application.Common.Models;

namespace IAmReady.Application.Features.Academic;

public sealed record TrackSummaryDto(
    Guid Id,
    string Name,
    string Description,
    string CategoryLabel,
    int CourseCount,
    DateTime CreatedAtUtc);

public sealed record TrackDetailDto(
    Guid Id,
    string Name,
    string Description,
    string CategoryLabel,
    IReadOnlyList<CourseSummaryDto> Courses,
    DateTime CreatedAtUtc);

public sealed record StudentTrackProgressDto(
    Guid TrackId,
    string TrackName,
    string CategoryLabel,
    int CompletedActivities,
    int TotalActivities,
    decimal ProgressPercent,
    DateTime JoinedAtUtc);

public sealed record UpsertTrackRequest(
    string Name,
    string Description,
    string CategoryLabel = "Core track");

public sealed record UpdateStudentTracksRequest(IReadOnlyList<Guid> TrackIds);

public sealed record CourseSummaryDto(
    Guid Id,
    Guid TrackId,
    string TrackName,
    string Code,
    string Title,
    string Description,
    decimal CreditHours,
    int EstimatedMinutes,
    byte AcademicYear,
    byte Semester,
    int ChapterCount,
    int EnrolledStudentsCount,
    bool IsEnrolled);

public sealed record CourseInstructorDto(Guid Id, string FullName, string Email);

public sealed record ChapterDto(
    Guid Id,
    Guid CourseId,
    int Number,
    string Title,
    int MaterialCount);

public sealed record CourseDetailDto(
    Guid Id,
    Guid TrackId,
    string TrackName,
    string Code,
    string Title,
    string Description,
    decimal CreditHours,
    int EstimatedMinutes,
    byte AcademicYear,
    byte Semester,
    bool IsEnrolled,
    IReadOnlyList<CourseInstructorDto> Instructors,
    IReadOnlyList<ChapterDto> Chapters);

public sealed record CourseFilterQuery : PagedQuery
{
    public string? Code { get; init; }
    public string? Title { get; init; }
    public Guid? TrackId { get; init; }
    public byte? AcademicYear { get; init; }
    public byte? Semester { get; init; }
}

public sealed record UpsertCourseRequest(
    Guid TrackId,
    string Code,
    string Title,
    string Description,
    decimal CreditHours,
    int EstimatedMinutes,
    byte AcademicYear,
    byte Semester,
    IReadOnlyList<Guid>? InstructorIds = null);

public sealed record AssignInstructorsRequest(IReadOnlyList<Guid> InstructorIds);

public sealed record CreateChapterRequest(Guid CourseId, int Number, string Title);
public sealed record UpdateChapterRequest(int Number, string Title);

public sealed record EnrollmentDto(
    Guid Id,
    Guid StudentId,
    string StudentName,
    Guid CourseId,
    string CourseCode,
    string CourseTitle,
    string TrackName,
    DateTime EnrollmentDateUtc,
    bool IsActive);

public sealed record EnrollCourseRequest(Guid CourseId, Guid? StudentId = null);

public interface IEnrollmentQueryService
{
    Task<bool> IsStudentEnrolledAsync(Guid studentId, Guid courseId, CancellationToken ct = default);
    Task<bool> IsStudentInTrackAsync(Guid studentId, Guid trackId, CancellationToken ct = default);
}

public interface ICourseAuthorizationService
{
    Task EnsureCanManageCourseAsync(Guid courseId, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<bool> IsInstructorAssignedAsync(Guid courseId, Guid instructorId, CancellationToken ct = default);
}

public interface IAcademicService
{
    Task<PagedResult<TrackSummaryDto>> GetTracksAsync(PagedQuery query, CancellationToken ct = default);
    Task<TrackDetailDto> GetTrackByIdAsync(Guid id, Guid? studentId, CancellationToken ct = default);
    Task<TrackDetailDto> CreateTrackAsync(UpsertTrackRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default);
    Task<TrackDetailDto> UpdateTrackAsync(Guid id, UpsertTrackRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default);
    Task DeleteTrackAsync(Guid id, Guid actorUserId, string? ipAddress, CancellationToken ct = default);
    Task<IReadOnlyList<StudentTrackProgressDto>> GetMyTracksAsync(Guid studentId, CancellationToken ct = default);
    Task<IReadOnlyList<StudentTrackProgressDto>> UpdateMyTracksAsync(Guid studentId, UpdateStudentTracksRequest request, CancellationToken ct = default);

    Task<PagedResult<CourseSummaryDto>> GetCoursesAsync(CourseFilterQuery query, Guid? currentStudentId, CancellationToken ct = default);
    Task<CourseDetailDto> GetCourseByIdAsync(Guid id, Guid? currentStudentId, CancellationToken ct = default);
    Task<CourseDetailDto> CreateCourseAsync(UpsertCourseRequest request, Guid actorUserId, string actorRole, string? ipAddress, CancellationToken ct = default);
    Task<CourseDetailDto> UpdateCourseAsync(Guid id, UpsertCourseRequest request, Guid actorUserId, string actorRole, string? ipAddress, CancellationToken ct = default);
    Task DeleteCourseAsync(Guid id, Guid actorUserId, string? ipAddress, CancellationToken ct = default);
    Task<CourseDetailDto> AssignInstructorsAsync(Guid courseId, AssignInstructorsRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default);

    Task<IReadOnlyList<ChapterDto>> GetCourseChaptersAsync(Guid courseId, CancellationToken ct = default);
    Task<ChapterDto> CreateChapterAsync(CreateChapterRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<ChapterDto> UpdateChapterAsync(Guid chapterId, UpdateChapterRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task DeleteChapterAsync(Guid chapterId, Guid actorUserId, string actorRole, CancellationToken ct = default);

    Task<PagedResult<EnrollmentDto>> GetMyEnrollmentsAsync(Guid studentId, Guid? trackId, PagedQuery query, CancellationToken ct = default);
    Task<PagedResult<EnrollmentDto>> GetEnrollmentsAsync(Guid? courseId, Guid? studentId, bool? isActive, PagedQuery query, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<EnrollmentDto> EnrollAsync(EnrollCourseRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task UnenrollAsync(Guid enrollmentId, Guid actorUserId, string actorRole, CancellationToken ct = default);
}

public sealed class UpsertTrackRequestValidator : AbstractValidator<UpsertTrackRequest>
{
    public UpsertTrackRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.CategoryLabel).NotEmpty().MaximumLength(50);
    }
}

public sealed class UpsertCourseRequestValidator : AbstractValidator<UpsertCourseRequest>
{
    public UpsertCourseRequestValidator()
    {
        RuleFor(x => x.TrackId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(30);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.CreditHours).GreaterThan(0);
        RuleFor(x => x.EstimatedMinutes).GreaterThanOrEqualTo(0);
        RuleFor(x => x.AcademicYear).InclusiveBetween((byte)1, (byte)5);
        RuleFor(x => x.Semester).InclusiveBetween((byte)1, (byte)2);
    }
}

public sealed class CreateChapterRequestValidator : AbstractValidator<CreateChapterRequest>
{
    public CreateChapterRequestValidator()
    {
        RuleFor(x => x.CourseId).NotEmpty();
        RuleFor(x => x.Number).GreaterThanOrEqualTo(1);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
    }
}
