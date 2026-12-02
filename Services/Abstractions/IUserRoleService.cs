using System.Security.Claims;

namespace ClubGear.Services.Abstractions;

/// <summary>
/// CORE-54. Literal role membership of a user. Master-admin does not imply any role; jobs and
/// API keys hold none.
/// </summary>
public interface IUserRoleService
{
    Task<bool> IsInRoleAsync(ClaimsPrincipal user, string roleName, CancellationToken cancellationToken = default);

    /// <summary>All Identity role names, ordered by name.</summary>
    Task<IReadOnlyList<string>> GetRoleNamesAsync(CancellationToken cancellationToken = default);
}
