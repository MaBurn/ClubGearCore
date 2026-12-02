using System.Security.Claims;
using ClubGear.Data;
using ClubGear.Services.Abstractions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ClubGear.Services.Authorization;

public class DatabasePermissionService : IPermissionService, IUserRoleService
{
    private const string MasterAdminClaimType = "clubgear.system-role";
    private const string MasterAdminClaimValue = "master-admin";

    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<Models.ApplicationUser> _userManager;

    public DatabasePermissionService(ApplicationDbContext dbContext, UserManager<Models.ApplicationUser> userManager)
    {
        _dbContext = dbContext;
        _userManager = userManager;
    }

    public async Task<bool> HasPermissionAsync(ClaimsPrincipal user, string permissionKey, CancellationToken cancellationToken = default)
    {
        if (user.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        if (user.Claims.Any(c =>
            string.Equals(c.Type, MasterAdminClaimType, StringComparison.OrdinalIgnoreCase)
            && string.Equals(c.Value, MasterAdminClaimValue, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        if (user.Claims.Any(c => c.Type == "permission" && (c.Value == permissionKey || c.Value == PermissionKeys.Wildcard)))
        {
            return true;
        }

        var roleNames = await ResolveRoleNamesAsync(user);

        if (roleNames.Count == 0)
        {
            return false;
        }

        return await _dbContext.RolePermissions
            .AsNoTracking()
            .AnyAsync(
                rp => roleNames.Contains(rp.RoleName) &&
                      (rp.PermissionKey == permissionKey || rp.PermissionKey == PermissionKeys.Wildcard),
                cancellationToken);
    }

    public async Task<bool> IsInRoleAsync(ClaimsPrincipal user, string roleName, CancellationToken cancellationToken = default)
    {
        // API keys are service accounts and never hold roles, whatever claims they carry.
        if (user.Identity?.IsAuthenticated != true
            || string.IsNullOrWhiteSpace(roleName)
            || user.HasClaim(c => c.Type == Core.ApiKeyService.ServiceAccountClaimType))
        {
            return false;
        }

        var roleNames = await ResolveRoleNamesAsync(user);
        return roleNames.Contains(roleName, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyList<string>> GetRoleNamesAsync(CancellationToken cancellationToken = default)
    {
        var names = await _dbContext.Roles
            .AsNoTracking()
            .Where(r => r.Name != null)
            .Select(r => r.Name!)
            .ToListAsync(cancellationToken);

        // Ordered in memory: SQLite cannot ORDER BY a culture-aware comparison.
        return names.Order(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    /// <summary>
    /// Role claims from the cookie merged with the DB roles. The DB merge prevents stale sign-in
    /// cookies from causing false AccessDenied responses after role changes (e.g., bootstrap admin
    /// assignment). Callers must check authentication first.
    /// </summary>
    private async Task<List<string>> ResolveRoleNamesAsync(ClaimsPrincipal user)
    {
        var roleNames = user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();

        var appUser = await _userManager.GetUserAsync(user);
        if (appUser is not null)
        {
            var dbRoles = await _userManager.GetRolesAsync(appUser);
            roleNames.AddRange(dbRoles.Where(r => !string.IsNullOrWhiteSpace(r)));
        }

        return roleNames.Distinct().ToList();
    }
}
