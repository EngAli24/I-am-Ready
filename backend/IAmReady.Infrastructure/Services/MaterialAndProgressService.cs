using FluentValidation;
using IAmReady.Application.Common.Interfaces;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Common.Options;
using IAmReady.Application.Features.Academic;
using IAmReady.Application.Features.Commercial;
using IAmReady.Application.Features.Content;
using IAmReady.Domain.Common;
using IAmReady.Domain.Entities.Content;
using IAmReady.Domain.Entities.Engagement;
using IAmReady.Domain.Enums;
using IAmReady.Domain.Events;
using IAmReady.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IAmReady.Infrastructure.Services;

public sealed class ConfigurableWeightedProgressStrategy : IProgressCalculationStrategy
{
    private readonly ProgressTrackingOptions _options;

    public ConfigurableWeightedProgressStrategy(IOptions<ProgressTrackingOptions> options)
    {
        _options = options.Value;
    }

    public CourseProgressDto ComputeCourseProgress(
        Guid courseId,
        int completedMaterials,
        int totalMaterials,
        int completedQuizzes,
        int totalQuizzes,
        int acceptedExercises,
        int totalExercises)
    {
        var materialsPct = totalMaterials > 0 ? Math.Round((decimal)completedMaterials / totalMaterials * 100m, 1) : 0m;
        var quizzesPct = totalQuizzes > 0 ? Math.Round((decimal)completedQuizzes / totalQuizzes * 100m, 1) : 0m;
        var exercisesPct = totalExercises > 0 ? Math.Round((decimal)acceptedExercises / totalExercises * 100m, 1) : 0m;

        if (_options.MaterialsWeight < 0 || _options.QuizzesWeight < 0 || _options.ExercisesWeight < 0)
            throw new DomainValidationException("Progress tracking weights must be non-negative.");

        var activeWeightSum =
            (totalMaterials > 0 ? _options.MaterialsWeight : 0) +
            (totalQuizzes > 0 ? _options.QuizzesWeight : 0) +
            (totalExercises > 0 ? _options.ExercisesWeight : 0);

        if (activeWeightSum <= 0)
        {
            return new CourseProgressDto(
                courseId, completedMaterials, totalMaterials, materialsPct,
                completedQuizzes, totalQuizzes, quizzesPct,
                acceptedExercises, totalExercises, exercisesPct,
                0m, 0, 0, 0);
        }

        var wMat = totalMaterials > 0 ? Math.Max(0, _options.MaterialsWeight) / activeWeightSum : 0;
        var wQuiz = totalQuizzes > 0 ? Math.Max(0, _options.QuizzesWeight) / activeWeightSum : 0;
        var wEx = totalExercises > 0 ? Math.Max(0, _options.ExercisesWeight) / activeWeightSum : 0;

        var overall = Math.Round(
            materialsPct * (decimal)wMat +
            quizzesPct * (decimal)wQuiz +
            exercisesPct * (decimal)wEx, 1);

        return new CourseProgressDto(
            courseId, completedMaterials, totalMaterials, materialsPct,
            completedQuizzes, totalQuizzes, quizzesPct,
            acceptedExercises, totalExercises, exercisesPct,
            overall, Math.Round(wMat, 4), Math.Round(wQuiz, 4), Math.Round(wEx, 4));
    }
}

public sealed class MaterialAndProgressService : IMaterialService, IProgressService
{
    private static readonly string[] AllowedMaterialExtensions =
        [".pdf", ".pptx", ".ppt", ".docx", ".doc", ".txt", ".md", ".zip", ".cs", ".ts", ".js", ".py", ".java", ".cpp", ".png", ".jpg"];

    private readonly AppDbContext _db;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditLogService _audit;
    private readonly ILocalFileStorageAdapter _storage;
    private readonly StorageOptions _storageOptions;
    private readonly MaterialAccessOptions _accessOptions;
    private readonly ICourseAuthorizationService _courseAuth;
    private readonly IEnrollmentQueryService _enrollmentQuery;
    private readonly ISubscriptionAccessService _subscriptionAccess;
    private readonly IProgressCalculationStrategy _progressStrategy;
    private readonly IDomainEventDispatcher _events;
    private readonly IValidator<UpsertTagRequest> _tagValidator;

