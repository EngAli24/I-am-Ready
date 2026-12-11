using IAmReady.Domain.Common;
using IAmReady.Domain.Entities.Academic;
using IAmReady.Domain.Enums;

namespace IAmReady.Domain.Entities.Content;

public class Material
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CourseId { get; set; }
    public Guid? ChapterId { get; set; }
    public Guid UploadedByUserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public MaterialType Type { get; set; }
    public MaterialAccessLevel AccessLevel { get; set; }
    public string StoragePathOrUrl { get; set; } = string.Empty;
    public string? OriginalFileName { get; set; }
    public string? ContentType { get; set; }
    public long? FileSizeBytes { get; set; }
    public bool IsExternalLink { get; set; }
    public MaterialStatus Status { get; set; } = MaterialStatus.Pending;
    public int ViewCount { get; set; }
    public int DownloadCount { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Course Course { get; set; } = null!;
    public Chapter? Chapter { get; set; }
    public ICollection<MaterialTag> MaterialTags { get; set; } = new List<MaterialTag>();
    public ICollection<StudentMaterial> StudentMaterials { get; set; } = new List<StudentMaterial>();

    public void Approve()
    {
        if (Status != MaterialStatus.Pending)
            throw new ConflictException($"Cannot approve material in status {Status}.");
        Status = MaterialStatus.Approved;
    }

    public void Cancel()
    {
        if (Status == MaterialStatus.Cancelled)
            throw new ConflictException("Material is already cancelled.");
        if (Status == MaterialStatus.Approved)
            throw new ConflictException("Approved materials cannot be cancelled; delete or replace instead.");
        Status = MaterialStatus.Cancelled;
    }
}

public class Tag
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;

    public ICollection<MaterialTag> MaterialTags { get; set; } = new List<MaterialTag>();
}

public class MaterialTag
{
    public Guid MaterialId { get; set; }
    public Guid TagId { get; set; }

    public Material Material { get; set; } = null!;
    public Tag Tag { get; set; } = null!;
}

public class StudentMaterial
{
    public Guid StudentId { get; set; }
    public Guid MaterialId { get; set; }
    public bool IsBookmarked { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public Material Material { get; set; } = null!;
}
