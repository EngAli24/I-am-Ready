using FluentValidation;
using IAmReady.Application.Common.Interfaces;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Common.Options;
using IAmReady.Application.Features.Auth;
using IAmReady.Application.Features.Users;
using IAmReady.Domain.Common;
using IAmReady.Domain.Entities.Commercial;
using IAmReady.Domain.Entities.Identity;
using IAmReady.Domain.Enums;
using IAmReady.Infrastructure.Identity;
using IAmReady.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IAmReady.Infrastructure.Services;

public sealed class UserManagementService : IUserManagementService
{
    private static readonly string[] AllowedPhotoExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _db;
    private readonly IUnitOfWork _uow;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditLogService _audit;
    private readonly ILocalFileStorageAdapter _storage;
    private readonly StorageOptions _storageOptions;
    private readonly IAuthService _authService;
    private readonly IValidator<CreateUserRequest> _createValidator;
    private readonly IValidator<UpdateProfileRequest> _profileValidator;

    public UserManagementService(
        UserManager<ApplicationUser> userManager,
        AppDbContext db,
        IUnitOfWork uow,
        IDateTimeProvider clock,
        IAuditLogService audit,
        ILocalFileStorageAdapter storage,
        IOptions<StorageOptions> storageOptions,
        IAuthService authService,
        IValidator<CreateUserRequest> createValidator,
        IValidator<UpdateProfileRequest> profileValidator)
    {
        _userManager = userManager;
        _db = db;
        _uow = uow;
        _clock = clock;
        _audit = audit;
        _storage = storage;
        _storageOptions = storageOptions.Value;
        _authService = authService;
        _createValidator = createValidator;
        _profileValidator = profileValidator;
    }

    public async Task<PagedResult<UserSummaryDto>> GetUsersAsync(UsersFilterQuery query, CancellationToken ct = default)
    {
        var baseQuery =
            from u in _db.Users.AsNoTracking()
            join ur in _db.UserRoles.AsNoTracking() on u.Id equals ur.UserId
            join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id
            select new { User = u, RoleName = r.Name ?? string.Empty };

        if (!string.IsNullOrWhiteSpace(query.Role))
            baseQuery = baseQuery.Where(x => x.RoleName == query.Role.Trim());

        if (query.Status.HasValue)
            baseQuery = baseQuery.Where(x => x.User.Status == query.Status.Value);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            baseQuery = baseQuery.Where(x =>
                x.User.FirstName.ToLower().Contains(term) ||
                x.User.LastName.ToLower().Contains(term) ||
                (x.User.Email != null && x.User.Email.ToLower().Contains(term)));
        }

        var total = await baseQuery.CountAsync(ct);
        var items = await baseQuery
            .OrderByDescending(x => x.User.CreatedAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => new UserSummaryDto(
                x.User.Id,
                x.User.FirstName,
                x.User.LastName,
                x.User.Email ?? string.Empty,
                x.User.PhoneNumber,
                x.RoleName,
                x.User.Status,
                x.User.CollegeDetails,
                string.IsNullOrWhiteSpace(x.User.PhotoPath) ? null : $"/api/users/{x.User.Id}/photo",
                x.User.CreatedAtUtc))
            .ToListAsync(ct);

