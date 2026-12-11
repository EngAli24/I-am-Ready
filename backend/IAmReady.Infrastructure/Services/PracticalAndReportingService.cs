using System.Data;
using FluentValidation;
using IAmReady.Application.Common.Interfaces;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Common.Options;
using IAmReady.Application.Features.Academic;
using IAmReady.Application.Features.Assessment;
using IAmReady.Application.Features.Commercial;
using IAmReady.Application.Features.Content;
using IAmReady.Application.Features.Practical;
using IAmReady.Domain.Common;
using IAmReady.Domain.Entities.Engagement;
using IAmReady.Domain.Entities.Practical;
using IAmReady.Domain.Enums;
using IAmReady.Domain.Events;
using IAmReady.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IAmReady.Infrastructure.Services;

public sealed class PracticalAndReportingService : IPracticalAndReportingService
{
    private static readonly string[] AllowedCodeExtensions =
        [".cs", ".ts", ".tsx", ".js", ".jsx", ".py", ".java", ".cpp", ".c", ".h", ".txt", ".md", ".zip"];

    private readonly AppDbContext _db;
    private readonly IUnitOfWork _uow;
    private readonly IDateTimeProvider _clock;
    private readonly ILocalFileStorageAdapter _storage;
    private readonly StorageOptions _storageOptions;
    private readonly ICourseAuthorizationService _courseAuth;
    private readonly IEnrollmentQueryService _enrollmentQuery;
    private readonly IAcademicService _academicService;
    private readonly IProgressService _progressService;
    private readonly ICommercialService _commercialService;
    private readonly IDomainEventDispatcher _events;
    private readonly IValidator<UpsertExerciseRequest> _exerciseValidator;
    private readonly IValidator<CreateReviewRequest> _reviewValidator;

    public PracticalAndReportingService(
        AppDbContext db,
        IUnitOfWork uow,
        IDateTimeProvider clock,
        ILocalFileStorageAdapter storage,
        IOptions<StorageOptions> storageOptions,
        ICourseAuthorizationService courseAuth,
        IEnrollmentQueryService enrollmentQuery,
        IAcademicService academicService,
        IProgressService progressService,
        ICommercialService commercialService,
        IDomainEventDispatcher events,
        IValidator<UpsertExerciseRequest> exerciseValidator,
        IValidator<CreateReviewRequest> reviewValidator)
    {
        _db = db;
        _uow = uow;
        _clock = clock;
        _storage = storage;
        _storageOptions = storageOptions.Value;
        _courseAuth = courseAuth;
        _enrollmentQuery = enrollmentQuery;
        _academicService = academicService;
        _progressService = progressService;
        _commercialService = commercialService;
        _events = events;
        _exerciseValidator = exerciseValidator;
        _reviewValidator = reviewValidator;
    }

