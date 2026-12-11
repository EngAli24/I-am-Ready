using FluentValidation;
using IAmReady.Application.Common.Models;
using IAmReady.Domain.Enums;

namespace IAmReady.Application.Features.Content;

public sealed record TagDto(Guid Id, string Name, int MaterialCount);

public sealed record UpsertTagRequest(string Name);

public sealed record MaterialDto(
    Guid Id,
    Guid CourseId,
    string CourseCode,
    string CourseTitle,
    Guid? ChapterId,
    string? ChapterTitle,
    Guid UploadedByUserId,
    string UploadedByName,
    string Title,
    MaterialType Type,
    MaterialAccessLevel AccessLevel,
    bool IsExternalLink,
    string? ExternalUrl,
    string? OriginalFileName,
    long? FileSizeBytes,
    MaterialStatus Status,
    int ViewCount,
    int DownloadCount,
    bool IsBookmarked,
    bool IsCompleted,
    IReadOnlyList<TagDto> Tags,
    DateTime CreatedAtUtc);

public sealed record MaterialFilterQuery : PagedQuery
{
    public Guid? CourseId { get; init; }
    public Guid? ChapterId { get; init; }
    public MaterialType? Type { get; init; }
    public MaterialAccessLevel? AccessLevel { get; init; }
    public List<Guid>? TagIds { get; init; }
    public MaterialStatus? Status { get; init; }
    public bool? BookmarkedOnly { get; init; }
}

public sealed record CreateMaterialInput(
    Guid CourseId,
    Guid? ChapterId,
    string Title,
    MaterialType Type,
    MaterialAccessLevel AccessLevel,
    string? ExternalUrl,
    IReadOnlyList<Guid>? TagIds);

public sealed record UpdateMaterialRequest(
    string Title,
    Guid? ChapterId,
    MaterialType Type,
    MaterialAccessLevel AccessLevel,
    string? ExternalUrl,
    IReadOnlyList<Guid>? TagIds);

public sealed record CancelMaterialRequest(string? Reason = null);

public sealed record ToggleStateRequest(bool Value);

public sealed record StudentMaterialProgressDto(
    Guid StudentId,
    Guid MaterialId,
    bool IsBookmarked,
    bool IsCompleted,
    DateTime? CompletedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record CourseProgressDto(
    Guid CourseId,
    int CompletedMaterials,
    int TotalMaterials,
    decimal MaterialsPercent,
    int CompletedQuizzes,
    int TotalQuizzes,
    decimal QuizzesPercent,
    int AcceptedExercises,
    int TotalExercises,
    decimal ExercisesPercent,
    decimal OverallPercent,
    double EffectiveMaterialsWeight,
    double EffectiveQuizzesWeight,
    double EffectiveExercisesWeight);

public interface IProgressCalculationStrategy
{
    CourseProgressDto ComputeCourseProgress(
        Guid courseId,
        int completedMaterials,
        int totalMaterials,
        int completedQuizzes,
        int totalQuizzes,
        int acceptedExercises,
        int totalExercises);
}

public interface IMaterialService
{
    Task<PagedResult<MaterialDto>> GetMaterialsAsync(MaterialFilterQuery query, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<MaterialDto> GetMaterialByIdAsync(Guid id, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<MaterialDto> CreateMaterialAsync(
        CreateMaterialInput input,
        Stream? fileStream,
        string? fileName,
        string? contentType,
        Guid actorUserId,
        string actorRole,
        CancellationToken ct = default);
    Task<MaterialDto> UpdateMaterialAsync(Guid id, UpdateMaterialRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<MaterialDto> ApproveMaterialAsync(Guid id, Guid actorUserId, string? ipAddress, CancellationToken ct = default);
    Task<MaterialDto> CancelMaterialAsync(Guid id, CancelMaterialRequest request, Guid actorUserId, string actorRole, string? ipAddress, CancellationToken ct = default);
    Task DeleteMaterialAsync(Guid id, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<(Stream? FileStream, string? ExternalUrl, string ContentType, string FileName)> DownloadMaterialAsync(
        Guid id, Guid actorUserId, string actorRole, CancellationToken ct = default);

    Task<IReadOnlyList<TagDto>> GetTagsAsync(string? search, CancellationToken ct = default);
    Task<TagDto> CreateTagAsync(UpsertTagRequest request, CancellationToken ct = default);
    Task<TagDto> UpdateTagAsync(Guid id, UpsertTagRequest request, CancellationToken ct = default);
    Task DeleteTagAsync(Guid id, CancellationToken ct = default);
}

public interface IProgressService
{
    Task<StudentMaterialProgressDto> ToggleBookmarkAsync(Guid studentId, Guid materialId, bool value, CancellationToken ct = default);
    Task<StudentMaterialProgressDto> ToggleCompleteAsync(Guid studentId, Guid materialId, bool value, CancellationToken ct = default);
    Task<PagedResult<MaterialDto>> GetBookmarkedMaterialsAsync(Guid studentId, PagedQuery query, CancellationToken ct = default);
    Task<PagedResult<MaterialDto>> GetCompletedMaterialsAsync(Guid studentId, PagedQuery query, CancellationToken ct = default);
    Task<CourseProgressDto> GetCourseProgressAsync(Guid studentId, Guid courseId, CancellationToken ct = default);
}

public sealed class UpsertTagRequestValidator : AbstractValidator<UpsertTagRequest>
{
    public UpsertTagRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(80);
    }
}
