namespace ClubGear.Services.Core;

/// <summary>
/// Settings that hold a credential. The administration never sends their value to the browser and an
/// empty submission keeps the stored one, so a password cannot be read from the page source or lost by
/// saving a form without retyping it.
/// </summary>
public static class ConfigSecrets
{
    private static readonly HashSet<(string Section, string Name)> Secrets = new()
    {
        ("Email", "Password"),
        ("Email", "ImapPassword"),
    };

    public static bool IsSecret(string? section, string? name)
        => section is not null && name is not null
            && Secrets.Any(s => string.Equals(s.Section, section, StringComparison.OrdinalIgnoreCase)
                && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
}