    public async Task<PagedResult<ExerciseDto>> GetExercisesAsync(
        Guid? courseId, string? search, PagedQuery query, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var q = _db.Exercises.AsNoTracking().Include(e => e.Course).AsQueryable();
        if (actorRole == UserRole.Student.ToString())
        {
            if (courseId.HasValue && !await _enrollmentQuery.IsStudentEnrolledAsync(actorUserId, courseId.Value, ct))
                throw new ForbiddenException("You must be enrolled in this course to view its exercises.");

            var enrolledCourses = _db.Enrollments
                .Where(e => e.StudentId == actorUserId && e.IsActive)
                .Select(e => e.CourseId);
            q = q.Where(e => enrolledCourses.Contains(e.CourseId));
        }
        else if (actorRole == UserRole.Instructor.ToString())
        {
            if (courseId.HasValue)
                await _courseAuth.EnsureCanManageCourseAsync(courseId.Value, actorUserId, actorRole, ct);

            var assignedCourses = _db.CourseInstructors
                .Where(ci => ci.InstructorId == actorUserId)
                .Select(ci => ci.CourseId);
            q = q.Where(e => assignedCourses.Contains(e.CourseId));
        }

        if (courseId.HasValue) q = q.Where(e => e.CourseId == courseId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            q = q.Where(e => e.Title.ToLower().Contains(term) || e.Course.Code.ToLower().Contains(term));
        }

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(e => e.CreatedAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(e => new ExerciseDto(
                e.Id, e.CourseId, e.Course.Code, e.Course.Title, e.CreatedByUserId,
                e.Title, e.Description, e.Requirements, e.DefaultLanguage, e.StarterCode,
                _db.Submissions.Count(s => s.ExerciseId == e.Id),
                e.CreatedAtUtc))
            .ToListAsync(ct);

        return new PagedResult<ExerciseDto>(items, query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public async Task<ExerciseDto> GetExerciseByIdAsync(Guid id, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var e = await _db.Exercises.AsNoTracking().Include(x => x.Course).FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException("Exercise", id);

        if (actorRole == UserRole.Student.ToString())
        {
            if (!await _enrollmentQuery.IsStudentEnrolledAsync(actorUserId, e.CourseId, ct))
                throw new ForbiddenException("You must be enrolled in this course to view this exercise.");
        }
        else if (actorRole == UserRole.Instructor.ToString())
        {
            await _courseAuth.EnsureCanManageCourseAsync(e.CourseId, actorUserId, actorRole, ct);
        }

        var count = await _db.Submissions.CountAsync(s => s.ExerciseId == id, ct);
        return new ExerciseDto(
            e.Id, e.CourseId, e.Course.Code, e.Course.Title, e.CreatedByUserId,
            e.Title, e.Description, e.Requirements, e.DefaultLanguage, e.StarterCode, count, e.CreatedAtUtc);
    }

    public async Task<ExerciseDto> CreateExerciseAsync(UpsertExerciseRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        await _exerciseValidator.ValidateAndThrowAsync(request, ct);
        if (!await _db.Courses.AnyAsync(c => c.Id == request.CourseId, ct))
            throw new NotFoundException("Course", request.CourseId);
        await _courseAuth.EnsureCanManageCourseAsync(request.CourseId, actorUserId, actorRole, ct);

        var exercise = new Exercise
        {
            CourseId = request.CourseId,
            CreatedByUserId = actorUserId,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Requirements = request.Requirements.Trim(),
            DefaultLanguage = request.DefaultLanguage.Trim(),
            StarterCode = request.StarterCode,
            CreatedAtUtc = _clock.UtcNow
        };
        _db.Exercises.Add(exercise);
        await _db.SaveChangesAsync(ct);
        return await GetExerciseByIdAsync(exercise.Id, actorUserId, actorRole, ct);
    }

    public async Task<ExerciseDto> UpdateExerciseAsync(Guid id, UpsertExerciseRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        await _exerciseValidator.ValidateAndThrowAsync(request, ct);
        var exercise = await _db.Exercises.FirstOrDefaultAsync(e => e.Id == id, ct)
                       ?? throw new NotFoundException("Exercise", id);
        await _courseAuth.EnsureCanManageCourseAsync(exercise.CourseId, actorUserId, actorRole, ct);
        if (request.CourseId != exercise.CourseId)
        {
            if (!await _db.Courses.AnyAsync(c => c.Id == request.CourseId, ct))
                throw new NotFoundException("Course", request.CourseId);
            await _courseAuth.EnsureCanManageCourseAsync(request.CourseId, actorUserId, actorRole, ct);
            exercise.CourseId = request.CourseId;
        }

        exercise.Title = request.Title.Trim();
        exercise.Description = request.Description.Trim();
        exercise.Requirements = request.Requirements.Trim();
        exercise.DefaultLanguage = request.DefaultLanguage.Trim();
        exercise.StarterCode = request.StarterCode;
        await _db.SaveChangesAsync(ct);
        return await GetExerciseByIdAsync(id, actorUserId, actorRole, ct);
    }

    public async Task DeleteExerciseAsync(Guid id, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var exercise = await _db.Exercises.FirstOrDefaultAsync(e => e.Id == id, ct)
                       ?? throw new NotFoundException("Exercise", id);
        await _courseAuth.EnsureCanManageCourseAsync(exercise.CourseId, actorUserId, actorRole, ct);

        if (await _db.Submissions.AnyAsync(s => s.ExerciseId == id, ct))
            throw new ConflictException("Cannot delete an exercise that already has student submissions.");

        _db.Exercises.Remove(exercise);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<SubmissionDetailDto> CreateSubmissionAsync(
        Guid studentId, Guid exerciseId, string language, string? sourceCode,
        Stream? fileStream, string? fileName, string? notes, CancellationToken ct = default, string? fileContentType = null)
    {
        if (string.IsNullOrWhiteSpace(language))
            throw new DomainValidationException("Programming language is required.");
        if (language.Trim().Length > 40)
            throw new DomainValidationException("Programming language cannot exceed 40 characters.");
        if (!string.IsNullOrWhiteSpace(notes) && notes.Trim().Length > 2000)
            throw new DomainValidationException("Notes cannot exceed 2000 characters.");
        if (!string.IsNullOrWhiteSpace(sourceCode) && sourceCode.Length > 200_000)
            throw new DomainValidationException("Source code cannot exceed 200,000 characters.");

        var hasFile = fileStream is not null && !string.IsNullOrWhiteSpace(fileName);
        if (string.IsNullOrWhiteSpace(sourceCode) && !hasFile)
            throw new DomainValidationException("Either source code or a source file upload is required.");

        var exercise = await _db.Exercises.AsNoTracking().FirstOrDefaultAsync(e => e.Id == exerciseId, ct)
                       ?? throw new NotFoundException("Exercise", exerciseId);

        if (!await _enrollmentQuery.IsStudentEnrolledAsync(studentId, exercise.CourseId, ct))
            throw new ForbiddenException("You must be enrolled in this course to submit an exercise.");

        string? storedPath = null;
        string? sanitizedOriginal = null;
        if (hasFile)
        {
            var stored = await _storage.SaveFileAsync(
                fileStream!, fileName!, "submissions", AllowedCodeExtensions, _storageOptions.MaxSubmissionFileSizeBytes, fileContentType, ct);
            storedPath = stored.StorageKey;
            sanitizedOriginal = stored.SanitizedFileName;
        }

        Guid submissionId = Guid.Empty;
        try
        {
            submissionId = await _uow.ExecuteInTransactionAsync(async token =>
            {
                if (_db.Database.IsSqlServer())
                {
                    var lockResource = $"submission:{studentId:N}:{exerciseId:N}";
                    var resultParam = new SqlParameter("@Result", SqlDbType.Int) { Direction = ParameterDirection.Output };
                    await _db.Database.ExecuteSqlRawAsync(
                        "EXEC @Result = sp_getapplock @Resource = @p0, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;",
                        [new SqlParameter("@p0", lockResource), resultParam],
                        token);
                    var lockCode = resultParam.Value is int i ? i : -999;
                    if (lockCode < 0)
                        throw new ConflictException("Could not acquire submission lock due to concurrent requests. Please retry.");
                }

                var maxAttempt = await _db.Submissions
                    .Where(s => s.StudentId == studentId && s.ExerciseId == exerciseId)
                    .Select(s => (int?)s.AttemptNumber)
                    .MaxAsync(token) ?? 0;

                var submission = new Submission
                {
                    StudentId = studentId,
                    CourseId = exercise.CourseId,
                    ExerciseId = exercise.Id,
                    ExerciseTitle = exercise.Title,
                    Language = language.Trim(),
                    SourceCode = string.IsNullOrWhiteSpace(sourceCode) ? null : sourceCode,
                    FilePath = storedPath,
                    OriginalFileName = sanitizedOriginal,
                    Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
                    Status = SubmissionStatus.Submitted,
                    AttemptNumber = maxAttempt + 1,
                    SubmittedAtUtc = _clock.UtcNow
                };
                _db.Submissions.Add(submission);

                var profile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.StudentId == studentId, token);
                profile?.RecordLearningActivity(_clock.TodayUtc);

                return submission.Id;
            }, ct);
        }
        catch
        {
            if (!string.IsNullOrWhiteSpace(storedPath))
            {
                try { await _storage.DeleteIfExistsAsync(storedPath, CancellationToken.None); } catch { /* ignore cleanup error */ }
            }
            throw;
        }

        return await GetSubmissionByIdAsync(submissionId, studentId, UserRole.Student.ToString(), ct);
    }

    public Task<PagedResult<SubmissionSummaryDto>> GetMySubmissionsAsync(
        Guid studentId, Guid? courseId, Guid? exerciseId, SubmissionStatus? status, PagedQuery query, CancellationToken ct = default) =>
        QuerySubmissionsAsync(studentId, courseId, exerciseId, status, null, query, ct);

    public async Task<PagedResult<SubmissionSummaryDto>> GetSubmissionsForReviewAsync(
        Guid actorUserId, string actorRole, Guid? courseId, SubmissionStatus? status, Guid? studentId, PagedQuery query, CancellationToken ct = default)
    {
        Guid? instructorFilter = actorRole == UserRole.Instructor.ToString() ? actorUserId : null;
        return await QuerySubmissionsAsync(studentId, courseId, null, status, instructorFilter, query, ct);
    }

    private async Task<PagedResult<SubmissionSummaryDto>> QuerySubmissionsAsync(
        Guid? studentId, Guid? courseId, Guid? exerciseId, SubmissionStatus? status, Guid? instructorId, PagedQuery query, CancellationToken ct)
    {
        var q = from s in _db.Submissions.AsNoTracking().Include(x => x.Course)
                join u in _db.Users.AsNoTracking() on s.StudentId equals u.Id
                select new { Sub = s, StudentName = u.FirstName + " " + u.LastName };

        if (studentId.HasValue) q = q.Where(x => x.Sub.StudentId == studentId.Value);
        if (courseId.HasValue) q = q.Where(x => x.Sub.CourseId == courseId.Value);
        if (exerciseId.HasValue) q = q.Where(x => x.Sub.ExerciseId == exerciseId.Value);
        if (status.HasValue) q = q.Where(x => x.Sub.Status == status.Value);
        if (instructorId.HasValue)
        {
            var assigned = _db.CourseInstructors.Where(ci => ci.InstructorId == instructorId.Value).Select(ci => ci.CourseId);
            q = q.Where(x => assigned.Contains(x.Sub.CourseId));
        }

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.Sub.SubmittedAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => new SubmissionSummaryDto(
                x.Sub.Id, x.Sub.StudentId, x.StudentName,
                x.Sub.CourseId, x.Sub.Course.Code,
                x.Sub.ExerciseId, x.Sub.ExerciseTitle, x.Sub.Language,
                x.Sub.Status, x.Sub.AttemptNumber,
                _db.SubmissionReviews.Where(r => r.SubmissionId == x.Sub.Id)
                    .OrderByDescending(r => r.ReviewDateUtc).Select(r => (decimal?)r.Score).FirstOrDefault(),
                x.Sub.SubmittedAtUtc))
            .ToListAsync(ct);

        return new PagedResult<SubmissionSummaryDto>(items, query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public async Task<SubmissionDetailDto> GetSubmissionByIdAsync(Guid submissionId, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var s = await _db.Submissions.AsNoTracking()
            .Include(x => x.Course)
            .FirstOrDefaultAsync(x => x.Id == submissionId, ct)
            ?? throw new NotFoundException("Submission", submissionId);

        if (actorRole == UserRole.Student.ToString() && s.StudentId != actorUserId)
            throw new ForbiddenException("You can only view your own submissions.");
        if (actorRole == UserRole.Instructor.ToString())
            await _courseAuth.EnsureCanManageCourseAsync(s.CourseId, actorUserId, actorRole, ct);

        var student = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == s.StudentId, ct);
        var reviews = await GetReviewsForSubmissionInternalAsync(submissionId, ct);

        return new SubmissionDetailDto(
            s.Id, s.StudentId, $"{student.FirstName} {student.LastName}",
            s.CourseId, s.Course.Code, s.ExerciseId, s.ExerciseTitle, s.Language,
            s.SourceCode, s.OriginalFileName, !string.IsNullOrWhiteSpace(s.FilePath),
            s.Notes, s.Status, s.AttemptNumber, s.SubmittedAtUtc, reviews);
    }

    public async Task<(Stream Stream, string ContentType, string FileName)> GetSubmissionFileAsync(
        Guid submissionId, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var s = await _db.Submissions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == submissionId, ct)
                ?? throw new NotFoundException("Submission", submissionId);

        if (actorRole == UserRole.Student.ToString() && s.StudentId != actorUserId)
            throw new ForbiddenException("You can only download your own submission files.");
        if (actorRole == UserRole.Instructor.ToString())
            await _courseAuth.EnsureCanManageCourseAsync(s.CourseId, actorUserId, actorRole, ct);

        if (string.IsNullOrWhiteSpace(s.FilePath))
            throw new NotFoundException("No source file uploaded for this submission.");

        var stream = await _storage.OpenReadAsync(s.FilePath, ct);
        var fileName = s.OriginalFileName ?? $"submission-{s.AttemptNumber}.txt";
        var contentType = Path.GetExtension(fileName).Equals(".zip", StringComparison.OrdinalIgnoreCase)
            ? "application/zip"
            : "text/plain; charset=utf-8";
        return (stream, contentType, fileName);
    }

    public async Task<SubmissionDetailDto> StartSubmissionReviewAsync(Guid submissionId, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var s = await _db.Submissions.FirstOrDefaultAsync(x => x.Id == submissionId, ct)
                ?? throw new NotFoundException("Submission", submissionId);
        await _courseAuth.EnsureCanManageCourseAsync(s.CourseId, actorUserId, actorRole, ct);

        s.StartReview();
        await _db.SaveChangesAsync(ct);
        return await GetSubmissionByIdAsync(submissionId, actorUserId, actorRole, ct);
    }

    public async Task<SubmissionReviewDto> CreateReviewAsync(CreateReviewRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        await _reviewValidator.ValidateAndThrowAsync(request, ct);
        var now = _clock.UtcNow;
        Guid reviewId = Guid.Empty;
        SubmissionReviewedEvent? reviewedEvent = null;

        await _uow.ExecuteInTransactionAsync(async token =>
        {
            var submission = await _db.Submissions.FirstOrDefaultAsync(s => s.Id == request.SubmissionId, token)
                             ?? throw new NotFoundException("Submission", request.SubmissionId);
            await _courseAuth.EnsureCanManageCourseAsync(submission.CourseId, actorUserId, actorRole, token);

            submission.ApplyReviewResult(request.ResultStatus);

            var review = new SubmissionReview
            {
                SubmissionId = submission.Id,
                InstructorId = actorUserId,
                Score = Math.Round(request.Score, 2),
                Comments = request.Comments.Trim(),
                ResultStatus = request.ResultStatus,
                ReviewDateUtc = now
            };
            _db.SubmissionReviews.Add(review);
            reviewId = review.Id;

            _db.Notifications.Add(new Notification
            {
                UserId = submission.StudentId,
                Type = "Review",
                Title = $"Exercise reviewed: {submission.ExerciseTitle}",
                Body = $"Status: {request.ResultStatus} · Score: {review.Score:F1}%. {review.Comments}",
                CreatedAtUtc = now
            });

            reviewedEvent = new SubmissionReviewedEvent(
                submission.Id, review.Id, submission.StudentId, actorUserId,
                submission.ExerciseTitle, review.Score, request.ResultStatus.ToString(), now);
        }, ct);

        if (reviewedEvent is not null)
            await _events.DispatchAsync(reviewedEvent, ct);

        var instructor = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == actorUserId, ct);
        var saved = await _db.SubmissionReviews.AsNoTracking().FirstAsync(r => r.Id == reviewId, ct);
        return new SubmissionReviewDto(
            saved.Id, saved.SubmissionId, saved.InstructorId,
            $"{instructor.FirstName} {instructor.LastName}", saved.Score, saved.Comments, saved.ResultStatus, saved.ReviewDateUtc);
    }

    public async Task<IReadOnlyList<SubmissionReviewDto>> GetReviewsForSubmissionAsync(Guid submissionId, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var s = await _db.Submissions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == submissionId, ct)
                ?? throw new NotFoundException("Submission", submissionId);

        if (actorRole == UserRole.Student.ToString() && s.StudentId != actorUserId)
            throw new ForbiddenException("You can only view reviews on your own submissions.");
        if (actorRole == UserRole.Instructor.ToString())
            await _courseAuth.EnsureCanManageCourseAsync(s.CourseId, actorUserId, actorRole, ct);

        return await GetReviewsForSubmissionInternalAsync(submissionId, ct);
    }

