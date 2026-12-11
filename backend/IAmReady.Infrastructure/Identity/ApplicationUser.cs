using IAmReady.Domain.Entities.Identity;
using IAmReady.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace IAmReady.Infrastructure.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? PhotoPath { get; set; }
    public UserStatus Status { get; set; } = UserStatus.Active;
    public string? CollegeDetails { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }

    public StudentProfile? StudentProfile { get; set; }
}