    public MaterialAndProgressService(
        AppDbContext db,
        IDateTimeProvider clock,
        IAuditLogService audit,
        ILocalFileStorageAdapter storage,
        IOptions<StorageOptions> storageOptions,
        IOptions<MaterialAccessOptions> accessOptions,
        ICourseAuthorizationService courseAuth,
        IEnrollmentQueryService enrollmentQuery,
        ISubscriptionAccessService subscriptionAccess,
        IProgressCalculationStrategy progressStrategy,
        IDomainEventDispatcher events,
        IValidator<UpsertTagRequest> tagValidator)
    {
        _db = db;
        _clock = clock;
        _audit = audit;
        _storage = storage;
        _storageOptions = storageOptions.Value;
        _accessOptions = accessOptions.Value;
        _courseAuth = courseAuth;
        _enrollmentQuery = enrollmentQuery;
        _subscriptionAccess = subscriptionAccess;
        _progressStrategy = progressStrategy;
        _events = events;
        _tagValidator = tagValidator;
    }

    public async Task<PagedResult<MaterialDto>> GetMaterialsAsync(
        MaterialFilterQuery query, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var isStudent = actorRole == UserRole.Student.ToString();
        var q = _db.Materials.AsNoTracking()
            .Include(m => m.Course)
            .Include(m => m.Chapter)
            .Include(m => m.MaterialTags).ThenInclude(mt => mt.Tag)
            .AsQueryable();

        if (isStudent)
        {
            q = q.Where(m => m.Status == MaterialStatus.Approved);
        }
        else
        {
            if (actorRole == UserRole.Instructor.ToString())
            {
                var assignedCourses = _db.CourseInstructors
                    .Where(ci => ci.InstructorId == actorUserId)
                    .Select(ci => ci.CourseId);
                q = q.Where(m =>
                    m.Status == MaterialStatus.Approved ||
                    assignedCourses.Contains(m.CourseId) ||
                    m.UploadedByUserId == actorUserId);
            }

            if (query.Status.HasValue)
            {
                q = q.Where(m => m.Status == query.Status.Value);
            }
        }

        if (query.CourseId.HasValue) q = q.Where(m => m.CourseId == query.CourseId.Value);
        if (query.ChapterId.HasValue) q = q.Where(m => m.ChapterId == query.ChapterId.Value);
        if (query.Type.HasValue) q = q.Where(m => m.Type == query.Type.Value);
        if (query.AccessLevel.HasValue) q = q.Where(m => m.AccessLevel == query.AccessLevel.Value);

        if (query.TagIds is { Count: > 0 })
        {
            var tagIds = query.TagIds.Distinct().ToList();
            q = q.Where(m => m.MaterialTags.Any(mt => tagIds.Contains(mt.TagId)));
        }

        if (isStudent && query.BookmarkedOnly == true)
        {
            q = q.Where(m => m.StudentMaterials.Any(sm => sm.StudentId == actorUserId && sm.IsBookmarked));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(m =>
                m.Title.ToLower().Contains(term) ||
                m.Course.Title.ToLower().Contains(term) ||
                m.Course.Code.ToLower().Contains(term) ||
                m.MaterialTags.Any(mt => mt.Tag.Name.ToLower().Contains(term)));
        }

        var total = await q.CountAsync(ct);
        var materials = await q.OrderByDescending(m => m.CreatedAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        var dtos = await MapMaterialsAsync(materials, isStudent ? actorUserId : null, ct);
        return new PagedResult<MaterialDto>(dtos, query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public async Task<MaterialDto> GetMaterialByIdAsync(Guid id, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var material = await _db.Materials
            .Include(m => m.Course)
            .Include(m => m.Chapter)
            .Include(m => m.MaterialTags).ThenInclude(mt => mt.Tag)
            .FirstOrDefaultAsync(m => m.Id == id, ct)
            ?? throw new NotFoundException("Material", id);

        var isStudent = actorRole == UserRole.Student.ToString();
        if (isStudent)
        {
            if (material.Status != MaterialStatus.Approved)
                throw new ForbiddenException("This material is not approved for student access.");
            material.ViewCount += 1;
            await _db.SaveChangesAsync(ct);
        }
        else if (actorRole == UserRole.Instructor.ToString() && material.Status != MaterialStatus.Approved)
        {
            await _courseAuth.EnsureCanManageCourseAsync(material.CourseId, actorUserId, actorRole, ct);
        }

        return (await MapMaterialsAsync([material], isStudent ? actorUserId : null, ct))[0];
    }

    public async Task<MaterialDto> CreateMaterialAsync(
        CreateMaterialInput input,
        Stream? fileStream,
        string? fileName,
        string? contentType,
        Guid actorUserId,
        string actorRole,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(input.Title))
            throw new DomainValidationException("Material title is required.");

        if (!await _db.Courses.AnyAsync(c => c.Id == input.CourseId, ct))
            throw new NotFoundException("Course", input.CourseId);

        await _courseAuth.EnsureCanManageCourseAsync(input.CourseId, actorUserId, actorRole, ct);

        if (input.ChapterId.HasValue)
        {
            var chapterOk = await _db.Chapters.AnyAsync(ch => ch.Id == input.ChapterId.Value && ch.CourseId == input.CourseId, ct);
            if (!chapterOk)
                throw new DomainValidationException("Chapter does not belong to the specified course.");
        }

        string storagePathOrUrl;
        string? originalFileName = null;
        string? storedContentType = null;
        long? fileSize = null;
        bool isExternal;

        if (fileStream is not null && !string.IsNullOrWhiteSpace(fileName))
        {
            var stored = await _storage.SaveFileAsync(
                fileStream, fileName, "materials", AllowedMaterialExtensions, _storageOptions.MaxMaterialSizeBytes, contentType, ct);
            storagePathOrUrl = stored.StorageKey;
            originalFileName = stored.SanitizedFileName;
            storedContentType = stored.ResolvedContentType;
            fileSize = stored.SizeBytes;
            isExternal = false;
        }
        else if (!string.IsNullOrWhiteSpace(input.ExternalUrl))
        {
            if (!Uri.TryCreate(input.ExternalUrl.Trim(), UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new DomainValidationException("External URL must be a valid HTTP or HTTPS URL.");
            }
            storagePathOrUrl = uri.ToString();
            isExternal = true;
        }
        else
        {
            throw new DomainValidationException("Either an uploaded file or an external URL is required.");
        }

        var material = new Material
        {
            CourseId = input.CourseId,
            ChapterId = input.ChapterId,
            UploadedByUserId = actorUserId,
            Title = input.Title.Trim(),
            Type = input.Type,
            AccessLevel = input.AccessLevel,
            StoragePathOrUrl = storagePathOrUrl,
            OriginalFileName = originalFileName,
            ContentType = storedContentType,
            FileSizeBytes = fileSize,
            IsExternalLink = isExternal,
            Status = actorRole == UserRole.Admin.ToString() ? MaterialStatus.Approved : MaterialStatus.Pending,
            CreatedAtUtc = _clock.UtcNow
        };

        if (input.TagIds is { Count: > 0 })
        {
            var distinctTags = input.TagIds.Distinct().ToList();
            var existingTags = await _db.Tags.Where(t => distinctTags.Contains(t.Id)).Select(t => t.Id).ToListAsync(ct);
            foreach (var tagId in existingTags)
                material.MaterialTags.Add(new MaterialTag { MaterialId = material.Id, TagId = tagId });
        }

        _db.Materials.Add(material);
        await _db.SaveChangesAsync(ct);

        return await GetMaterialByIdAsync(material.Id, actorUserId, actorRole, ct);
    }

    public async Task<MaterialDto> UpdateMaterialAsync(
        Guid id, UpdateMaterialRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            throw new DomainValidationException("Title is required.");

        var material = await _db.Materials.Include(m => m.MaterialTags).FirstOrDefaultAsync(m => m.Id == id, ct)
                       ?? throw new NotFoundException("Material", id);

        await _courseAuth.EnsureCanManageCourseAsync(material.CourseId, actorUserId, actorRole, ct);

        if (request.ChapterId.HasValue)
        {
            var chapterOk = await _db.Chapters.AnyAsync(ch => ch.Id == request.ChapterId.Value && ch.CourseId == material.CourseId, ct);
            if (!chapterOk)
                throw new DomainValidationException("Chapter does not belong to the material's course.");
        }

        material.Title = request.Title.Trim();
        material.ChapterId = request.ChapterId;
        material.Type = request.Type;
        material.AccessLevel = request.AccessLevel;
        if (material.IsExternalLink && !string.IsNullOrWhiteSpace(request.ExternalUrl))
        {
            if (!Uri.TryCreate(request.ExternalUrl.Trim(), UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new DomainValidationException("External URL must be a valid HTTP or HTTPS URL.");
            }
            material.StoragePathOrUrl = uri.ToString();
        }

        if (request.TagIds is not null)
        {
            var desired = request.TagIds.Distinct().ToList();
            var validIds = await _db.Tags.Where(t => desired.Contains(t.Id)).Select(t => t.Id).ToListAsync(ct);
            material.MaterialTags.Clear();
            foreach (var tagId in validIds)
                material.MaterialTags.Add(new MaterialTag { MaterialId = material.Id, TagId = tagId });
        }

        await _db.SaveChangesAsync(ct);
        return await GetMaterialByIdAsync(material.Id, actorUserId, actorRole, ct);
    }

    public async Task<MaterialDto> ApproveMaterialAsync(Guid id, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        var material = await _db.Materials.FirstOrDefaultAsync(m => m.Id == id, ct)
                       ?? throw new NotFoundException("Material", id);
        material.Approve();

        var now = _clock.UtcNow;
        _db.Notifications.Add(new Notification
        {
            UserId = material.UploadedByUserId,
            Type = "Material",
            Title = "Material Approved",
            Body = $"Your material '{material.Title}' has been approved and is now visible to students.",
            CreatedAtUtc = now
        });

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, "MaterialApproved", "Material", id.ToString(), new { material.Title }, ipAddress, ct);
        await _events.DispatchAsync(new MaterialStatusChangedEvent(material.Id, material.UploadedByUserId, material.Title, "Approved", now), ct);

        return await GetMaterialByIdAsync(id, actorUserId, UserRole.Admin.ToString(), ct);
    }

    public async Task<MaterialDto> CancelMaterialAsync(
        Guid id, CancelMaterialRequest request, Guid actorUserId, string actorRole, string? ipAddress, CancellationToken ct = default)
    {
        var material = await _db.Materials.FirstOrDefaultAsync(m => m.Id == id, ct)
                       ?? throw new NotFoundException("Material", id);

        if (actorRole != UserRole.Admin.ToString() && material.UploadedByUserId != actorUserId)
            throw new ForbiddenException("You can only cancel your own pending materials.");

        material.Cancel();
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, "MaterialCancelled", "Material", id.ToString(), new { request.Reason }, ipAddress, ct);
        return await GetMaterialByIdAsync(id, actorUserId, actorRole, ct);
    }

    public async Task DeleteMaterialAsync(Guid id, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var material = await _db.Materials.FirstOrDefaultAsync(m => m.Id == id, ct)
                       ?? throw new NotFoundException("Material", id);

        if (actorRole != UserRole.Admin.ToString())
        {
            if (material.UploadedByUserId != actorUserId || material.Status != MaterialStatus.Pending)
                throw new ForbiddenException("Instructors can only delete their own Pending materials.");
        }

        var storedKey = material.IsExternalLink ? null : material.StoragePathOrUrl;
        _db.Materials.Remove(material);
        await _db.SaveChangesAsync(ct);

        if (!string.IsNullOrWhiteSpace(storedKey))
            await _storage.DeleteIfExistsAsync(storedKey, ct);
    }

    public async Task<(Stream? FileStream, string? ExternalUrl, string ContentType, string FileName)> DownloadMaterialAsync(
        Guid id, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var material = await _db.Materials.FirstOrDefaultAsync(m => m.Id == id, ct)
                       ?? throw new NotFoundException("Material", id);

        if (actorRole == UserRole.Student.ToString())
        {
            if (material.Status != MaterialStatus.Approved)
                throw new ForbiddenException("Only approved materials can be downloaded.");

            if (material.AccessLevel == MaterialAccessLevel.Free && _accessOptions.RequireCourseEnrollmentForFreeMaterials)
            {
                if (!await _enrollmentQuery.IsStudentEnrolledAsync(actorUserId, material.CourseId, ct))
                    throw new ForbiddenException("Course enrollment is required to download this material.");
            }
            else if (material.AccessLevel == MaterialAccessLevel.Premium)
            {
                if (_accessOptions.RequireCourseEnrollmentForPremiumMaterials &&
                    !await _enrollmentQuery.IsStudentEnrolledAsync(actorUserId, material.CourseId, ct))
                {
                    throw new ForbiddenException("Course enrollment is required for this material.");
                }

                var access = await _subscriptionAccess.GetStudentAccessSnapshotAsync(actorUserId, ct);
                if (!access.HasActivePremium)
                    throw new ForbiddenException("An active Premium subscription is required to access Premium materials.");
            }
        }
        else if (actorRole == UserRole.Instructor.ToString())
        {
            await _courseAuth.EnsureCanManageCourseAsync(material.CourseId, actorUserId, actorRole, ct);
        }

        material.DownloadCount += 1;
        await _db.SaveChangesAsync(ct);

        if (material.IsExternalLink)
            return (null, material.StoragePathOrUrl, "text/plain", material.Title);

        var stream = await _storage.OpenReadAsync(material.StoragePathOrUrl, ct);
        return (stream, null, material.ContentType ?? "application/octet-stream", material.OriginalFileName ?? $"{material.Title}.bin");
    }

    public async Task<IReadOnlyList<TagDto>> GetTagsAsync(string? search, CancellationToken ct = default)
    {
        var q = _db.Tags.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            q = q.Where(t => t.Name.ToLower().Contains(term));
        }

        return await q.OrderBy(t => t.Name)
            .Select(t => new TagDto(t.Id, t.Name, _db.MaterialTags.Count(mt => mt.TagId == t.Id)))
            .ToListAsync(ct);
    }

    public async Task<TagDto> CreateTagAsync(UpsertTagRequest request, CancellationToken ct = default)
    {
        await _tagValidator.ValidateAndThrowAsync(request, ct);
        var name = request.Name.Trim();
        if (await _db.Tags.AnyAsync(t => t.Name == name, ct))
            throw new ConflictException($"Tag '{name}' already exists.");

        var tag = new Tag { Name = name };
        _db.Tags.Add(tag);
        await _db.SaveChangesAsync(ct);
        return new TagDto(tag.Id, tag.Name, 0);
    }

    public async Task<TagDto> UpdateTagAsync(Guid id, UpsertTagRequest request, CancellationToken ct = default)
    {
        await _tagValidator.ValidateAndThrowAsync(request, ct);
        var tag = await _db.Tags.FirstOrDefaultAsync(t => t.Id == id, ct)
                  ?? throw new NotFoundException("Tag", id);
        var name = request.Name.Trim();
        if (await _db.Tags.AnyAsync(t => t.Id != id && t.Name == name, ct))
            throw new ConflictException($"Tag '{name}' already exists.");

        tag.Name = name;
        await _db.SaveChangesAsync(ct);
        var count = await _db.MaterialTags.CountAsync(mt => mt.TagId == id, ct);
        return new TagDto(tag.Id, tag.Name, count);
    }

    public async Task DeleteTagAsync(Guid id, CancellationToken ct = default)
    {
        var tag = await _db.Tags.FirstOrDefaultAsync(t => t.Id == id, ct)
                  ?? throw new NotFoundException("Tag", id);
        _db.Tags.Remove(tag);
        await _db.SaveChangesAsync(ct);
    }

    public Task<StudentMaterialProgressDto> ToggleBookmarkAsync(Guid studentId, Guid materialId, bool value, CancellationToken ct = default) =>
        UpsertStudentMaterialStateAsync(studentId, materialId, isBookmark: true, value, ct);

    public Task<StudentMaterialProgressDto> ToggleCompleteAsync(Guid studentId, Guid materialId, bool value, CancellationToken ct = default) =>
        UpsertStudentMaterialStateAsync(studentId, materialId, isBookmark: false, value, ct);

    private async Task<StudentMaterialProgressDto> UpsertStudentMaterialStateAsync(
        Guid studentId, Guid materialId, bool isBookmark, bool value, CancellationToken ct)
    {
        var material = await _db.Materials.AsNoTracking().FirstOrDefaultAsync(m => m.Id == materialId, ct)
                       ?? throw new NotFoundException("Material", materialId);
        if (material.Status != MaterialStatus.Approved)
            throw new ForbiddenException("Only approved materials can be tracked.");

        if (material.AccessLevel == MaterialAccessLevel.Free && _accessOptions.RequireCourseEnrollmentForFreeMaterials)
        {
            if (!await _enrollmentQuery.IsStudentEnrolledAsync(studentId, material.CourseId, ct))
                throw new ForbiddenException("Course enrollment is required to track this material.");
        }
        else if (material.AccessLevel == MaterialAccessLevel.Premium)
        {
            if (_accessOptions.RequireCourseEnrollmentForPremiumMaterials &&
                !await _enrollmentQuery.IsStudentEnrolledAsync(studentId, material.CourseId, ct))
            {
                throw new ForbiddenException("Course enrollment is required to track this material.");
            }

            var access = await _subscriptionAccess.GetStudentAccessSnapshotAsync(studentId, ct);
            if (!access.HasActivePremium)
                throw new ForbiddenException("An active Premium subscription is required to track Premium materials.");
        }

        var now = _clock.UtcNow;
        var record = await _db.StudentMaterials
            .FirstOrDefaultAsync(sm => sm.StudentId == studentId && sm.MaterialId == materialId, ct);

        if (record is null)
        {
            record = new StudentMaterial
            {
                StudentId = studentId,
                MaterialId = materialId,
                UpdatedAtUtc = now
            };
            _db.StudentMaterials.Add(record);
        }

        if (isBookmark)
        {
            record.IsBookmarked = value;
        }
        else
        {
            record.IsCompleted = value;
            record.CompletedAtUtc = value ? now : null;
            if (value)
            {
                var profile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.StudentId == studentId, ct);
                profile?.RecordLearningActivity(_clock.TodayUtc);
            }
        }
        record.UpdatedAtUtc = now;

        await _db.SaveChangesAsync(ct);
        return new StudentMaterialProgressDto(
            record.StudentId, record.MaterialId, record.IsBookmarked, record.IsCompleted,
            record.CompletedAtUtc, record.UpdatedAtUtc);
    }