    private async Task<IReadOnlyList<SubmissionReviewDto>> GetReviewsForSubmissionInternalAsync(Guid submissionId, CancellationToken ct)
    {
        return await (from r in _db.SubmissionReviews.AsNoTracking()
                      join u in _db.Users.AsNoTracking() on r.InstructorId equals u.Id
                      where r.SubmissionId == submissionId
                      orderby r.ReviewDateUtc descending
                      select new SubmissionReviewDto(
                          r.Id, r.SubmissionId, r.InstructorId, u.FirstName + " " + u.LastName,
                          r.Score, r.Comments, r.ResultStatus, r.ReviewDateUtc))
            .ToListAsync(ct);
    }

    public async Task<StudentDashboardDto> GetStudentDashboardAsync(Guid studentId, CancellationToken ct = default)
    {
        var profile = await _db.StudentProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.StudentId == studentId, ct);
        var activeTracks = await _academicService.GetMyTracksAsync(studentId, ct);

        var enrolledCourses = await _db.Enrollments.AsNoTracking()
            .Include(e => e.Course).ThenInclude(c => c.Track)
            .Where(e => e.StudentId == studentId && e.IsActive)
            .Select(e => e.Course)
            .ToListAsync(ct);

        var enrolledDtos = enrolledCourses.Select(c => new CourseSummaryDto(
            c.Id, c.TrackId, c.Track.Name, c.Code, c.Title, c.Description,
            c.CreditHours, c.EstimatedMinutes, c.AcademicYear, c.Semester,
            _db.Chapters.Count(ch => ch.CourseId == c.Id),
            _db.Enrollments.Count(e => e.CourseId == c.Id && e.IsActive),
            true)).ToList();

