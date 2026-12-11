using IAmReady.Domain.Common;

namespace IAmReady.Domain.Entities.Identity;

public class StudentProfile
{
    public Guid StudentId { get; set; }
    public byte AcademicYear { get; set; }
    public byte Semester { get; set; }
    public string CollegeDetails { get; set; } = string.Empty;
    public int CurrentStreakDays { get; set; }
    public DateOnly? LastLearningDateUtc { get; set; }

    public void UpdateAcademicInfo(byte academicYear, byte semester, string collegeDetails)
    {
        if (academicYear < 1 || academicYear > 5)
            throw new DomainValidationException("Academic year must be between 1 and 5.");
        if (semester < 1 || semester > 2)
            throw new DomainValidationException("Semester must be 1 or 2.");
        if (string.IsNullOrWhiteSpace(collegeDetails))
            throw new DomainValidationException("College details are required.");

        AcademicYear = academicYear;
        Semester = semester;
        CollegeDetails = collegeDetails.Trim();
    }

    public void RecordLearningActivity(DateOnly activityDateUtc)
    {
        if (LastLearningDateUtc == activityDateUtc)
            return;

        if (LastLearningDateUtc.HasValue && LastLearningDateUtc.Value.AddDays(1) == activityDateUtc)
            CurrentStreakDays += 1;
        else
            CurrentStreakDays = 1;

        LastLearningDateUtc = activityDateUtc;
    }
}

public class RefreshToken
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? RevokedAtUtc { get; set; }
    public string? ReplacedByTokenHash { get; set; }
    public string? CreatedByIp { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public bool IsRevoked => RevokedAtUtc.HasValue;
    public bool IsExpired(DateTime utcNow) => ExpiresAtUtc <= utcNow;
    public bool IsActive(DateTime utcNow) => !IsRevoked && !IsExpired(utcNow);

    public void Revoke(DateTime utcNow, string? replacedByTokenHash = null)
    {
        if (!RevokedAtUtc.HasValue)
        {
            RevokedAtUtc = utcNow;
            ReplacedByTokenHash = replacedByTokenHash;
        }
    }
}

public class AuditLog
{
    public long Id { get; set; }
    public Guid? ActorUserId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string? DetailsJson { get; set; }
    public string? IpAddress { get; set; }
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
}
