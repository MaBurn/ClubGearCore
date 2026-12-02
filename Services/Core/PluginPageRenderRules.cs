using System.Text.Json;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;

namespace ClubGear.Services.Core;

/// <summary>
/// Pure render rules for generic plugin pages. The views and <see cref="PluginPageService"/> both
/// call these, so each rule lives in one place.
/// </summary>
public static class PluginPageRenderRules
{
    private static readonly Version EmptyAvailableCommandsMeansNone = new(1, 20, 0);

    /// <summary>
    /// The row commands a row offers: <c>null</c> means all (key missing or <c>null</c>), otherwise
    /// the trimmed comma-separated keys. An empty or whitespace value gives an empty set; rows of
    /// plugins below contract 1.20.0 never reach this with one (see <see cref="NormalizeRows"/>).
    /// </summary>
    public static IReadOnlySet<string>? ParseAvailableCommands(IReadOnlyDictionary<string, string?> row)
    {
        ArgumentNullException.ThrowIfNull(row);

        if (!row.TryGetValue(PluginPageRowKeys.AvailableCommands, out var value) || value is null)
        {
            return null;
        }

        return value
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Longest disabled-command reason the host shows; plugin text beyond it is cut.</summary>
    public const int MaxDisabledReasonLength = 200;

    /// <summary>
    /// The commands a row shows disabled, with their reason, from the row's
    /// <see cref="PluginPageRowKeys.DisabledCommands"/> JSON object. Missing or invalid JSON gives
    /// none; entries whose value is not a string are ignored; reasons are capped at
    /// <see cref="MaxDisabledReasonLength"/>. Display only: the views encode the reason.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ParseDisabledCommands(IReadOnlyDictionary<string, string?> row)
    {
        ArgumentNullException.ThrowIfNull(row);

        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!row.TryGetValue(PluginPageRowKeys.DisabledCommands, out var json) || string.IsNullOrWhiteSpace(json))
        {
            return result;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return result;
            }

            foreach (var entry in document.RootElement.EnumerateObject())
            {
                if (entry.Value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(entry.Name))
                {
                    var reason = entry.Value.GetString()!.Trim();
                    result[entry.Name.Trim()] = reason.Length > MaxDisabledReasonLength
                        ? reason[..MaxDisabledReasonLength]
                        : reason;
                }
            }
        }
        catch (JsonException)
        {
            result.Clear();
        }