        var totalPages = (int)Math.Ceiling(total / (double)query.PageSize);
        return new PagedResult<UserSummaryDto>(items, query.Page, query.PageSize, total, totalPages);
    }

    public async Task<UserDetailDto> GetUserByIdAsync(Guid targetUserId, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        if (actorRole != UserRole.Admin.ToString() && targetUserId != actorUserId)
            throw new ForbiddenException("You can only view your own user details.");

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == targetUserId, ct)
                   ?? throw new NotFoundException("User", targetUserId);

        var role = await (from ur in _db.UserRoles
                          join r in _db.Roles on ur.RoleId equals r.Id
                          where ur.UserId == targetUserId
                          select r.Name).FirstOrDefaultAsync(ct) ?? "Student";

        StudentAcademicSummaryDto? studentSummary = null;
        if (role == UserRole.Student.ToString())
        {
            var profile = await _db.StudentProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.StudentId == targetUserId, ct);
            var trackIds = await _db.StudentTracks.AsNoTracking()
                .Where(st => st.StudentId == targetUserId)
                .Select(st => st.TrackId)
                .ToListAsync(ct);
            if (profile is not null)
            {
                studentSummary = new StudentAcademicSummaryDto(
                    profile.AcademicYear, profile.Semester, profile.CollegeDetails, profile.CurrentStreakDays, trackIds);
            }
        }

        return new UserDetailDto(
            user.Id,
            user.FirstName,
            user.LastName,
            user.Email ?? string.Empty,
            user.PhoneNumber,
            role,
            user.Status,
            user.CollegeDetails,
            string.IsNullOrWhiteSpace(user.PhotoPath) ? null : $"/api/users/{user.Id}/photo",
            user.CreatedAtUtc,
            studentSummary);
    }

    public async Task<UserDetailDto> CreateUserAsync(CreateUserRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        await _createValidator.ValidateAndThrowAsync(request, ct);

        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        if (await _db.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, ct))
            throw new ConflictException($"Email '{request.Email}' already exists.");

        var now = _clock.UtcNow;
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = request.Email.Trim(),
            Email = request.Email.Trim(),
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim(),
            CollegeDetails = string.IsNullOrWhiteSpace(request.CollegeDetails) ? null : request.CollegeDetails.Trim(),
            Status = UserStatus.Active,
            EmailConfirmed = true,
            CreatedAtUtc = now
        };

        await _uow.ExecuteInTransactionAsync(async token =>
        {
            var res = await _userManager.CreateAsync(user, request.Password);
            if (!res.Succeeded)
            {
                var errors = res.Errors
                    .GroupBy(_ => "password")
                    .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());
                throw new DomainValidationException("Failed to create user.", errors);
            }

            await _userManager.AddToRoleAsync(user, request.Role.ToString());

            if (request.Role == UserRole.Student)
            {
                _db.StudentProfiles.Add(new StudentProfile
                {
                    StudentId = user.Id,
                    AcademicYear = request.AcademicYear ?? 1,
                    Semester = request.Semester ?? 1,
                    CollegeDetails = (request.CollegeDetails ?? "Computer Science").Trim()
                });

                var freePlan = await _db.Plans.FirstOrDefaultAsync(p => p.Tier == PlanTier.Free && p.IsActive, token);
                if (freePlan is not null)
                {
                    _db.Subscriptions.Add(new Subscription
                    {
                        StudentId = user.Id,
                        PlanId = freePlan.Id,
                        StartDateUtc = now,
                        EndDateUtc = now.AddDays(freePlan.DurationDays),
                        Status = SubscriptionStatus.Active,
                        CreatedAtUtc = now
                    });
                }
            }
        }, ct);

        await _audit.LogAsync(actorUserId, "AdminCreatedUser", "User", user.Id.ToString(), new { user.Email, Role = request.Role.ToString() }, ipAddress, ct);
        return await GetUserByIdAsync(user.Id, actorUserId, UserRole.Admin.ToString(), ct);
    }

    public async Task<CurrentUserDto> UpdateOwnProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct = default)
    {
        await _profileValidator.ValidateAndThrowAsync(request, ct);

        await _uow.ExecuteInTransactionAsync(async token =>
        {
            var user = await _userManager.FindByIdAsync(userId.ToString())
                       ?? throw new NotFoundException("User", userId);

            user.FirstName = request.FirstName.Trim();
            user.LastName = request.LastName.Trim();
            user.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
            if (!string.IsNullOrWhiteSpace(request.CollegeDetails))
                user.CollegeDetails = request.CollegeDetails.Trim();
            user.UpdatedAtUtc = _clock.UtcNow;

            var profile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.StudentId == userId, token);
            if (profile is not null)
            {
                profile.UpdateAcademicInfo(
                    request.AcademicYear ?? profile.AcademicYear,
                    request.Semester ?? profile.Semester,
                    request.CollegeDetails ?? profile.CollegeDetails);
            }

            var res = await _userManager.UpdateAsync(user);
            if (!res.Succeeded)
                throw new DomainValidationException("Failed to update profile.");
        }, ct);

        return await _authService.GetCurrentUserAsync(userId, ct);
    }

    public async Task<string> UploadOwnPhotoAsync(Guid userId, Stream fileStream, string fileName, string contentType, long fileSize, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
                   ?? throw new NotFoundException("User", userId);

        var stored = await _storage.SaveFileAsync(
            fileStream,
            fileName,
            "avatars",
            AllowedPhotoExtensions,
            _storageOptions.MaxPhotoSizeBytes,
            contentType,
            ct);

        var oldPath = user.PhotoPath;
        user.PhotoPath = stored.StorageKey;
        user.UpdatedAtUtc = _clock.UtcNow;
        await _userManager.UpdateAsync(user);

        if (!string.IsNullOrWhiteSpace(oldPath))
            await _storage.DeleteIfExistsAsync(oldPath, ct);

        return $"/api/users/{user.Id}/photo";
    }

    public async Task<(Stream Stream, string ContentType, string FileName)> GetUserPhotoAsync(Guid targetUserId, CancellationToken ct = default)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == targetUserId, ct)
                   ?? throw new NotFoundException("User", targetUserId);
        if (string.IsNullOrWhiteSpace(user.PhotoPath))
            throw new NotFoundException("User photo not found.");

        var stream = await _storage.OpenReadAsync(user.PhotoPath, ct);
        var ext = Path.GetExtension(user.PhotoPath).ToLowerInvariant();
        var contentType = ext switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        };
        return (stream, contentType, $"avatar{ext}");
    }

    public async Task<UserSummaryDto> UpdateUserStatusAsync(Guid targetUserId, UpdateUserStatusRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        if (targetUserId == actorUserId && request.Status == UserStatus.Inactive)
            throw new ConflictException("Administrators cannot deactivate their own account.");

        ApplicationUser? user = null;
        string role = "Student";

        await _uow.ExecuteInTransactionAsync(async token =>
        {
            user = await _userManager.FindByIdAsync(targetUserId.ToString())
                   ?? throw new NotFoundException("User", targetUserId);

            user.Status = request.Status;
            user.UpdatedAtUtc = _clock.UtcNow;
            var res = await _userManager.UpdateAsync(user);
            if (!res.Succeeded)
                throw new DomainValidationException("Failed to update user status.");

            if (request.Status == UserStatus.Inactive)
            {
                var now = _clock.UtcNow;
                var activeTokens = await _db.RefreshTokens
                    .Where(r => r.UserId == targetUserId && r.RevokedAtUtc == null)
                    .ToListAsync(token);
                foreach (var rt in activeTokens)
                    rt.Revoke(now);
            }

            role = (await _userManager.GetRolesAsync(user)).SingleOrDefault() ?? "Student";
        }, ct);

        await _audit.LogAsync(actorUserId, "UserStatusChanged", "User", targetUserId.ToString(), new { Status = request.Status.ToString() }, ipAddress, ct);
        return AuthService.MapUserSummary(user!, role);
    }

    public async Task<UserSummaryDto> UpdateUserRoleAsync(Guid targetUserId, UpdateUserRoleRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        if (targetUserId == actorUserId)
            throw new ConflictException("Administrators cannot change their own role.");

        var user = await _userManager.FindByIdAsync(targetUserId.ToString())
                   ?? throw new NotFoundException("User", targetUserId);

        var currentRoles = await _userManager.GetRolesAsync(user);
        var newRoleName = request.Role.ToString();
        var now = _clock.UtcNow;

        await _uow.ExecuteInTransactionAsync(async token =>
        {
            if (currentRoles.Count > 0)
                await _userManager.RemoveFromRolesAsync(user, currentRoles);

            await _userManager.AddToRoleAsync(user, newRoleName);

            if (request.Role == UserRole.Student)
            {
                var hasProfile = await _db.StudentProfiles.AnyAsync(p => p.StudentId == user.Id, token);
                if (!hasProfile)
                {
                    _db.StudentProfiles.Add(new StudentProfile
                    {
                        StudentId = user.Id,
                        AcademicYear = 1,
                        Semester = 1,
                        CollegeDetails = user.CollegeDetails ?? "Computer Science"
                    });
                }
            }

            // Revoke all active refresh tokens on role change so stale sessions cannot persist with prior role
            var activeTokens = await _db.RefreshTokens
                .Where(r => r.UserId == targetUserId && r.RevokedAtUtc == null)
                .ToListAsync(token);
            foreach (var rt in activeTokens)
                rt.Revoke(now);
        }, ct);

        await _audit.LogAsync(actorUserId, "UserRoleChanged", "User", targetUserId.ToString(), new { OldRoles = currentRoles, NewRole = newRoleName }, ipAddress, ct);
        return AuthService.MapUserSummary(user, newRoleName);
    }

    public async Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken ct = default)
    {
        var counts = await _db.UserRoles.AsNoTracking()
            .GroupBy(ur => ur.RoleId)
            .Select(g => new { RoleId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RoleId, x => x.Count, ct);

        var roles = await _db.Roles.AsNoTracking()
            .OrderBy(r => r.Name)
            .ToListAsync(ct);

        return roles
            .Select(r => new RoleDto(r.Id, r.Name ?? string.Empty, counts.GetValueOrDefault(r.Id)))
            .ToList();
    }
}
