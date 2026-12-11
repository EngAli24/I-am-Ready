using System.Data;
using FluentValidation;
using IAmReady.Application.Common.Interfaces;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Features.Academic;
using IAmReady.Domain.Common;
using IAmReady.Domain.Entities.Academic;
using IAmReady.Domain.Enums;
using IAmReady.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IAmReady.Infrastructure.Services;

public sealed class AcademicService : IAcademicService, IEnrollmentQueryService, ICourseAuthorizationService
{
    private readonly AppDbContext _db;
    private readonly IUnitOfWork _uow;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditLogService _audit;
    private readonly ILocalFileStorageAdapter _storage;
    private readonly IValidator<UpsertTrackRequest> _trackValidator;
    private readonly IValidator<UpsertCourseRequest> _courseValidator;
    private readonly IValidator<CreateChapterRequest> _chapterValidator;

    public AcademicService(
        AppDbContext db,
        IUnitOfWork uow,
        IDateTimeProvider clock,
        IAuditLogService audit,
        ILocalFileStorageAdapter storage,
        IValidator<UpsertTrackRequest> trackValidator,
        IValidator<UpsertCourseRequest> courseValidator,
        IValidator<CreateChapterRequest> chapterValidator)
    {
        _db = db;
        _uow = uow;
        _clock = clock;
        _audit = audit;
        _storage = storage;
        _trackValidator = trackValidator;
        _courseValidator = courseValidator;
        _chapterValidator = chapterValidator;
    }

    public Task<bool> IsStudentEnrolledAsync(Guid studentId, Guid courseId, CancellationToken ct = default) =>
        _db.Enrollments.AsNoTracking()
            .AnyAsync(e => e.StudentId == studentId && e.CourseId == courseId && e.IsActive, ct);

    public Task<bool> IsStudentInTrackAsync(Guid studentId, Guid trackId, CancellationToken ct = default) =>
        _db.StudentTracks.AsNoTracking()
            .AnyAsync(st => st.StudentId == studentId && st.TrackId == trackId, ct);

    public Task<bool> IsInstructorAssignedAsync(Guid courseId, Guid instructorId, CancellationToken ct = default) =>
        _db.CourseInstructors.AsNoTracking()
            .AnyAsync(ci => ci.CourseId == courseId && ci.InstructorId == instructorId, ct);

    public async Task EnsureCanManageCourseAsync(Guid courseId, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        if (actorRole == UserRole.Admin.ToString())
            return;

        if (actorRole == UserRole.Instructor.ToString() && await IsInstructorAssignedAsync(courseId, actorUserId, ct))
            return;

        throw new ForbiddenException("You are not authorized to manage this course.");
    }

    public async Task<PagedResult<TrackSummaryDto>> GetTracksAsync(PagedQuery query, CancellationToken ct = default)
    {
        var q = _db.Tracks.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(t => t.Name.ToLower().Contains(term) || t.Description.ToLower().Contains(term));
        }

        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(t => t.Name)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(t => new TrackSummaryDto(
                t.Id, t.Name, t.Description, t.CategoryLabel,
                _db.Courses.Count(c => c.TrackId == t.Id),
                t.CreatedAtUtc))
            .ToListAsync(ct);

