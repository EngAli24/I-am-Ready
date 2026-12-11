using IAmReady.Application.Common.Models;
using IAmReady.Application.Features.Users;

namespace IAmReady.Application.Features.Auth;

public sealed record AuthIssueResult(
    AuthResponse Response,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc);

public interface IAuthService
{
    Task<AuthIssueResult> RegisterStudentAsync(RegisterStudentRequest request, string? ipAddress, CancellationToken ct = default);
    Task<AuthIssueResult> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken ct = default);
    Task<AuthIssueResult> RefreshAsync(string rawRefreshToken, string? ipAddress, CancellationToken ct = default);
    Task LogoutAsync(string? rawRefreshToken, Guid? currentUserId, CancellationToken ct = default);
    Task<CurrentUserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct = default);
}

public interface IUserManagementService
{
    Task<PagedResult<UserSummaryDto>> GetUsersAsync(UsersFilterQuery query, CancellationToken ct = default);
    Task<UserDetailDto> GetUserByIdAsync(Guid targetUserId, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<UserDetailDto> CreateUserAsync(CreateUserRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default);
    Task<CurrentUserDto> UpdateOwnProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct = default);
    Task<string> UploadOwnPhotoAsync(Guid userId, Stream fileStream, string fileName, string contentType, long fileSize, CancellationToken ct = default);
    Task<(Stream Stream, string ContentType, string FileName)> GetUserPhotoAsync(Guid targetUserId, CancellationToken ct = default);
    Task<UserSummaryDto> UpdateUserStatusAsync(Guid targetUserId, UpdateUserStatusRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default);
    Task<UserSummaryDto> UpdateUserRoleAsync(Guid targetUserId, UpdateUserRoleRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default);
    Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken ct = default);
}