    public async Task<PagedResult<MaterialDto>> GetBookmarkedMaterialsAsync(Guid studentId, PagedQuery query, CancellationToken ct = default)
    {
        var q = _db.Materials.AsNoTracking()
            .Include(m => m.Course)
            .Include(m => m.Chapter)
            .Include(m => m.MaterialTags).ThenInclude(mt => mt.Tag)
            .Where(m => m.Status == MaterialStatus.Approved &&
                        m.StudentMaterials.Any(sm => sm.StudentId == studentId && sm.IsBookmarked));

        var total = await q.CountAsync(ct);
        var materials = await q.OrderByDescending(m => m.CreatedAtUtc)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct);

        var dtos = await MapMaterialsAsync(materials, studentId, ct);
        return new PagedResult<MaterialDto>(dtos, query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public async Task<PagedResult<MaterialDto>> GetCompletedMaterialsAsync(Guid studentId, PagedQuery query, CancellationToken ct = default)
    {
        var q = _db.Materials.AsNoTracking()
            .Include(m => m.Course)
            .Include(m => m.Chapter)
            .Include(m => m.MaterialTags).ThenInclude(mt => mt.Tag)
            .Where(m => m.Status == MaterialStatus.Approved &&
                        m.StudentMaterials.Any(sm => sm.StudentId == studentId && sm.IsCompleted));

        var total = await q.CountAsync(ct);
        var materials = await q.OrderByDescending(m => m.CreatedAtUtc)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct);

        var dtos = await MapMaterialsAsync(materials, studentId, ct);
        return new PagedResult<MaterialDto>(dtos, query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public async Task<CourseProgressDto> GetCourseProgressAsync(Guid studentId, Guid courseId, CancellationToken ct = default)
    {
        if (!await _db.Courses.AnyAsync(c => c.Id == courseId, ct))
            throw new NotFoundException("Course", courseId);

        var totalMaterials = await _db.Materials.AsNoTracking()
            .CountAsync(m => m.CourseId == courseId && m.Status == MaterialStatus.Approved, ct);
        var completedMaterials = await _db.StudentMaterials.AsNoTracking()
            .CountAsync(sm => sm.StudentId == studentId && sm.IsCompleted && sm.Material.CourseId == courseId && sm.Material.Status == MaterialStatus.Approved, ct);

        var totalQuizzes = await _db.Quizzes.AsNoTracking()
            .CountAsync(q => q.CourseId == courseId && q.IsPublished, ct);
        var completedQuizzes = await _db.Attempts.AsNoTracking()
            .Where(a => a.StudentId == studentId &&
                        a.Status == AttemptStatus.Submitted &&
                        a.Quiz.CourseId == courseId &&
                        a.Quiz.IsPublished)
            .Select(a => a.QuizId).Distinct().CountAsync(ct);

        var totalExercises = await _db.Exercises.AsNoTracking()
            .CountAsync(e => e.CourseId == courseId, ct);
        var acceptedExercises = await _db.Submissions.AsNoTracking()
            .Where(s => s.StudentId == studentId && s.CourseId == courseId && s.Status == SubmissionStatus.Accepted)
            .Select(s => s.ExerciseId).Distinct().CountAsync(ct);

        return _progressStrategy.ComputeCourseProgress(
            courseId, completedMaterials, totalMaterials,
            completedQuizzes, totalQuizzes, acceptedExercises, totalExercises);
    }

    private async Task<List<MaterialDto>> MapMaterialsAsync(List<Material> materials, Guid? studentId, CancellationToken ct)
    {
        if (materials.Count == 0) return [];

        var uploaderIds = materials.Select(m => m.UploadedByUserId).Distinct().ToList();
        var uploaderMap = await _db.Users.AsNoTracking()
            .Where(u => uploaderIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => $"{u.FirstName} {u.LastName}", ct);

        Dictionary<Guid, StudentMaterial> progressMap = [];
        var hasActivePremium = true;
        if (studentId.HasValue)
        {
            var matIds = materials.Select(m => m.Id).ToList();
            progressMap = await _db.StudentMaterials.AsNoTracking()
                .Where(sm => sm.StudentId == studentId.Value && matIds.Contains(sm.MaterialId))
                .ToDictionaryAsync(sm => sm.MaterialId, ct);

            if (materials.Any(m => m.AccessLevel == MaterialAccessLevel.Premium && m.IsExternalLink))
            {
                var access = await _subscriptionAccess.GetStudentAccessSnapshotAsync(studentId.Value, ct);
                hasActivePremium = access.HasActivePremium;
            }
        }

        return materials.Select(m =>
        {
            progressMap.TryGetValue(m.Id, out var sm);
            uploaderMap.TryGetValue(m.UploadedByUserId, out var uploaderName);
            var tags = m.MaterialTags.Select(mt => new TagDto(mt.TagId, mt.Tag.Name, 0)).ToList();
            var canExposeExternalUrl = m.IsExternalLink &&
                (!studentId.HasValue || m.AccessLevel != MaterialAccessLevel.Premium || hasActivePremium);

            return new MaterialDto(
                m.Id,
                m.CourseId,
                m.Course.Code,
                m.Course.Title,
                m.ChapterId,
                m.Chapter?.Title,
                m.UploadedByUserId,
                uploaderName ?? "Instructor",
                m.Title,
                m.Type,
                m.AccessLevel,
                m.IsExternalLink,
                canExposeExternalUrl ? m.StoragePathOrUrl : null,
                m.OriginalFileName,
                m.FileSizeBytes,
                m.Status,
                m.ViewCount,
                m.DownloadCount,
                sm?.IsBookmarked ?? false,
                sm?.IsCompleted ?? false,
                tags,
                m.CreatedAtUtc);
        }).ToList();
    }
}
