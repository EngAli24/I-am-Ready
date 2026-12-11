using IAmReady.Application.Common.Options;
using IAmReady.Application.Features.Auth;
using IAmReady.Application.Features.Users;
using IAmReady.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using System.Security.Claims;

namespace IAmReady.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private const string RefreshCookieName = "iamready_refresh";
    private readonly IAuthService _authService;
    private readonly IHostEnvironment _env;
    private readonly HashSet<string> _allowedOrigins;

    public AuthController(IAuthService authService, IHostEnvironment env, IConfiguration config)
    {
        _authService = authService;
        _env = env;
        _allowedOrigins = (config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? ["http://localhost:5173"])
            .Select(o => o.TrimEnd('/'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterStudentRequest request, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _authService.RegisterStudentAsync(request, ip, ct);
        SetRefreshCookie(result.RefreshToken, result.RefreshTokenExpiresAtUtc);
        return StatusCode(StatusCodes.Status201Created, result.Response);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _authService.LoginAsync(request, ip, ct);
        SetRefreshCookie(result.RefreshToken, result.RefreshTokenExpiresAtUtc);
        return Ok(result.Response);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("refresh")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken ct)
    {
        EnsureValidCsrfOriginIfPresent();
        var raw = Request.Cookies[RefreshCookieName] ?? string.Empty;
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _authService.RefreshAsync(raw, ip, ct);
        SetRefreshCookie(result.RefreshToken, result.RefreshTokenExpiresAtUtc);
        return Ok(result.Response);
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        EnsureValidCsrfOriginIfPresent();
        var raw = Request.Cookies[RefreshCookieName];
        var userIdRaw = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        Guid? userId = Guid.TryParse(userIdRaw, out var parsed) ? parsed : null;

        await _authService.LogoutAsync(raw, userId, ct);
        Response.Cookies.Delete(RefreshCookieName, BuildCookieOptions(DateTime.UtcNow.AddDays(-1)));
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(CurrentUserDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CurrentUserDto>> Me(CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _authService.GetCurrentUserAsync(userId, ct));
    }

    private void SetRefreshCookie(string token, DateTime expiresAtUtc)
    {
        Response.Cookies.Append(RefreshCookieName, token, BuildCookieOptions(expiresAtUtc));
    }

    private void EnsureValidCsrfOriginIfPresent()
    {
        var origin = Request.Headers.Origin.FirstOrDefault();
        var candidate = origin;
        if (string.IsNullOrWhiteSpace(candidate))
        {
            var referer = Request.Headers.Referer.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(referer) && Uri.TryCreate(referer, UriKind.Absolute, out var refUri))
                candidate = refUri.GetLeftPart(UriPartial.Authority);
        }

        if (string.IsNullOrWhiteSpace(candidate))
            return;

        var normalized = candidate.TrimEnd('/');
        var selfAuthority = Request.Host.HasValue ? $"{Request.Scheme}://{Request.Host.Value}".TrimEnd('/') : string.Empty;
        var matchesSelf = !string.IsNullOrEmpty(selfAuthority) &&
                          string.Equals(normalized, selfAuthority, StringComparison.OrdinalIgnoreCase);
        var isDevLoopback = _env.IsDevelopment() &&
                            Uri.TryCreate(normalized, UriKind.Absolute, out var candidateUri) &&
                            candidateUri.IsLoopback;

        if (!matchesSelf && !isDevLoopback && !_allowedOrigins.Contains(normalized))
        {
            throw new IAmReady.Domain.Common.ForbiddenException("Cross-site cookie request blocked by CSRF origin policy.");
        }
    }

    private CookieOptions BuildCookieOptions(DateTime expiresAtUtc) => new()
    {
        HttpOnly = true,
        Secure = !_env.IsDevelopment() && !_env.IsEnvironment("Testing"),
        SameSite = SameSiteMode.Lax,
        Expires = expiresAtUtc,
        Path = "/api/auth"
    };
}

[ApiController]
[Route("api/users")]
public sealed class UsersController : ControllerBase
{
    private readonly IUserManagementService _users;

    public UsersController(IUserManagementService users)
    {
        _users = users;
    }

    [HttpGet]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> GetAll([FromQuery] UsersFilterQuery query, CancellationToken ct) =>
        Ok(await _users.GetUsersAsync(query, ct));

    [HttpGet("{id:guid}")]
    [Authorize]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var actorRole = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _users.GetUserByIdAsync(id, actorId, actorRole, ct));
    }

    [HttpPost]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Create([FromBody] CreateUserRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var created = await _users.CreateUserAsync(request, actorId, ip, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("me/profile")]
    [Authorize]
    public async Task<IActionResult> UpdateOwnProfile([FromBody] UpdateProfileRequest request, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _users.UpdateOwnProfileAsync(userId, request, ct));
    }

    [HttpPost("me/photo")]
    [Authorize]
    [RequestSizeLimit(3_000_000)]
    public async Task<IActionResult> UploadOwnPhoto(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new ProblemDetails { Title = "Validation Failed", Detail = "Photo file is required." });

        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        await using var stream = file.OpenReadStream();
        var photoUrl = await _users.UploadOwnPhotoAsync(userId, stream, file.FileName, file.ContentType, file.Length, ct);
        return Ok(new { photoUrl });
    }

    [HttpGet("{id:guid}/photo")]
    [Authorize]
    public async Task<IActionResult> GetPhoto(Guid id, CancellationToken ct)
    {
        var (stream, contentType, fileName) = await _users.GetUserPhotoAsync(id, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(stream, contentType, fileName);
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateUserStatusRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        return Ok(await _users.UpdateUserStatusAsync(id, request, actorId, ip, ct));
    }

    [HttpPut("{id:guid}/role")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> UpdateRole(Guid id, [FromBody] UpdateUserRoleRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        return Ok(await _users.UpdateUserRoleAsync(id, request, actorId, ip, ct));
    }
}

[ApiController]
[Route("api/roles")]
[Authorize(Policy = "RequireAdmin")]
public sealed class RolesController : ControllerBase
{
    private readonly IUserManagementService _users;

    public RolesController(IUserManagementService users)
    {
        _users = users;
    }

    [HttpGet]
    public async Task<IActionResult> GetRoles(CancellationToken ct) =>
        Ok(await _users.GetRolesAsync(ct));
}