        return new PagedResult<TrackSummaryDto>(items, query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public async Task<TrackDetailDto> GetTrackByIdAsync(Guid id, Guid? studentId, CancellationToken ct = default)
    {
        var track = await _db.Tracks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct)
                    ?? throw new NotFoundException("Track", id);

        var enrolledIds = studentId.HasValue
            ? await _db.Enrollments.AsNoTracking()
                .Where(e => e.StudentId == studentId.Value && e.IsActive)
                .Select(e => e.CourseId)
                .ToListAsync(ct)
            : [];

        var enrolledSet = enrolledIds.ToHashSet();
        var courses = await _db.Courses.AsNoTracking()
            .Where(c => c.TrackId == id)
            .OrderBy(c => c.AcademicYear).ThenBy(c => c.Semester).ThenBy(c => c.Code)
            .Select(c => new CourseSummaryDto(
                c.Id, c.TrackId, track.Name, c.Code, c.Title, c.Description,
                c.CreditHours, c.EstimatedMinutes, c.AcademicYear, c.Semester,
                _db.Chapters.Count(ch => ch.CourseId == c.Id),
                _db.Enrollments.Count(e => e.CourseId == c.Id && e.IsActive),
                enrolledSet.Contains(c.Id)))
            .ToListAsync(ct);

        return new TrackDetailDto(track.Id, track.Name, track.Description, track.CategoryLabel, courses, track.CreatedAtUtc);
    }

