using System.Text.RegularExpressions;
using ClubGear.Plugin.Contracts;

namespace ClubGear.Services.Plugins.Manifest;

/// <summary>
/// CORE-04. The one set of rules for declared notification kinds, shared by
/// <see cref="PluginManifestParser"/> (plugin.json at install) and the plugin loader (the code
/// manifest at load), so neither path accepts what the other rejects.
/// </summary>
public static partial class PluginNotificationKindRules
{
    public const string InboxChannel = "inapp";

    /// <summary>
    /// Validates <paramref name="kinds"/>, appends every error to <paramref name="errors"/> and
    /// returns the kinds with <c>inapp</c> removed from their default channels (the inbox is
    /// always delivered and is never a choice).
    /// </summary>
    public static IReadOnlyList<PluginNotificationKind> Normalize(
        IReadOnlyList<PluginNotificationKind>? kinds,
        List<string> errors)
    {
        if (kinds is null || kinds.Count == 0)
        {
            return Array.Empty<PluginNotificationKind>();
        }

        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<PluginNotificationKind>(kinds.Count);
        foreach (var kind in kinds)
        {
            if (kind is null)
            {
                errors.Add("Benachrichtigungsart darf nicht leer sein.");
                continue;
            }

            if (string.IsNullOrEmpty(kind.Key) || !KeyPattern().IsMatch(kind.Key))
            {
                errors.Add($"Ungültiger Schlüssel fuer Benachrichtigungsart: '{kind.Key}'. Erlaubt ist ^[a-z0-9][a-z0-9.-]{{0,63}}$.");
            }

            if (!string.IsNullOrEmpty(kind.Key) && !seenKeys.Add(kind.Key))
            {
                errors.Add($"Benachrichtigungsart '{kind.Key}' ist mehrfach deklariert.");
            }

            if (string.IsNullOrWhiteSpace(kind.DisplayName) || kind.DisplayName.Length > 100)
            {
                errors.Add($"Benachrichtigungsart '{kind.Key}' braucht einen Anzeigenamen mit 1 bis 100 Zeichen.");
            }

            var channels = new List<string>();
            foreach (var channel in kind.DefaultChannels ?? Array.Empty<string>())
            {
                if (string.IsNullOrEmpty(channel) || !ChannelPattern().IsMatch(channel))
                {
                    errors.Add($"Benachrichtigungsart '{kind.Key}' nennt den ungültigen Kanal '{channel}'.");
                }
                else if (!string.Equals(channel, InboxChannel, StringComparison.OrdinalIgnoreCase))
                {
                    channels.Add(channel);
                }
            }

            result.Add(kind with { DefaultChannels = channels });
        }

        return result;
    }

    [GeneratedRegex(@"^[a-z0-9][a-z0-9.-]{0,63}\z")]
    private static partial Regex KeyPattern();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._:-]{0,99}\z")]
    private static partial Regex ChannelPattern();
}
