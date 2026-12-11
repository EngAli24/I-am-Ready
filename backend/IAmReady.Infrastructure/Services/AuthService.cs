using System.Data;
using FluentValidation;
using IAmReady.Application.Common.Interfaces;
using IAmReady.Application.Features.Auth;
using IAmReady.Domain.Common;
using IAmReady.Domain.Entities.Commercial;
using IAmReady.Domain.Entities.Identity;
using IAmReady.Domain.Enums;
using IAmReady.Infrastructure.Identity;
using IAmReady.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IAmReady.Infrastructure.Services;

public sealed class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _db;
    private readonly IUnitOfWork _uow;
    private readonly IJwtTokenService _jwt;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditLogService _audit;
    private readonly IValidator<RegisterStudentRequest> _registerValidator;
    private readonly IValidator<LoginRequest> _loginValidator;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        AppDbContext db,
        IUnitOfWork uow,
        IJwtTokenService jwt,
        IDateTimeProvider clock,
        IAuditLogService audit,
        IValidator<RegisterStudentRequest> registerValidator,
        IValidator<LoginRequest> loginValidator)
    {
        _userManager = userManager;
        _db = db;
        _uow = uow;
        _jwt = jwt;
        _clock = clock;
        _audit = audit;
        _registerValidator = registerValidator;
        _loginValidator = loginValidator;
    }

    public async Task<AuthIssueResult> RegisterStudentAsync(
        RegisterStudentRequest request,
        string? ipAddress,
        CancellationToken ct = default)
    {
        await _registerValidator.ValidateAndThrowAsync(request, ct);

        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var exists = await _db.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, ct);
        if (exists)
            throw new ConflictException($"Email '{request.Email}' is already registered.");

        if (request.TrackIds is { Count: > 0 })
        {
            var validTrackCount = await _db.Tracks.CountAsync(t => request.TrackIds.Contains(t.Id), ct);
            if (validTrackCount != request.TrackIds.Distinct().Count())
                throw new DomainValidationException("One or more selected tracks do not exist.");
        }

        var now = _clock.UtcNow;
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = request.Email.Trim(),
            Email = request.Email.Trim(),
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim(),
            CollegeDetails = request.CollegeDetails.Trim(),
            Status = UserStatus.Active,
            EmailConfirmed = true,
            CreatedAtUtc = now
        };

        var (rawRefresh, refreshHash, refreshExpires) = _jwt.GenerateRefreshToken(now);

        await _uow.ExecuteInTransactionAsync(async token =>
        {
            var createResult = await _userManager.CreateAsync(user, request.Password);
            if (!createResult.Succeeded)
            {
                var errors = createResult.Errors
                    .GroupBy(_ => "password")
                    .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());
                throw new DomainValidationException("User registration failed.", errors);
            }

            // Public registration ALWAYS assigns Student role only.
            var roleResult = await _userManager.AddToRoleAsync(user, UserRole.Student.ToString());
            if (!roleResult.Succeeded)
                throw new InvalidOperationException("Failed to assign Student role.");

            var profile = new StudentProfile
            {
                StudentId = user.Id,
                AcademicYear = request.AcademicYear,
                Semester = request.Semester,
                CollegeDetails = request.CollegeDetails.Trim()
            };
            _db.StudentProfiles.Add(profile);

            if (request.TrackIds is { Count: > 0 })
            {
                foreach (var trackId in request.TrackIds.Distinct())
                {
                    _db.StudentTracks.Add(new Domain.Entities.Academic.StudentTrack
                    {
                        StudentId = user.Id,
                        TrackId = trackId,
                        JoinedAtUtc = now
                    });
                }
            }

            // Assign default Free plan subscription if Free plan is seeded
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

            _db.RefreshTokens.Add(new RefreshToken
            {
                UserId = user.Id,
                TokenHash = refreshHash,
                ExpiresAtUtc = refreshExpires,
                CreatedAtUtc = now,
                CreatedByIp = ipAddress
            });
        }, ct);

        await _audit.LogAsync(user.Id, "StudentRegistered", "User", user.Id.ToString(), new { user.Email }, ipAddress, ct);

        var (accessToken, accessExp) = _jwt.GenerateAccessToken(user, UserRole.Student.ToString(), now);
        var summary = MapUserSummary(user, UserRole.Student.ToString());
        return new AuthIssueResult(new AuthResponse(accessToken, accessExp, summary), rawRefresh, refreshExpires);
    }

    public async Task<AuthIssueResult> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken ct = default)
    {
        await _loginValidator.ValidateAndThrowAsync(request, ct);

        var user = await _userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
            throw new UnauthorizedAccessException("Invalid email or password.");

        if (await _userManager.IsLockedOutAsync(user))
            throw new ForbiddenException("Account is temporarily locked due to repeated failed login attempts.");

        var passwordValid = await _userManager.CheckPasswordAsync(user, request.Password);
        if (!passwordValid)
        {
            await _userManager.AccessFailedAsync(user);
            throw new UnauthorizedAccessException("Invalid email or password.");
        }

        if (user.Status != UserStatus.Active)
            throw new ForbiddenException("Your account is inactive. Please contact an administrator.");

        await _userManager.ResetAccessFailedCountAsync(user);

        var roles = await _userManager.GetRolesAsync(user);
        var role = roles.SingleOrDefault()
                   ?? throw new ForbiddenException("Account has no assigned role.");

        var now = _clock.UtcNow;
        var (accessToken, accessExp) = _jwt.GenerateAccessToken(user, role, now);
        var (rawRefresh, refreshHash, refreshExpires) = _jwt.GenerateRefreshToken(now);

        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshHash,
            ExpiresAtUtc = refreshExpires,
            CreatedAtUtc = now,
            CreatedByIp = ipAddress
        });
        await _db.SaveChangesAsync(ct);

        return new AuthIssueResult(
            new AuthResponse(accessToken, accessExp, MapUserSummary(user, role)),
            rawRefresh,
            refreshExpires);
    }

    public async Task<AuthIssueResult> RefreshAsync(string rawRefreshToken, string? ipAddress, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
            throw new UnauthorizedAccessException("Refresh token is missing.");

        var now = _clock.UtcNow;
        var hash = _jwt.HashToken(rawRefreshToken);

        RefreshToken? existing = null;
        string? rawNew = null;
        DateTime newExpires = default;
        ApplicationUser? user = null;
        string? role = null;
        var reuseDetected = false;
        Guid? reusedTokenId = null;
        Guid? reusedUserId = null;

        await _uow.ExecuteInTransactionAsync(async token =>
        {
            await AcquireRefreshLockAsync(hash, token);

            existing = await _db.RefreshTokens.FirstOrDefaultAsync(r => r.TokenHash == hash, token);
            if (existing is null)
                throw new UnauthorizedAccessException("Invalid refresh token.");

            if (existing.IsRevoked)
            {
                // Token reuse detected: revoke all active tokens for this user atomically
                var activeTokens = await _db.RefreshTokens
                    .Where(r => r.UserId == existing.UserId && r.RevokedAtUtc == null)
                    .ToListAsync(token);
                foreach (var active in activeTokens)
                    active.Revoke(now);

                reuseDetected = true;
                reusedTokenId = existing.Id;
                reusedUserId = existing.UserId;
                return;
            }

            if (existing.IsExpired(now))
                throw new UnauthorizedAccessException("Refresh token has expired.");

            user = await _userManager.FindByIdAsync(existing.UserId.ToString());
            if (user is null)
                throw new UnauthorizedAccessException("User not found.");

            if (user.Status != UserStatus.Active)
                throw new ForbiddenException("Account is inactive.");

            var roles = await _userManager.GetRolesAsync(user);
            role = roles.SingleOrDefault() ?? throw new ForbiddenException("Account has no assigned role.");

            (rawNew, var newHash, newExpires) = _jwt.GenerateRefreshToken(now);
            existing.Revoke(now, newHash);
            _db.RefreshTokens.Add(new RefreshToken
            {
                UserId = user.Id,
                TokenHash = newHash,
                ExpiresAtUtc = newExpires,
                CreatedAtUtc = now,
                CreatedByIp = ipAddress
            });
        }, ct);

        if (reuseDetected)
        {
            await _audit.LogAsync(reusedUserId, "RefreshTokenReuseDetected", "RefreshToken", reusedTokenId?.ToString() ?? string.Empty, null, ipAddress, ct);
            throw new UnauthorizedAccessException("Refresh token reuse detected. Please sign in again.");
        }

        var (accessToken, accessExp) = _jwt.GenerateAccessToken(user!, role!, now);
        return new AuthIssueResult(
            new AuthResponse(accessToken, accessExp, MapUserSummary(user!, role!)),
            rawNew!,
            newExpires);
    }

    private async Task AcquireRefreshLockAsync(string tokenHash, CancellationToken ct)
    {
        if (!_db.Database.IsSqlServer())
            return;

        var lockResource = $"auth-refresh:{tokenHash}";
        var resultParam = new SqlParameter("@Result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await _db.Database.ExecuteSqlRawAsync(
            "EXEC @Result = sp_getapplock @Resource = @p0, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;",
            [new SqlParameter("@p0", lockResource), resultParam],
            ct);

        var lockCode = resultParam.Value is int i ? i : -999;
        if (lockCode < 0)
            throw new UnauthorizedAccessException("Concurrent refresh collision detected. Please retry.");
    }

    public async Task LogoutAsync(string? rawRefreshToken, Guid? currentUserId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        if (!string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            var hash = _jwt.HashToken(rawRefreshToken);
            var token = await _db.RefreshTokens.FirstOrDefaultAsync(r => r.TokenHash == hash, ct);
            if (token is not null && !token.IsRevoked)
            {
                token.Revoke(now);
                await _db.SaveChangesAsync(ct);
                return;
            }
        }

        if (currentUserId.HasValue)
        {
            var tokens = await _db.RefreshTokens
                .Where(r => r.UserId == currentUserId.Value && r.RevokedAtUtc == null)
                .ToListAsync(ct);
            foreach (var t in tokens) t.Revoke(now);
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task<CurrentUserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw new NotFoundException("User", userId);

        var role = await (from ur in _db.UserRoles
                          join r in _db.Roles on ur.RoleId equals r.Id
                          where ur.UserId == userId
                          select r.Name).FirstOrDefaultAsync(ct) ?? "Student";

        StudentAcademicSummaryDto? studentSummary = null;
        ActivePlanSummaryDto? activePlan = null;

        if (role == UserRole.Student.ToString())
        {
            var profile = await _db.StudentProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.StudentId == userId, ct);
            var trackIds = await _db.StudentTracks.AsNoTracking()
                .Where(st => st.StudentId == userId)
                .Select(st => st.TrackId)
                .ToListAsync(ct);

            if (profile is not null)
            {
                studentSummary = new StudentAcademicSummaryDto(
                    profile.AcademicYear,
                    profile.Semester,
                    profile.CollegeDetails,
                    profile.CurrentStreakDays,
                    trackIds);
            }

            var now = _clock.UtcNow;
            var sub = await _db.Subscriptions.AsNoTracking()
                .Include(s => s.Plan)
                .Where(s => s.StudentId == userId && s.Status == SubscriptionStatus.Active && s.EndDateUtc > now)
                .FirstOrDefaultAsync(ct);

            if (sub is not null)
            {
                activePlan = new ActivePlanSummaryDto(
                    sub.Id,
                    sub.PlanId,
                    sub.Plan.Name,
                    sub.Plan.Tier,
                    sub.Plan.PriceInEgp,
                    sub.Plan.DailyPracticeAttempts,
                    sub.Plan.IsUnlimitedPractice,
                    sub.StartDateUtc,
                    sub.EndDateUtc,
                    sub.CancelAtPeriodEnd);
            }
        }

        return new CurrentUserDto(
            user.Id,
            user.FirstName,
            user.LastName,
            user.Email ?? string.Empty,
            user.PhoneNumber,
            role,
            user.Status,
            user.CollegeDetails,
            string.IsNullOrWhiteSpace(user.PhotoPath) ? null : $"/api/users/{user.Id}/photo",
            studentSummary,
            activePlan);
    }

    internal static UserSummaryDto MapUserSummary(ApplicationUser user, string role) => new(
        user.Id,
        user.FirstName,
        user.LastName,
        user.Email ?? string.Empty,
        user.PhoneNumber,
        role,
        user.Status,
        user.CollegeDetails,
        string.IsNullOrWhiteSpace(user.PhotoPath) ? null : $"/api/users/{user.Id}/photo",
        user.CreatedAtUtc);
}