    public async Task<TrackDetailDto> CreateTrackAsync(UpsertTrackRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        await _trackValidator.ValidateAndThrowAsync(request, ct);
        var name = request.Name.Trim();
        if (await _db.Tracks.AnyAsync(t => t.Name == name, ct))
            throw new ConflictException($"Track '{name}' already exists.");

        var track = new Track
        {
            Name = name,
            Description = request.Description.Trim(),
            CategoryLabel = request.CategoryLabel.Trim(),
            CreatedAtUtc = _clock.UtcNow
        };
        _db.Tracks.Add(track);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, "TrackCreated", "Track", track.Id.ToString(), new { track.Name }, ipAddress, ct);
        return await GetTrackByIdAsync(track.Id, null, ct);
    }

    public async Task<TrackDetailDto> UpdateTrackAsync(Guid id, UpsertTrackRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        await _trackValidator.ValidateAndThrowAsync(request, ct);
        var track = await _db.Tracks.FirstOrDefaultAsync(t => t.Id == id, ct)
                    ?? throw new NotFoundException("Track", id);
        var name = request.Name.Trim();
        if (await _db.Tracks.AnyAsync(t => t.Id != id && t.Name == name, ct))
            throw new ConflictException($"Track '{name}' already exists.");

        track.Name = name;
        track.Description = request.Description.Trim();
        track.CategoryLabel = request.CategoryLabel.Trim();
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, "TrackUpdated", "Track", id.ToString(), new { track.Name }, ipAddress, ct);
        return await GetTrackByIdAsync(id, null, ct);
    }

    public async Task DeleteTrackAsync(Guid id, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        var track = await _db.Tracks.FirstOrDefaultAsync(t => t.Id == id, ct)
                    ?? throw new NotFoundException("Track", id);
        if (await _db.Courses.AnyAsync(c => c.TrackId == id, ct))
            throw new ConflictException("Cannot delete track that still contains courses.");

        _db.Tracks.Remove(track);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, "TrackDeleted", "Track", id.ToString(), null, ipAddress, ct);
    }

    public async Task<IReadOnlyList<StudentTrackProgressDto>> GetMyTracksAsync(Guid studentId, CancellationToken ct = default)
    {
        var tracks = await _db.StudentTracks.AsNoTracking()
            .Include(st => st.Track)
            .Where(st => st.StudentId == studentId)
            .OrderBy(st => st.Track.Name)
            .ToListAsync(ct);

        if (tracks.Count == 0)
            return [];

        var trackIds = tracks.Select(t => t.TrackId).Distinct().ToList();

        // Batch load courses mapped to tracks (eliminates N+1 per-track queries)
        var trackCourses = await _db.Courses.AsNoTracking()
            .Where(c => trackIds.Contains(c.TrackId))
            .Select(c => new { c.Id, c.TrackId })
            .ToListAsync(ct);

        var allCourseIds = trackCourses.Select(c => c.Id).Distinct().ToList();
        var courseToTrack = trackCourses.ToDictionary(c => c.Id, c => c.TrackId);

        var matCounts = allCourseIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await _db.Materials.AsNoTracking()
                .Where(m => allCourseIds.Contains(m.CourseId) && m.Status == MaterialStatus.Approved)
                .GroupBy(m => m.CourseId)
                .Select(g => new { CourseId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CourseId, x => x.Count, ct);

        var compMatCounts = allCourseIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await _db.StudentMaterials.AsNoTracking()
                .Where(sm => sm.StudentId == studentId && sm.IsCompleted && sm.Material.Status == MaterialStatus.Approved && allCourseIds.Contains(sm.Material.CourseId))
                .GroupBy(sm => sm.Material.CourseId)
                .Select(g => new { CourseId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CourseId, x => x.Count, ct);

        var quizCounts = allCourseIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await _db.Quizzes.AsNoTracking()
                .Where(q => allCourseIds.Contains(q.CourseId) && q.IsPublished)
                .GroupBy(q => q.CourseId)
                .Select(g => new { CourseId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CourseId, x => x.Count, ct);

        var compQuizPairs = allCourseIds.Count == 0
            ? []
            : await _db.Attempts.AsNoTracking()
                .Where(a => a.StudentId == studentId &&
                            a.Status == AttemptStatus.Submitted &&
                            a.Quiz.IsPublished &&
                            allCourseIds.Contains(a.Quiz.CourseId))
                .Select(a => new { a.Quiz.CourseId, a.QuizId })
                .Distinct()
                .ToListAsync(ct);

        var exCounts = allCourseIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await _db.Exercises.AsNoTracking()
                .Where(e => allCourseIds.Contains(e.CourseId))
                .GroupBy(e => e.CourseId)
                .Select(g => new { CourseId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CourseId, x => x.Count, ct);

        var accExPairs = allCourseIds.Count == 0
            ? []
            : await _db.Submissions.AsNoTracking()
                .Where(s => s.StudentId == studentId && s.Status == SubmissionStatus.Accepted && allCourseIds.Contains(s.CourseId))
                .Select(s => new { s.CourseId, s.ExerciseId })
                .Distinct()
                .ToListAsync(ct);

        var result = new List<StudentTrackProgressDto>(tracks.Count);
        foreach (var st in tracks)
        {
            var tCourses = trackCourses.Where(c => c.TrackId == st.TrackId).Select(c => c.Id).ToHashSet();
            var totalActivities = tCourses.Sum(cid =>
                matCounts.GetValueOrDefault(cid) + quizCounts.GetValueOrDefault(cid) + exCounts.GetValueOrDefault(cid));
            var completedActivities =
                tCourses.Sum(cid => compMatCounts.GetValueOrDefault(cid)) +
                compQuizPairs.Count(p => tCourses.Contains(p.CourseId)) +
                accExPairs.Count(p => tCourses.Contains(p.CourseId));

            var pct = totalActivities == 0 ? 0m : Math.Round((decimal)completedActivities / totalActivities * 100m, 1);

            result.Add(new StudentTrackProgressDto(
                st.TrackId, st.Track.Name, st.Track.CategoryLabel,
                completedActivities, totalActivities, pct, st.JoinedAtUtc));
        }

        return result;
    }

    public async Task<IReadOnlyList<StudentTrackProgressDto>> UpdateMyTracksAsync(Guid studentId, UpdateStudentTracksRequest request, CancellationToken ct = default)
    {
        var distinctTrackIds = request.TrackIds.Distinct().ToList();
        var validCount = await _db.Tracks.CountAsync(t => distinctTrackIds.Contains(t.Id), ct);
        if (validCount != distinctTrackIds.Count)
            throw new DomainValidationException("One or more selected tracks do not exist.");

        var existing = await _db.StudentTracks.Where(st => st.StudentId == studentId).ToListAsync(ct);
        var toRemove = existing.Where(e => !distinctTrackIds.Contains(e.TrackId)).ToList();
        var existingIds = existing.Select(e => e.TrackId).ToHashSet();
        var toAdd = distinctTrackIds.Where(id => !existingIds.Contains(id))
            .Select(id => new StudentTrack { StudentId = studentId, TrackId = id, JoinedAtUtc = _clock.UtcNow });

        _db.StudentTracks.RemoveRange(toRemove);
        _db.StudentTracks.AddRange(toAdd);
        await _db.SaveChangesAsync(ct);

        return await GetMyTracksAsync(studentId, ct);
    }

    public async Task<PagedResult<CourseSummaryDto>> GetCoursesAsync(CourseFilterQuery query, Guid? currentStudentId, CancellationToken ct = default)
    {
        var q = _db.Courses.AsNoTracking().Include(c => c.Track).AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Code))
        {
            var code = query.Code.Trim().ToLower();
            q = q.Where(c => c.Code.ToLower().Contains(code));
        }
        if (!string.IsNullOrWhiteSpace(query.Title))
        {
            var title = query.Title.Trim().ToLower();
            q = q.Where(c => c.Title.ToLower().Contains(title));
        }
        if (query.TrackId.HasValue)
            q = q.Where(c => c.TrackId == query.TrackId.Value);
        if (query.AcademicYear.HasValue)
            q = q.Where(c => c.AcademicYear == query.AcademicYear.Value);
        if (query.Semester.HasValue)
            q = q.Where(c => c.Semester == query.Semester.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(c =>
                c.Code.ToLower().Contains(term) ||
                c.Title.ToLower().Contains(term) ||
                c.Track.Name.ToLower().Contains(term));
        }

        var enrolledSet = currentStudentId.HasValue
            ? (await _db.Enrollments.AsNoTracking()
                .Where(e => e.StudentId == currentStudentId.Value && e.IsActive)
                .Select(e => e.CourseId)
                .ToListAsync(ct)).ToHashSet()
            : new HashSet<Guid>();

        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(c => c.AcademicYear).ThenBy(c => c.Semester).ThenBy(c => c.Code)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(c => new CourseSummaryDto(
                c.Id, c.TrackId, c.Track.Name, c.Code, c.Title, c.Description,
                c.CreditHours, c.EstimatedMinutes, c.AcademicYear, c.Semester,
                _db.Chapters.Count(ch => ch.CourseId == c.Id),
                _db.Enrollments.Count(e => e.CourseId == c.Id && e.IsActive),
                enrolledSet.Contains(c.Id)))
            .ToListAsync(ct);

        return new PagedResult<CourseSummaryDto>(items, query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public async Task<CourseDetailDto> GetCourseByIdAsync(Guid id, Guid? currentStudentId, CancellationToken ct = default)
    {
        var c = await _db.Courses.AsNoTracking().Include(x => x.Track).FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException("Course", id);

        var isEnrolled = currentStudentId.HasValue && await IsStudentEnrolledAsync(currentStudentId.Value, id, ct);

        var instructors = await (from ci in _db.CourseInstructors.AsNoTracking()
                                 join u in _db.Users.AsNoTracking() on ci.InstructorId equals u.Id
                                 where ci.CourseId == id
                                 select new CourseInstructorDto(u.Id, u.FirstName + " " + u.LastName, u.Email ?? string.Empty))
            .ToListAsync(ct);

        var chapters = await _db.Chapters.AsNoTracking()
            .Where(ch => ch.CourseId == id)
            .OrderBy(ch => ch.Number)
            .Select(ch => new ChapterDto(
                ch.Id, ch.CourseId, ch.Number, ch.Title,
                _db.Materials.Count(m => m.ChapterId == ch.Id && m.Status == MaterialStatus.Approved)))
            .ToListAsync(ct);

        return new CourseDetailDto(
            c.Id, c.TrackId, c.Track.Name, c.Code, c.Title, c.Description,
            c.CreditHours, c.EstimatedMinutes, c.AcademicYear, c.Semester,
            isEnrolled, instructors, chapters);
    }

    public async Task<CourseDetailDto> CreateCourseAsync(UpsertCourseRequest request, Guid actorUserId, string actorRole, string? ipAddress, CancellationToken ct = default)
    {
        await _courseValidator.ValidateAndThrowAsync(request, ct);
        if (!await _db.Tracks.AnyAsync(t => t.Id == request.TrackId, ct))
            throw new NotFoundException("Track", request.TrackId);

        var code = request.Code.Trim().ToUpperInvariant();
        if (await _db.Courses.AnyAsync(c => c.Code == code, ct))
            throw new ConflictException($"Course code '{code}' already exists.");

        var course = new Course
        {
            TrackId = request.TrackId,
            Code = code,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            CreditHours = request.CreditHours,
            EstimatedMinutes = request.EstimatedMinutes,
            AcademicYear = request.AcademicYear,
            Semester = request.Semester,
            CreatedAtUtc = _clock.UtcNow
        };
        course.ValidateAcademicBounds();

        _db.Courses.Add(course);

        var instructorIds = request.InstructorIds?.Distinct().ToList() ?? [];
        if (actorRole == UserRole.Instructor.ToString() && !instructorIds.Contains(actorUserId))
            instructorIds.Add(actorUserId);

        if (instructorIds.Count > 0)
            await EnsureValidInstructorIdsAsync(instructorIds, ct);

        foreach (var instId in instructorIds)
            _db.CourseInstructors.Add(new CourseInstructor { CourseId = course.Id, InstructorId = instId });

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, "CourseCreated", "Course", course.Id.ToString(), new { course.Code, course.Title }, ipAddress, ct);
        return await GetCourseByIdAsync(course.Id, null, ct);
    }

    public async Task<CourseDetailDto> UpdateCourseAsync(Guid id, UpsertCourseRequest request, Guid actorUserId, string actorRole, string? ipAddress, CancellationToken ct = default)
    {
        await _courseValidator.ValidateAndThrowAsync(request, ct);
        await EnsureCanManageCourseAsync(id, actorUserId, actorRole, ct);

        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id, ct)
                     ?? throw new NotFoundException("Course", id);
        if (!await _db.Tracks.AnyAsync(t => t.Id == request.TrackId, ct))
            throw new NotFoundException("Track", request.TrackId);

        var code = request.Code.Trim().ToUpperInvariant();
        if (await _db.Courses.AnyAsync(c => c.Id != id && c.Code == code, ct))
            throw new ConflictException($"Course code '{code}' already exists.");

        course.TrackId = request.TrackId;
        course.Code = code;
        course.Title = request.Title.Trim();
        course.Description = request.Description.Trim();
        course.CreditHours = request.CreditHours;
        course.EstimatedMinutes = request.EstimatedMinutes;
        course.AcademicYear = request.AcademicYear;
        course.Semester = request.Semester;
        course.ValidateAcademicBounds();

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, "CourseUpdated", "Course", id.ToString(), new { course.Code }, ipAddress, ct);
        return await GetCourseByIdAsync(id, null, ct);
    }

    public async Task DeleteCourseAsync(Guid id, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id, ct)
                     ?? throw new NotFoundException("Course", id);

        if (await _db.Submissions.AnyAsync(s => s.CourseId == id, ct))
            throw new ConflictException("Cannot delete course that still has student code submissions.");

        if (await _db.Attempts.AnyAsync(a => a.Quiz.CourseId == id, ct))
            throw new ConflictException("Cannot delete course that still has student quiz attempts.");

        var fileKeys = await _db.Materials.AsNoTracking()
            .Where(m => m.CourseId == id && !m.IsExternalLink && !string.IsNullOrWhiteSpace(m.StoragePathOrUrl))
            .Select(m => m.StoragePathOrUrl)
            .ToListAsync(ct);

        _db.Courses.Remove(course);
        await _db.SaveChangesAsync(ct);

        foreach (var key in fileKeys)
            await _storage.DeleteIfExistsAsync(key, ct);

        await _audit.LogAsync(actorUserId, "CourseDeleted", "Course", id.ToString(), null, ipAddress, ct);
    }

    public async Task<CourseDetailDto> AssignInstructorsAsync(Guid courseId, AssignInstructorsRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        if (!await _db.Courses.AnyAsync(c => c.Id == courseId, ct))
            throw new NotFoundException("Course", courseId);

        var distinctIds = request.InstructorIds.Distinct().ToList();
        if (distinctIds.Count > 0)
            await EnsureValidInstructorIdsAsync(distinctIds, ct);

        var existing = await _db.CourseInstructors.Where(ci => ci.CourseId == courseId).ToListAsync(ct);
        _db.CourseInstructors.RemoveRange(existing);
        foreach (var id in distinctIds)
            _db.CourseInstructors.Add(new CourseInstructor { CourseId = courseId, InstructorId = id });

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, "CourseInstructorsAssigned", "Course", courseId.ToString(), new { distinctIds }, ipAddress, ct);
        return await GetCourseByIdAsync(courseId, null, ct);
    }

    private async Task EnsureValidInstructorIdsAsync(IReadOnlyCollection<Guid> candidateIds, CancellationToken ct)
    {
        var eligibleCount = await (from ur in _db.UserRoles.AsNoTracking()
                                   join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                                   where candidateIds.Contains(ur.UserId) &&
                                         (r.Name == UserRole.Instructor.ToString() || r.Name == UserRole.Admin.ToString())
                                   select ur.UserId)
            .Distinct()
            .CountAsync(ct);

        if (eligibleCount != candidateIds.Count)
            throw new DomainValidationException("All assigned course instructors must exist and hold Instructor or Admin role.");
    }

    public async Task<IReadOnlyList<ChapterDto>> GetCourseChaptersAsync(Guid courseId, CancellationToken ct = default)
    {
        if (!await _db.Courses.AnyAsync(c => c.Id == courseId, ct))
            throw new NotFoundException("Course", courseId);

        return await _db.Chapters.AsNoTracking()
            .Where(ch => ch.CourseId == courseId)
            .OrderBy(ch => ch.Number)
            .Select(ch => new ChapterDto(
                ch.Id, ch.CourseId, ch.Number, ch.Title,
                _db.Materials.Count(m => m.ChapterId == ch.Id && m.Status == MaterialStatus.Approved)))
            .ToListAsync(ct);
    }

    public async Task<ChapterDto> CreateChapterAsync(CreateChapterRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        await _chapterValidator.ValidateAndThrowAsync(request, ct);
        if (!await _db.Courses.AnyAsync(c => c.Id == request.CourseId, ct))
            throw new NotFoundException("Course", request.CourseId);
        await EnsureCanManageCourseAsync(request.CourseId, actorUserId, actorRole, ct);

        if (await _db.Chapters.AnyAsync(ch => ch.CourseId == request.CourseId && ch.Number == request.Number, ct))
            throw new ConflictException($"Chapter number {request.Number} already exists in this course.");

        var chapter = new Chapter
        {
            CourseId = request.CourseId,
            Number = request.Number,
            Title = request.Title.Trim()
        };
        _db.Chapters.Add(chapter);
        await _db.SaveChangesAsync(ct);
        return new ChapterDto(chapter.Id, chapter.CourseId, chapter.Number, chapter.Title, 0);
    }

    public async Task<ChapterDto> UpdateChapterAsync(Guid chapterId, UpdateChapterRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        if (request.Number < 1 || string.IsNullOrWhiteSpace(request.Title))
            throw new DomainValidationException("Chapter number (>=1) and title are required.");

        var chapter = await _db.Chapters.FirstOrDefaultAsync(ch => ch.Id == chapterId, ct)
                      ?? throw new NotFoundException("Chapter", chapterId);
        await EnsureCanManageCourseAsync(chapter.CourseId, actorUserId, actorRole, ct);

        if (await _db.Chapters.AnyAsync(ch => ch.CourseId == chapter.CourseId && ch.Id != chapterId && ch.Number == request.Number, ct))
            throw new ConflictException($"Chapter number {request.Number} already exists in this course.");

        chapter.Number = request.Number;
        chapter.Title = request.Title.Trim();
        await _db.SaveChangesAsync(ct);
        var matCount = await _db.Materials.CountAsync(m => m.ChapterId == chapterId && m.Status == MaterialStatus.Approved, ct);
        return new ChapterDto(chapter.Id, chapter.CourseId, chapter.Number, chapter.Title, matCount);
    }

    public async Task DeleteChapterAsync(Guid chapterId, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var chapter = await _db.Chapters.FirstOrDefaultAsync(ch => ch.Id == chapterId, ct)
                      ?? throw new NotFoundException("Chapter", chapterId);
        await EnsureCanManageCourseAsync(chapter.CourseId, actorUserId, actorRole, ct);

        var mats = await _db.Materials.Where(m => m.ChapterId == chapterId).ToListAsync(ct);
        foreach (var m in mats) m.ChapterId = null;

        var questions = await _db.Questions.Where(q => q.ChapterId == chapterId).ToListAsync(ct);
        foreach (var q in questions) q.ChapterId = null;

        _db.Chapters.Remove(chapter);
        await _db.SaveChangesAsync(ct);
    }

    public Task<PagedResult<EnrollmentDto>> GetMyEnrollmentsAsync(Guid studentId, Guid? trackId, PagedQuery query, CancellationToken ct = default) =>
        QueryEnrollmentsAsync(null, studentId, true, trackId, query, ct);

    public async Task<PagedResult<EnrollmentDto>> GetEnrollmentsAsync(
        Guid? courseId, Guid? studentId, bool? isActive, PagedQuery query, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        if (actorRole == UserRole.Instructor.ToString() && courseId.HasValue)
            await EnsureCanManageCourseAsync(courseId.Value, actorUserId, actorRole, ct);

        var q = from e in _db.Enrollments.AsNoTracking().Include(x => x.Course).ThenInclude(c => c.Track)
                join u in _db.Users.AsNoTracking() on e.StudentId equals u.Id
                select new { Enrollment = e, StudentName = u.FirstName + " " + u.LastName };

        if (actorRole == UserRole.Instructor.ToString())
        {
            var assignedIds = _db.CourseInstructors.Where(ci => ci.InstructorId == actorUserId).Select(ci => ci.CourseId);
            q = q.Where(x => assignedIds.Contains(x.Enrollment.CourseId));
        }
        if (courseId.HasValue) q = q.Where(x => x.Enrollment.CourseId == courseId.Value);
        if (studentId.HasValue) q = q.Where(x => x.Enrollment.StudentId == studentId.Value);
        if (isActive.HasValue) q = q.Where(x => x.Enrollment.IsActive == isActive.Value);

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.Enrollment.EnrollmentDateUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => new EnrollmentDto(
                x.Enrollment.Id, x.Enrollment.StudentId, x.StudentName,
                x.Enrollment.CourseId, x.Enrollment.Course.Code, x.Enrollment.Course.Title,
                x.Enrollment.Course.Track.Name, x.Enrollment.EnrollmentDateUtc, x.Enrollment.IsActive))
            .ToListAsync(ct);

        return new PagedResult<EnrollmentDto>(items, query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    private async Task<PagedResult<EnrollmentDto>> QueryEnrollmentsAsync(
        Guid? courseId, Guid? studentId, bool? isActive, Guid? trackId, PagedQuery query, CancellationToken ct)
    {
        var q = from e in _db.Enrollments.AsNoTracking().Include(x => x.Course).ThenInclude(c => c.Track)
                join u in _db.Users.AsNoTracking() on e.StudentId equals u.Id
                select new { Enrollment = e, StudentName = u.FirstName + " " + u.LastName };

        if (courseId.HasValue) q = q.Where(x => x.Enrollment.CourseId == courseId.Value);
        if (studentId.HasValue) q = q.Where(x => x.Enrollment.StudentId == studentId.Value);
        if (isActive.HasValue) q = q.Where(x => x.Enrollment.IsActive == isActive.Value);
        if (trackId.HasValue) q = q.Where(x => x.Enrollment.Course.TrackId == trackId.Value);

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.Enrollment.EnrollmentDateUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => new EnrollmentDto(
                x.Enrollment.Id, x.Enrollment.StudentId, x.StudentName,
                x.Enrollment.CourseId, x.Enrollment.Course.Code, x.Enrollment.Course.Title,
                x.Enrollment.Course.Track.Name, x.Enrollment.EnrollmentDateUtc, x.Enrollment.IsActive))
            .ToListAsync(ct);

        return new PagedResult<EnrollmentDto>(items, query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public async Task<EnrollmentDto> EnrollAsync(EnrollCourseRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        if (actorRole == UserRole.Admin.ToString() && !request.StudentId.HasValue)
            throw new DomainValidationException("StudentId is required when an Admin enrolls a student.");

        var targetStudentId = actorRole == UserRole.Admin.ToString()
            ? request.StudentId!.Value
            : actorUserId;

        var course = await _db.Courses.AsNoTracking().Include(c => c.Track)
            .FirstOrDefaultAsync(c => c.Id == request.CourseId, ct)
            ?? throw new NotFoundException("Course", request.CourseId);

        if (!await _db.StudentProfiles.AnyAsync(p => p.StudentId == targetStudentId, ct))
            throw new NotFoundException("Student", targetStudentId);

        Enrollment? enrollment = null;
        await _uow.ExecuteInTransactionAsync(async token =>
        {
            if (_db.Database.IsSqlServer())
            {
                var lockResource = $"enroll:{targetStudentId:N}:{request.CourseId:N}";
                var resultParam = new SqlParameter("@Result", SqlDbType.Int) { Direction = ParameterDirection.Output };
                await _db.Database.ExecuteSqlRawAsync(
                    "EXEC @Result = sp_getapplock @Resource = @p0, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;",
                    [new SqlParameter("@p0", lockResource), resultParam],
                    token);
            }

            if (await _db.Enrollments.AnyAsync(e => e.StudentId == targetStudentId && e.CourseId == request.CourseId && e.IsActive, token))
                throw new ConflictException("Student is already actively enrolled in this course.");

            enrollment = new Enrollment
            {
                StudentId = targetStudentId,
                CourseId = request.CourseId,
                EnrollmentDateUtc = _clock.UtcNow,
                IsActive = true
            };
            _db.Enrollments.Add(enrollment);
        }, ct);

        var student = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == targetStudentId, ct);
        return new EnrollmentDto(
            enrollment!.Id, targetStudentId, $"{student.FirstName} {student.LastName}",
            course.Id, course.Code, course.Title, course.Track.Name,
            enrollment.EnrollmentDateUtc, enrollment.IsActive);
    }

    public async Task UnenrollAsync(Guid enrollmentId, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var enrollment = await _db.Enrollments.FirstOrDefaultAsync(e => e.Id == enrollmentId, ct)
                         ?? throw new NotFoundException("Enrollment", enrollmentId);

        if (actorRole != UserRole.Admin.ToString() && enrollment.StudentId != actorUserId)
            throw new ForbiddenException("You can only remove your own course enrollment.");

        enrollment.IsActive = false;
        await _db.SaveChangesAsync(ct);
    }
}