        return result;
    }

    /// <summary>
    /// Splits the rows into table groups. With any <see cref="PluginPageRowKeys.GroupKey"/>, each
    /// contiguous run of one key is a group whose first row is its header (rows without a key form
    /// header-less groups). Otherwise the legacy rule: a row with a non-empty
    /// <see cref="PluginPageRowKeys.GroupTitle"/> starts a new group and is its header; a page with
    /// neither is one group.
    /// </summary>
    public static IReadOnlyList<PluginPageRowGroup> Group(IReadOnlyList<IReadOnlyDictionary<string, string?>> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        static string? NonBlank(IReadOnlyDictionary<string, string?> row, string key)
            => row.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

        var byGroupKey = rows.Any(row => NonBlank(row, PluginPageRowKeys.GroupKey) is not null);
        var groups = new List<PluginPageRowGroup>();
        List<IReadOnlyDictionary<string, string?>>? current = null;
        string? currentKey = null;

        foreach (var row in rows)
        {
            if (byGroupKey)
            {
                var key = NonBlank(row, PluginPageRowKeys.GroupKey);
                if (current is null || !string.Equals(key, currentKey, StringComparison.Ordinal))
                {
                    current = [];
                    currentKey = key;
                    groups.Add(new PluginPageRowGroup(key, key is null ? null : NonBlank(row, PluginPageRowKeys.GroupTitle), key is not null, current));
                }
            }
            else
            {
                var title = NonBlank(row, PluginPageRowKeys.GroupTitle);
                if (title is not null || current is null)
                {
                    current = [];
                    groups.Add(new PluginPageRowGroup(null, title, title is not null, current));
                }
            }

            current.Add(row);
        }

        return groups;
    }

    /// <summary>
    /// Applies the version-gated <c>AvailableCommands = ""</c> rule once: for a plugin that declares
    /// a contract below 1.20.0 an empty value keeps its old meaning "all", so the key is dropped.
    /// </summary>
    public static IReadOnlyList<IReadOnlyDictionary<string, string?>> NormalizeRows(
        IReadOnlyList<IReadOnlyDictionary<string, string?>> rows,
        Version requiredContractVersion)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(requiredContractVersion);

        if (requiredContractVersion >= EmptyAvailableCommandsMeansNone)
        {
            return rows;
        }

        static bool HasEmptyValue(IReadOnlyDictionary<string, string?> row)
            => row.TryGetValue(PluginPageRowKeys.AvailableCommands, out var value)
                && value is not null
                && string.IsNullOrWhiteSpace(value);

        if (!rows.Any(HasEmptyValue))
        {
            return rows;
        }

        return rows.Select(row => HasEmptyValue(row) ? WithoutAvailableCommands(row) : row).ToList();
    }

    /// <summary>
    /// The columns one group shows, in the user's order. A column is shown when the user wants it
    /// (<see cref="IsWanted"/>) and it is locked, has data in <paramref name="groupRows"/>, or hosts
    /// an inline-create field. Stored keys the definition does not declare are ignored.
    /// </summary>
    public static IReadOnlyList<PluginPageColumn> ResolveColumns(
        PluginPageDefinition definition,
        PluginPageColumnPreferenceState? preference,
        IReadOnlyList<IReadOnlyDictionary<string, string?>> groupRows,
        IReadOnlySet<string> inlineFieldColumns)
    {
        ArgumentNullException.ThrowIfNull(groupRows);
        ArgumentNullException.ThrowIfNull(inlineFieldColumns);

        bool HasData(PluginPageColumn column)
            => groupRows.Any(row => !string.IsNullOrWhiteSpace(row.TryGetValue(column.Key, out var value) ? value : null));

        return OrderColumns(definition, preference)
            .Where(column => IsWanted(column, preference)
                && (column.Locked || HasData(column) || inlineFieldColumns.Contains(column.Key)))
            .ToList();
    }

    /// <summary>
    /// Every declared column in the user's order: the stored order (declared keys only, first
    /// occurrence), with each column missing from it inserted after its nearest preceding declared
    /// column, or at the start. Without a stored order this is the declaration order.
    /// </summary>
    public static IReadOnlyList<PluginPageColumn> OrderColumns(
        PluginPageDefinition definition,
        PluginPageColumnPreferenceState? preference)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var declared = definition.Columns;
        if (preference?.Order is not { } order)
        {
            return declared;
        }

        var byKey = new Dictionary<string, PluginPageColumn>(StringComparer.OrdinalIgnoreCase);
        foreach (var column in declared)
        {
            byKey.TryAdd(column.Key, column);
        }

        var result = new List<PluginPageColumn>();
        foreach (var key in order)
        {
            if (byKey.TryGetValue(key, out var column) && !result.Contains(column))
            {
                result.Add(column);
            }
        }

        for (var i = 0; i < declared.Count; i++)
        {
            if (result.Contains(declared[i]))
            {
                continue;
            }

            var insertAt = 0;
            for (var j = i - 1; j >= 0; j--)
            {
                var preceding = result.IndexOf(declared[j]);
                if (preceding >= 0)
                {
                    insertAt = preceding + 1;
                    break;
                }
            }

            result.Insert(insertAt, declared[i]);
        }

        return result;
    }

    /// <summary>
    /// The user's choice for one column, which is also the picker's checkbox state. Locked always
    /// wins. A column in the stored order is known and follows the hidden set alone; any other
    /// column follows <see cref="PluginPageColumn.DefaultVisible"/> unless it is hidden.
    /// </summary>
    public static bool IsWanted(PluginPageColumn column, PluginPageColumnPreferenceState? preference)
    {
        ArgumentNullException.ThrowIfNull(column);

        if (column.Locked)
        {
            return true;
        }

        var hidden = preference?.Hidden.Contains(column.Key) ?? false;
        var known = preference?.Order?.Contains(column.Key, StringComparer.OrdinalIgnoreCase) ?? false;
        return known ? !hidden : column.DefaultVisible && !hidden;
    }

    /// <summary>
    /// Fills the <c>{Key}</c> placeholders of a confirmation message as plain text: a non-null row
    /// cell first, then a value of the row's <see cref="PluginPageRowKeys.CommandArguments"/> JSON
    /// object (<paramref name="argumentsJson"/>). An unknown placeholder stays verbatim; invalid
    /// JSON is ignored. The result is plain text: the views attribute-encode it, JS sets it via
    /// <c>textContent</c>.
    /// </summary>
    public static string ResolveConfirmation(
        string message,
        IReadOnlyDictionary<string, string?>? row,
        string? argumentsJson)
    {
        ArgumentNullException.ThrowIfNull(message);

        var arguments = ParseArguments(argumentsJson);

        // One pass over the original message, so substituted text is never scanned again.
        return PlaceholderPattern.Replace(message, match =>
        {
            var key = match.Groups[1].Value;
            if (row is not null && row.TryGetValue(key, out var cell) && cell is not null)
            {
                return cell;
            }

            return arguments.TryGetValue(key, out var argument) ? argument : match.Value;
        });
    }

    /// <summary>
    /// The scalar values of a row's <see cref="PluginPageRowKeys.CommandArguments"/> JSON object as
    /// text, keys ignoring case (first occurrence wins). <c>null</c>, objects and arrays are skipped;
    /// missing or invalid JSON gives none.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ParseArguments(string? argumentsJson)
    {
        var arguments = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(argumentsJson))
        {
            return arguments;
        }

        try
        {
            using var document = JsonDocument.Parse(argumentsJson);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var entry in document.RootElement.EnumerateObject())
                {
                    if (entry.Value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Object or JsonValueKind.Array))
                    {
                        arguments.TryAdd(entry.Name, entry.Value.ValueKind == JsonValueKind.String
                            ? entry.Value.GetString()!
                            : entry.Value.GetRawText());
                    }
                }
            }
        }
        catch (JsonException)
        {
            arguments.Clear();
        }

        return arguments;
    }

    /// <summary>
    /// The value a field starts with: the preset argument first, then
    /// <see cref="PluginFieldSchema.DefaultValue"/>. Secret, File and Member fields are never prefilled
    /// (a Member label would need an id-to-name lookup that could enumerate members, CORE-56).
    /// Same rule as the modal's <c>presetValue</c>.
    /// </summary>
    public static string? PresetValue(PluginFieldSchema field, IReadOnlyDictionary<string, string> arguments)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(arguments);

        if (field.InputType is PluginSchemaFieldType.Secret or PluginSchemaFieldType.File or PluginSchemaFieldType.Member)
        {
            return null;
        }

        return arguments.TryGetValue(field.Key, out var value) ? value : field.DefaultValue;
    }

    /// <summary>
    /// How one group offers <see cref="PluginPageGroupLayout.InlineCreateCommandKey"/>, or <c>null</c>
    /// when it does not: no such command in the permission-filtered <paramref name="definition"/>, or
    /// the header row's <see cref="PluginPageRowKeys.AvailableCommands"/> leaves it out. Disabled by
    /// the header row's <see cref="PluginPageRowKeys.DisabledCommands"/> gives the reason; a field
    /// without a <see cref="PluginFieldSchema.ColumnKey"/>, under an undeclared or unwanted column, or
    /// of type File falls back to the modal. Display only: the server checks the command again.
    /// </summary>
    public static PluginPageInlineCreate? ResolveInlineCreate(
        PluginPageDefinition definition,
        PluginPageColumnPreferenceState? preference,
        IReadOnlyDictionary<string, string?>? headerRow)
    {
        ArgumentNullException.ThrowIfNull(definition);

        if (headerRow is null || definition.GroupLayout?.InlineCreateCommandKey is not { } key)
        {
            return null;
        }

        var command = definition.Commands.FirstOrDefault(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase));
        var available = ParseAvailableCommands(headerRow);
        if (command is null || (available is not null && !available.Contains(command.Key)))
        {
            return null;
        }

        var none = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (ParseDisabledCommands(headerRow).TryGetValue(command.Key, out var reason))
        {
            return new PluginPageInlineCreate(command, PluginPageInlineCreateMode.Disabled, reason, none);
        }

        var fields = command.Schema ?? [];
        bool FitsInline(PluginFieldSchema field)
            => field.InputType != PluginSchemaFieldType.File
                && definition.Columns.FirstOrDefault(c => string.Equals(c.Key, field.ColumnKey, StringComparison.OrdinalIgnoreCase)) is { } column
                && IsWanted(column, preference);

        return fields.All(FitsInline)
            ? new PluginPageInlineCreate(command, PluginPageInlineCreateMode.Inline, null,
                fields.Select(f => f.ColumnKey!).ToHashSet(StringComparer.OrdinalIgnoreCase))
            : new PluginPageInlineCreate(command, PluginPageInlineCreateMode.Modal, null, none);
    }

    private static readonly System.Text.RegularExpressions.Regex PlaceholderPattern =
        new(@"\{([^{}\s]+)\}", System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    /// <summary>
    /// The host's Bootstrap 5.1 class for a badge tone. Plugins pick a tone, never a class; a value
    /// outside the enum falls back to the neutral class.
    /// </summary>
    public static string BadgeClass(PluginBadgeTone tone) => tone switch
    {
        PluginBadgeTone.Info => "bg-info text-dark",
        PluginBadgeTone.Success => "bg-success",
        PluginBadgeTone.Warning => "bg-warning text-dark",
        PluginBadgeTone.Danger => "bg-danger",
        _ => "bg-secondary"
    };

    /// <summary>The tone mapped to a cell value, ignoring case; an unmapped value is Neutral.</summary>
    public static PluginBadgeTone BadgeTone(IReadOnlyDictionary<string, PluginBadgeTone> badges, string value)
    {
        ArgumentNullException.ThrowIfNull(badges);

        if (badges.TryGetValue(value, out var tone))
        {
            return tone;
        }

        foreach (var (key, mapped) in badges)
        {
            if (string.Equals(key, value, StringComparison.OrdinalIgnoreCase))
            {
                return mapped;
            }
        }

        return PluginBadgeTone.Neutral;
    }

    private static readonly System.Globalization.NumberFormatInfo GermanAmountFormat = new()
    {
        NumberGroupSeparator = ".",
        NumberDecimalSeparator = ",",
    };

    /// <summary>
    /// A <see cref="PluginPageColumn.IsSignedAmountColumn"/> cell in German format with the plugin's
    /// decimal places: <c>+3</c> (sign 1), <c>−1.234,5</c> with U+2212 (sign -1), <c>0,00</c> (sign 0).
    /// <c>null</c> when <see cref="PluginPageRows.TryParseAmount"/> rejects the value.
    /// </summary>
    public static (string Text, int Sign)? FormatSignedAmount(string? value)
    {
        if (!PluginPageRows.TryParseAmount(value, out var amount))
        {
            return null;
        }

        var sign = decimal.Sign(amount);
        var digits = Math.Abs(amount).ToString("N" + amount.Scale, GermanAmountFormat);
        return (sign switch { > 0 => "+", < 0 => "\u2212", _ => "" } + digits, sign);
    }

    private static IReadOnlyDictionary<string, string?> WithoutAvailableCommands(IReadOnlyDictionary<string, string?> row)
    {
        // Keep the plugin's key comparer, so a case-insensitive row loses the key it was found under.
        var copy = row is Dictionary<string, string?> dictionary
            ? new Dictionary<string, string?>(dictionary, dictionary.Comparer)
            : row.ToDictionary(cell => cell.Key, cell => cell.Value);
        copy.Remove(PluginPageRowKeys.AvailableCommands);
        return copy;
    }
}