        decimal overallProgress = 0m;
        if (enrolledCourses.Count > 0)
        {
            var courseProgressList = new List<decimal>(enrolledCourses.Count);
            foreach (var c in enrolledCourses)
            {
                var cp = await _progressService.GetCourseProgressAsync(studentId, c.Id, ct);
                courseProgressList.Add(cp.OverallPercent);
            }
            overallProgress = Math.Round(courseProgressList.Average(), 1);
        }

        var completedMaterialsCount = await _db.StudentMaterials.AsNoTracking()
            .CountAsync(sm => sm.StudentId == studentId && sm.IsCompleted, ct);

        var enrolledIds = enrolledCourses.Select(c => c.Id).ToHashSet();
        var availableQuizzes = await _db.Quizzes.AsNoTracking()
            .Include(q => q.Course)
            .Where(q => q.IsPublished && enrolledIds.Contains(q.CourseId))
            .OrderByDescending(q => q.PublishDateUtc)
            .Take(8)
            .Select(q => new QuizSummaryDto(
                q.Id, q.CourseId, q.Course.Code, q.Course.Title, q.Title, q.Kind, q.Difficulty,
                q.TimeLimitMinutes, q.IsPublished, q.PublishDateUtc,
                _db.QuizQuestions.Count(qq => qq.QuizId == q.Id), q.CreatedAtUtc))
            .ToListAsync(ct);

