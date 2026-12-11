using System.Security.Claims;
using IAmReady.Domain.Enums;
using IAmReady.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace IAmReady.API.Authorization;

public sealed class ActiveUserRequirement : IAuthorizationRequirement;

public sealed class ActiveUserAuthorizationHandler : AuthorizationHandler<ActiveUserRequirement>
{
    private readonly AppDbContext _db;

    public ActiveUserAuthorizationHandler(AppDbContext db)
    {
        _db = db;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ActiveUserRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var userIdRaw = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? context.User.FindFirstValue("sub");

        if (!Guid.TryParse(userIdRaw, out var userId))
        {
            return;
        }

        var userState = await _db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.Status,
                CurrentRole = (from ur in _db.UserRoles
                               join r in _db.Roles on ur.RoleId equals r.Id
                               where ur.UserId == u.Id
                               select r.Name).FirstOrDefault()
            })
            .FirstOrDefaultAsync();

        if (userState is null || userState.Status != UserStatus.Active)
        {
            context.Fail();
            return;
        }

        var tokenRole = context.User.FindFirstValue(ClaimTypes.Role)
                        ?? context.User.FindFirstValue("role");

        if (string.IsNullOrWhiteSpace(userState.CurrentRole) ||
            string.IsNullOrWhiteSpace(tokenRole) ||
            !string.Equals(userState.CurrentRole, tokenRole, StringComparison.OrdinalIgnoreCase))
        {
            context.Fail();
            return;
        }

        context.Succeed(requirement);
    }
}