/// <summary>
/// One table group of a plugin page. <see cref="Key"/> is the <see cref="PluginPageRowKeys.GroupKey"/>
/// (<c>null</c> for legacy <see cref="PluginPageRowKeys.GroupTitle"/> grouping); when
/// <see cref="HasHeader"/> is set, the first row is the group's header row.
/// </summary>
public sealed record PluginPageRowGroup(
    string? Key,
    string? Title,
    bool HasHeader,
    IReadOnlyList<IReadOnlyDictionary<string, string?>> Rows)
{
    /// <summary>Deepest indentation the host renders; narrow screens must not scroll sideways.</summary>
    public const int MaxDepth = 3;

    public IReadOnlyDictionary<string, string?>? Header => HasHeader ? Rows[0] : null;

    /// <summary>
    /// Contract 1.23.0. The header row's <see cref="PluginPageRowKeys.GroupDepth"/>, capped at
    /// <see cref="MaxDepth"/>; <c>0</c> when missing, negative or not a number.
    /// </summary>
    public int Depth
        => Header is not null
           && Header.TryGetValue(PluginPageRowKeys.GroupDepth, out var value)
           && int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var depth)
            ? Math.Min(depth, MaxDepth)
            : 0;
}

/// <summary>How a group offers its inline create command.</summary>
public enum PluginPageInlineCreateMode
{
    /// <summary>An inline row in the group table's footer, each field under its column.</summary>
    Inline,

    /// <summary>A "+ {Label}" button that opens the prefilled modal.</summary>
    Modal,

    /// <summary>A disabled "+ {Label}" button with the header row's reason.</summary>
    Disabled
}

/// <summary>
/// The inline create command of one group (<see cref="PluginPageRenderRules.ResolveInlineCreate"/>).
/// <see cref="FieldColumns"/> holds the columns that host a field, only in
/// <see cref="PluginPageInlineCreateMode.Inline"/> mode; they stay visible on an empty group.
/// </summary>
public sealed record PluginPageInlineCreate(
    PluginPageCommand Command,
    PluginPageInlineCreateMode Mode,
    string? DisabledReason,
    IReadOnlySet<string> FieldColumns);