        var recentAttempts = await _db.Attempts.AsNoTracking()
            .Include(a => a.Quiz).ThenInclude(q => q.Course)
            .Where(a => a.StudentId == studentId)
            .OrderByDescending(a => a.StartTimeUtc)
            .Take(6)
            .Select(a => new QuizAttemptSummaryDto(
                a.Id, a.QuizId, a.Quiz.Title, a.Quiz.Course.Code, a.Quiz.Kind,
                a.StartTimeUtc, a.SubmitTimeUtc, a.Score, a.Status))
            .ToListAsync(ct);

        var recentSubmissions = (await GetMySubmissionsAsync(studentId, null, null, null, new PagedQuery { Page = 1, PageSize = 6 }, ct)).Items;
        var currentSub = await _commercialService.GetCurrentSubscriptionAsync(studentId, ct);
        var unreadCount = await _db.Notifications.AsNoTracking().CountAsync(n => n.UserId == studentId && !n.IsRead, ct);

        var acceptedCount = await _db.Submissions.AsNoTracking().CountAsync(s => s.StudentId == studentId && s.Status == SubmissionStatus.Accepted, ct);
        var highQuizCount = await _db.Attempts.AsNoTracking().CountAsync(a => a.StudentId == studentId && a.Score >= 80m, ct);
        var streak = profile?.CurrentStreakDays ?? 0;

