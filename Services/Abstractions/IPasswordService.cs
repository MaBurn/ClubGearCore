using System.Security.Claims;

namespace ClubGear.Services.Abstractions;

public sealed record PasswordOutcome(bool Succeeded, IReadOnlyList<string> Errors)
{
    public static PasswordOutcome Ok { get; } = new(true, Array.Empty<string>());

    public static PasswordOutcome Fail(params string[] errors) => new(false, errors);
}

/// <summary>
/// Setting and changing one's own password: change while signed in, and "forgot password" by mail for
/// everyone else. Works the same for accounts that use an external login and never had a local password.
/// </summary>
public interface IPasswordService
{
    /// <summary>Whether the account already has a local password (else the change form sets a first one).</summary>
    Task<bool> HasPasswordAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default);

    /// <summary>
    /// Changes the password of the signed-in account (needs the current one) or sets a first one when
    /// the account has none, and keeps the current session signed in.
    /// </summary>
    Task<PasswordOutcome> ChangeAsync(ClaimsPrincipal principal, string? currentPassword, string newPassword, string confirmPassword, CancellationToken cancellationToken = default);

    /// <summary>
    /// Mails a reset link when an account with this address exists, and does nothing visible otherwise:
    /// the caller must answer the same way in both cases. The link is built from the configured public
    /// address plus the path <paramref name="resetPathFactory"/> returns for (email, encodedToken); with
    /// no valid public address nothing is sent, because a request header could point the link elsewhere.
    /// </summary>
    Task RequestResetAsync(string email, Func<string, string, string> resetPathFactory, CancellationToken cancellationToken = default);

    /// <summary>Sets a new password from a reset link. Every link problem gives the same answer.</summary>
    Task<PasswordOutcome> ResetAsync(string email, string encodedToken, string newPassword, string confirmPassword, CancellationToken cancellationToken = default);
}