        var badges = new List<EarnedBadgeDto>
        {
            new("first_lesson", "First Step", "Completed your first learning material", completedMaterialsCount >= 1),
            new("first_deploy", "First Deploy", "Got a practical programming submission accepted", acceptedCount >= 1),
            new("quiz_ace", "Quiz Ace", "Scored 80% or higher on a quiz attempt", highQuizCount >= 1),
            new("streak_builder", "Streak Builder", "Seven days of consistent learning", streak >= 7)
        };

        return new StudentDashboardDto(
            overallProgress, activeTracks.Count, completedMaterialsCount, streak,
            activeTracks, enrolledDtos, availableQuizzes, recentAttempts, recentSubmissions,
            currentSub, unreadCount, badges);
    }

    public async Task<InstructorDashboardDto> GetInstructorDashboardAsync(Guid instructorId, CancellationToken ct = default)
    {
        var courseIds = await _db.CourseInstructors.AsNoTracking()
            .Where(ci => ci.InstructorId == instructorId)
            .Select(ci => ci.CourseId)
            .ToListAsync(ct);

        var myCourses = await _db.Courses.AsNoTracking()
            .Include(c => c.Track)
            .Where(c => courseIds.Contains(c.Id))
            .OrderBy(c => c.Code)
            .Select(c => new CourseSummaryDto(
                c.Id, c.TrackId, c.Track.Name, c.Code, c.Title, c.Description,
                c.CreditHours, c.EstimatedMinutes, c.AcademicYear, c.Semester,
                _db.Chapters.Count(ch => ch.CourseId == c.Id),
                _db.Enrollments.Count(e => e.CourseId == c.Id && e.IsActive),
                false))
            .ToListAsync(ct);

        var myMaterialsCount = await _db.Materials.AsNoTracking().CountAsync(m => m.UploadedByUserId == instructorId, ct);
        var myQuestionsCount = await _db.Questions.AsNoTracking().CountAsync(q => q.CreatedByUserId == instructorId, ct);
        var myQuizzesCount = await _db.Quizzes.AsNoTracking().CountAsync(q => q.CreatedByUserId == instructorId, ct);

        var pendingCount = await _db.Submissions.AsNoTracking()
            .CountAsync(s => courseIds.Contains(s.CourseId) &&
                             (s.Status == SubmissionStatus.Submitted || s.Status == SubmissionStatus.UnderReview), ct);

        var reviewedCount = await _db.SubmissionReviews.AsNoTracking()
            .CountAsync(r => r.InstructorId == instructorId, ct);

        var pendingQueue = await (from s in _db.Submissions.AsNoTracking().Include(x => x.Course)
                                  join u in _db.Users.AsNoTracking() on s.StudentId equals u.Id
                                  where courseIds.Contains(s.CourseId) &&
                                        (s.Status == SubmissionStatus.Submitted || s.Status == SubmissionStatus.UnderReview)
                                  orderby s.SubmittedAtUtc ascending
                                  select new SubmissionSummaryDto(
                                      s.Id, s.StudentId, u.FirstName + " " + u.LastName,
                                      s.CourseId, s.Course.Code, s.ExerciseId, s.ExerciseTitle,
                                      s.Language, s.Status, s.AttemptNumber, null, s.SubmittedAtUtc))
            .Take(10)
            .ToListAsync(ct);

        return new InstructorDashboardDto(
            myCourses, myMaterialsCount, myQuestionsCount, myQuizzesCount,
            pendingCount, reviewedCount, pendingQueue);
    }

    public async Task<AdminDashboardDto> GetAdminDashboardAsync(CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var studentRoleId = await _db.Roles.Where(r => r.Name == "Student").Select(r => r.Id).FirstOrDefaultAsync(ct);
        var instructorRoleId = await _db.Roles.Where(r => r.Name == "Instructor").Select(r => r.Id).FirstOrDefaultAsync(ct);

        var totalStudents = await _db.UserRoles.CountAsync(ur => ur.RoleId == studentRoleId, ct);
        var totalInstructors = await _db.UserRoles.CountAsync(ur => ur.RoleId == instructorRoleId, ct);
        var totalCourses = await _db.Courses.CountAsync(ct);
        var totalTracks = await _db.Tracks.CountAsync(ct);
        var totalMaterials = await _db.Materials.CountAsync(ct);
        var totalQuizzes = await _db.Quizzes.CountAsync(ct);
        var totalSubmissions = await _db.Submissions.CountAsync(ct);
        var activeSubs = await _db.Subscriptions.CountAsync(s => s.Status == SubscriptionStatus.Active && s.EndDateUtc > now, ct);
        var totalPayments = await _db.Payments.CountAsync(ct);
        var paidRevenue = await _db.Payments.Where(p => p.Status == PaymentStatus.Paid).SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;

        return new AdminDashboardDto(
            totalStudents, totalInstructors, totalCourses, totalTracks,
            totalMaterials, totalQuizzes, totalSubmissions, activeSubs, totalPayments, paidRevenue);
    }

    public async Task<AdminReportDto> GetAdminReportAsync(DateTime? fromUtc, DateTime? toUtc, Guid? trackId, CancellationToken ct = default)
    {
        var studentRoleId = await _db.Roles.Where(r => r.Name == "Student").Select(r => r.Id).FirstOrDefaultAsync(ct);
        var studentIds = _db.UserRoles.Where(ur => ur.RoleId == studentRoleId).Select(ur => ur.UserId);
        var totalStudents = await studentIds.CountAsync(ct);
        var activeStudents = await _db.Users.CountAsync(u => studentIds.Contains(u.Id) && u.Status == UserStatus.Active, ct);

        var courseQ = _db.Courses.AsNoTracking().AsQueryable();
        if (trackId.HasValue) courseQ = courseQ.Where(c => c.TrackId == trackId.Value);

        var enrollments = (await courseQ
            .Select(c => new CourseEnrollmentReportItem(
                c.Id, c.Code, c.Title,
                _db.Enrollments.Count(e => e.CourseId == c.Id && e.IsActive)))
            .ToListAsync(ct))
            .OrderByDescending(x => x.ActiveEnrollments)
            .ToList();

        var attemptsQ = _db.Attempts.AsNoTracking()
            .Include(a => a.Quiz).ThenInclude(q => q.Course)
            .Where(a => a.Status != AttemptStatus.InProgress);
        if (trackId.HasValue) attemptsQ = attemptsQ.Where(a => a.Quiz.Course.TrackId == trackId.Value);
        if (fromUtc.HasValue) attemptsQ = attemptsQ.Where(a => a.StartTimeUtc >= fromUtc.Value);
        if (toUtc.HasValue) attemptsQ = attemptsQ.Where(a => a.StartTimeUtc <= toUtc.Value);

        var quizPerf = (await attemptsQ
            .GroupBy(a => new { a.QuizId, a.Quiz.Title })
            .Select(g => new { g.Key.QuizId, g.Key.Title, Count = g.Count(), Avg = g.Average(x => x.Score ?? 0m) })
            .ToListAsync(ct))
            .Select(g => new QuizPerformanceReportItem(g.QuizId, g.Title, g.Count, Math.Round(g.Avg, 2)))
            .ToList();

        var submissionsQ = _db.Submissions.AsNoTracking().Include(s => s.Course).AsQueryable();
        if (trackId.HasValue) submissionsQ = submissionsQ.Where(s => s.Course.TrackId == trackId.Value);
        if (fromUtc.HasValue) submissionsQ = submissionsQ.Where(s => s.SubmittedAtUtc >= fromUtc.Value);
        if (toUtc.HasValue) submissionsQ = submissionsQ.Where(s => s.SubmittedAtUtc <= toUtc.Value);

        var subStats = (await submissionsQ
            .GroupBy(s => s.Status)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToListAsync(ct))
            .Select(g => new StatusCountItem(g.Key.ToString(), g.Count))
            .ToList();

        var subsQ = _db.Subscriptions.AsNoTracking().AsQueryable();
        if (fromUtc.HasValue) subsQ = subsQ.Where(s => s.CreatedAtUtc >= fromUtc.Value);
        if (toUtc.HasValue) subsQ = subsQ.Where(s => s.CreatedAtUtc <= toUtc.Value);

        var subscriptionStats = (await subsQ
            .GroupBy(s => s.Status)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToListAsync(ct))
            .Select(g => new StatusCountItem(g.Key.ToString(), g.Count))
            .ToList();

        var paymentsQ = _db.Payments.AsNoTracking().AsQueryable();
        if (fromUtc.HasValue) paymentsQ = paymentsQ.Where(p => p.CreatedAtUtc >= fromUtc.Value);
        if (toUtc.HasValue) paymentsQ = paymentsQ.Where(p => p.CreatedAtUtc <= toUtc.Value);

        var paymentStats = (await paymentsQ
            .GroupBy(p => p.Status)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToListAsync(ct))
            .Select(g => new StatusCountItem(g.Key.ToString(), g.Count))
            .ToList();

        var revenue = await paymentsQ.Where(p => p.Status == PaymentStatus.Paid).SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;

        return new AdminReportDto(
            totalStudents, activeStudents, enrollments, quizPerf, subStats, subscriptionStats, paymentStats, revenue);
    }

    public async Task<InstructorReportDto> GetInstructorReportAsync(Guid actorUserId, string actorRole, Guid? courseId, CancellationToken ct = default)
    {
        var assignedCourses = actorRole == UserRole.Admin.ToString()
            ? await _db.Courses.AsNoTracking().Select(c => c.Id).ToListAsync(ct)
            : await _db.CourseInstructors.AsNoTracking().Where(ci => ci.InstructorId == actorUserId).Select(ci => ci.CourseId).ToListAsync(ct);

        if (courseId.HasValue)
        {
            if (actorRole != UserRole.Admin.ToString() && !assignedCourses.Contains(courseId.Value))
                throw new ForbiddenException("You are not assigned to this course.");
            assignedCourses = [courseId.Value];
        }

        var studentPerf = await (from e in _db.Enrollments.AsNoTracking().Include(x => x.Course)
                                 join u in _db.Users.AsNoTracking() on e.StudentId equals u.Id
                                 where e.IsActive && assignedCourses.Contains(e.CourseId)
                                 select new InstructorStudentPerformanceItem(
                                     e.StudentId,
                                     u.FirstName + " " + u.LastName,
                                     e.Course.Code,
                                     _db.Attempts.Count(a => a.StudentId == e.StudentId && a.Quiz.CourseId == e.CourseId && a.Status != AttemptStatus.InProgress),
                                     _db.Attempts.Where(a => a.StudentId == e.StudentId && a.Quiz.CourseId == e.CourseId && a.Score != null)
                                         .Average(a => (decimal?)a.Score),
                                     _db.Submissions.Count(s => s.StudentId == e.StudentId && s.CourseId == e.CourseId && s.Status == SubmissionStatus.Accepted)))
            .ToListAsync(ct);

        var quizResults = (await _db.Attempts.AsNoTracking()
            .Include(a => a.Quiz)
            .Where(a => assignedCourses.Contains(a.Quiz.CourseId) && a.Status != AttemptStatus.InProgress)
            .GroupBy(a => new { a.QuizId, a.Quiz.Title })
            .Select(g => new { g.Key.QuizId, g.Key.Title, Count = g.Count(), Avg = g.Average(x => x.Score ?? 0m) })
            .ToListAsync(ct))
            .Select(g => new QuizPerformanceReportItem(g.QuizId, g.Title, g.Count, Math.Round(g.Avg, 2)))
            .ToList();

        var subBreakdown = (await _db.Submissions.AsNoTracking()
            .Where(s => assignedCourses.Contains(s.CourseId))
            .GroupBy(s => s.Status)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToListAsync(ct))
            .Select(g => new StatusCountItem(g.Key.ToString(), g.Count))
            .ToList();

        var reviews = await (from r in _db.SubmissionReviews.AsNoTracking().Include(x => x.Submission)
                             join u in _db.Users.AsNoTracking() on r.InstructorId equals u.Id
                             where assignedCourses.Contains(r.Submission.CourseId)
                             orderby r.ReviewDateUtc descending
                             select new SubmissionReviewDto(
                                 r.Id, r.SubmissionId, r.InstructorId, u.FirstName + " " + u.LastName,
                                 r.Score, r.Comments, r.ResultStatus, r.ReviewDateUtc))
            .Take(30)
            .ToListAsync(ct);

        return new InstructorReportDto(studentPerf, quizResults, subBreakdown, reviews);
    }

    public async Task<StudentReportDto> GetStudentReportAsync(Guid studentId, CancellationToken ct = default)
    {
        var enrolledCourseIds = await _db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == studentId && e.IsActive)
            .Select(e => e.CourseId)
            .ToListAsync(ct);

        var progress = new List<CourseProgressDto>(enrolledCourseIds.Count);
        foreach (var cid in enrolledCourseIds)
            progress.Add(await _progressService.GetCourseProgressAsync(studentId, cid, ct));

        var quizHistory = await _db.Attempts.AsNoTracking()
            .Include(a => a.Quiz).ThenInclude(q => q.Course)
            .Where(a => a.StudentId == studentId)
            .OrderByDescending(a => a.StartTimeUtc)
            .Select(a => new QuizAttemptSummaryDto(
                a.Id, a.QuizId, a.Quiz.Title, a.Quiz.Course.Code, a.Quiz.Kind,
                a.StartTimeUtc, a.SubmitTimeUtc, a.Score, a.Status))
            .ToListAsync(ct);

        var subHistory = (await GetMySubmissionsAsync(studentId, null, null, null, new PagedQuery { Page = 1, PageSize = 50 }, ct)).Items;

        return new StudentReportDto(progress, quizHistory, subHistory);
    }
}
