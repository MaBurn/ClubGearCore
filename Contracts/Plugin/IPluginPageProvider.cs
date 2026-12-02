namespace ClubGear.Plugin.Contracts;

public interface IPluginPageProvider
{
    Task<PluginPageDefinition> GetPageDefinitionAsync(
        IPluginHostContext context,
        CancellationToken ct = default);

    Task<IReadOnlyList<IReadOnlyDictionary<string, string?>>> GetRowsAsync(
        IPluginHostContext context,
        string? filterValue,
        string? entityKey,
        CancellationToken ct = default);

    Task<PluginCommandResult> ExecuteCommandAsync(
        IPluginHostContext context,
        string commandKey,
        string? entityKey,
        IReadOnlyDictionary<string, string> arguments,
        CancellationToken ct = default);

    /// <summary>
    /// Contract 1.11.0. Returns one page of rows plus the total number of matches, so the host
    /// can render a pager without asking the plugin how many rows exist.
    /// </summary>
    /// <remarks>
    /// The default implementation delegates to <see cref="GetRowsAsync"/> and then sorts and
    /// pages in memory. A plugin written against 1.10.0 therefore keeps working unchanged and
    /// gains sorting and paging for free. Override this when the underlying store can do the
    /// work itself — an inventory with 20.000 items should not materialise every row per
    /// request just to show fifty of them.
    /// </remarks>
    async Task<PluginPageRows> GetRowsPageAsync(
        IPluginHostContext context,
        PluginPageQuery query,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var rows = await GetRowsAsync(context, query.FilterValue, query.EntityKey, ct)
            .ConfigureAwait(false);

        return PluginPageRows.SortAndPageInMemory(rows, query);
    }

    /// <summary>
    /// Contract 1.17.0 (CORE-02). Whether the acting member (<c>context.Actor</c>,
    /// <c>context.Permissions</c>) may download the file behind <paramref name="reference"/>, one of
    /// this page's stored files. The host asks on every download and serves nothing unless this
    /// returns <c>true</c>; an exception or a call that outlives the host's timeout also denies.
    /// </summary>
    /// <remarks>
    /// The default denies, so a provider written before 1.17.0 never exposes a file. Answer from
    /// the reference-to-row mapping the plugin persisted when the file was uploaded.
    /// </remarks>
    Task<bool> CanReadFileAsync(
        IPluginHostContext context,
        string reference,
        CancellationToken ct = default)
        => Task.FromResult(false);
}

public enum PluginSortDirection
{
    Ascending,
    Descending
}

/// <summary>
/// Contract 1.11.0. What the host asks a page for: the existing filter and entity key, plus
/// sorting and paging.
/// </summary>
public sealed record PluginPageQuery
{
    public string? FilterValue { get; init; }

    public string? EntityKey { get; init; }

    /// <summary>Column key to sort by. <c>null</c> leaves the plugin's own order untouched.</summary>
    public string? SortKey { get; init; }

    public PluginSortDirection SortDirection { get; init; } = PluginSortDirection.Ascending;

    /// <summary>1-based page number.</summary>
    public int Page { get; init; } = 1;

    /// <summary><c>null</c> requests every row, which is the pre-1.11.0 behaviour.</summary>
    public int? PageSize { get; init; }

    /// <summary>
    /// Contract 1.20.0. Set by the host when <see cref="SortKey"/> names a
    /// <see cref="PluginPageColumn.IsDateColumn"/> column: order by the parsed date (ISO 8601 date
    /// or date-time, a missing offset meaning UTC, or <c>dd.MM.yyyy[ HH:mm]</c>), unparseable values
    /// after the parsed ones, empty values last. A provider overriding
    /// <see cref="IPluginPageProvider.GetRowsPageAsync"/> should honour it in its own store.
    /// </summary>
    public bool SortAsDate { get; init; }

    /// <summary>
    /// Contract 1.21.0. Set by the host when <see cref="SortKey"/> names a
    /// <see cref="PluginPageColumn.IsSignedAmountColumn"/> column (and not a date column): order by
    /// the decimal <see cref="PluginPageRows.TryParseAmount"/> reads, unparseable values after the
    /// parsed ones, empty values last. A provider overriding
    /// <see cref="IPluginPageProvider.GetRowsPageAsync"/> should honour it in its own store.
    /// </summary>
    public bool SortAsNumber { get; init; }
}

/// <summary>
/// Contract 1.11.0. One page of rows and the total number of rows matching the filter —
/// <see cref="TotalCount"/> counts all matches, not the length of <see cref="Rows"/>.
/// </summary>
public sealed record PluginPageRows(
    IReadOnlyList<IReadOnlyDictionary<string, string?>> Rows,
    int TotalCount)
{
    /// <summary>
    /// Applies <paramref name="query"/> to an already materialised, unsorted, unpaged result.
    /// Lives in the contract so the host and every plugin that falls back to it order rows
    /// identically.
    /// </summary>
    /// <remarks>
    /// Ordering is ordinal and case-insensitive over the raw cell text, with empty and missing
    /// values sorted last in both directions — cell values are strings, so a plugin that needs
    /// numeric or culture-aware ordering has to override
    /// <see cref="IPluginPageProvider.GetRowsPageAsync"/> and sort in its own store. With
    /// <see cref="PluginPageQuery.SortAsDate"/> the cells are ordered by date instead, with
    /// <see cref="PluginPageQuery.SortAsNumber"/> by amount.
    /// </remarks>
    public static PluginPageRows SortAndPageInMemory(
        IReadOnlyList<IReadOnlyDictionary<string, string?>> rows,
        PluginPageQuery query)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(query);

        static string? Cell(IReadOnlyDictionary<string, string?> row, string key)
            => row.TryGetValue(key, out var value) ? value : null;

        IEnumerable<IReadOnlyDictionary<string, string?>> Sort(IEnumerable<IReadOnlyDictionary<string, string?>> source)
        {
            if (string.IsNullOrWhiteSpace(query.SortKey))
            {
                return source;
            }

            var key = query.SortKey;

            if (query.SortAsDate)
            {
                // Contract 1.20.0. Parsed dates by instant, then unparseable cells in their original
                // order (OrderBy is stable), empty cells last — in both directions.
                var keyed = source
                    .Select(r =>
                    {
                        var text = Cell(r, key);
                        var parsed = TryParseDate(text, out var at);
                        return (Row: r, Rank: string.IsNullOrEmpty(text) ? 2 : parsed ? 0 : 1, At: at);
                    })
                    .OrderBy(x => x.Rank);
                return (query.SortDirection == PluginSortDirection.Descending
                        ? keyed.ThenByDescending(x => x.At)
                        : keyed.ThenBy(x => x.At))
                    .Select(x => x.Row);
            }

            if (query.SortAsNumber)
            {
                // Contract 1.21.0. Same ranking as the date sort, ordered by the parsed decimal.
                var keyed = source
                    .Select(r =>
                    {
                        var text = Cell(r, key);
                        var parsed = TryParseAmount(text, out var amount);
                        return (Row: r, Rank: string.IsNullOrEmpty(text) ? 2 : parsed ? 0 : 1, Amount: amount);
                    })
                    .OrderBy(x => x.Rank);
                return (query.SortDirection == PluginSortDirection.Descending
                        ? keyed.ThenByDescending(x => x.Amount)
                        : keyed.ThenBy(x => x.Amount))
                    .Select(x => x.Row);
            }

            // Missing and empty cells sort last whichever direction is asked for: a column of
            // mostly-filled values reads better than one that opens with a block of blanks.
            return query.SortDirection == PluginSortDirection.Descending
                ? source.OrderBy(r => string.IsNullOrEmpty(Cell(r, key)))
                      .ThenByDescending(r => Cell(r, key), StringComparer.OrdinalIgnoreCase)
                : source.OrderBy(r => string.IsNullOrEmpty(Cell(r, key)))
                      .ThenBy(r => Cell(r, key), StringComparer.OrdinalIgnoreCase);
        }

        IEnumerable<IReadOnlyDictionary<string, string?>> ordered;

        if (rows.Any(r => !string.IsNullOrWhiteSpace(Cell(r, PluginPageRowKeys.GroupKey))))
        {
            // Contract 1.20.0. Groups keep their first-appearance order and their first row (the
            // header) on top; only the rows below a header are sorted. A row without a GroupKey is
            // its own partition and keeps its place.
            var partitions = new List<List<IReadOnlyDictionary<string, string?>>>();
            var byKey = new Dictionary<string, List<IReadOnlyDictionary<string, string?>>>(StringComparer.Ordinal);
            foreach (var row in rows)
            {
                var groupKey = Cell(row, PluginPageRowKeys.GroupKey);
                if (string.IsNullOrWhiteSpace(groupKey))
                {
                    partitions.Add([row]);
                }
                else if (byKey.TryGetValue(groupKey, out var partition))
                {
                    partition.Add(row);
                }
                else
                {
                    List<IReadOnlyDictionary<string, string?>> created = [row];
                    byKey[groupKey] = created;
                    partitions.Add(created);
                }
            }

            ordered = partitions.SelectMany(p => p.Take(1).Concat(Sort(p.Skip(1)))).ToList();
        }
        else
        {
            ordered = Sort(rows);
        }

        if (query.PageSize is not > 0)
        {
            var all = ordered as IReadOnlyList<IReadOnlyDictionary<string, string?>> ?? ordered.ToList();
            return new PluginPageRows(all, rows.Count);
        }

        var pageSize = query.PageSize.Value;
        var page = query.Page < 1 ? 1 : query.Page;

        var window = ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new PluginPageRows(window, rows.Count);
    }

    /// <summary>
    /// Contract 1.21.0. The one parser for <see cref="PluginPageColumn.IsSignedAmountColumn"/> cells,
    /// shared by the in-memory sort and the host renderer: an invariant decimal with an optional
    /// leading <c>-</c> or <c>+</c>, a <c>.</c> decimal point and no thousands separator
    /// (<c>-1234.5</c>, <c>3</c>, <c>0.00</c>). Surrounding whitespace is ignored.
    /// </summary>
    public static bool TryParseAmount(string? text, out decimal value)
        => decimal.TryParse(
            text,
            System.Globalization.NumberStyles.AllowLeadingSign
                | System.Globalization.NumberStyles.AllowDecimalPoint
                | System.Globalization.NumberStyles.AllowLeadingWhite
                | System.Globalization.NumberStyles.AllowTrailingWhite,
            System.Globalization.CultureInfo.InvariantCulture,
            out value);

    private static readonly string[] GermanDateFormats = ["dd.MM.yyyy", "dd.MM.yyyy HH:mm"];

    // ISO 8601 date or date-time (no offset = UTC) or dd.MM.yyyy[ HH:mm].
    // ponytail: dd.MM.yyyy values are read as UTC like offset-less ISO values; a column mixing them
    // with offset-qualified ISO values may order them up to two hours apart.
    private static bool TryParseDate(string? text, out DateTimeOffset value)
    {
        value = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var trimmed = text.Trim();
        if (System.Text.RegularExpressions.Regex.IsMatch(trimmed, @"^\d{4}-\d{2}-\d{2}(?:[T ]\d{2}:\d{2}|$)"))
        {
            return DateTimeOffset.TryParse(trimmed, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal, out value);
        }

        return DateTimeOffset.TryParseExact(trimmed, GermanDateFormats, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal, out value);
    }
}

public sealed record PluginPageDefinition(
    string PageKey,
    string Title,
    string EntityKeyColumn,
    IReadOnlyList<PluginPageColumn> Columns,
    IReadOnlyList<PluginPageCommand> Commands,
    string? ListPermission,
    string? FilterPlaceholder)
{
    /// <summary>
    /// Contract 1.11.0. Rows per page the host should request. <c>null</c> keeps the pre-1.11.0
    /// behaviour of putting every row on one page. Declared as an init-only property rather than
    /// a constructor parameter so the seven-argument constructor an already-compiled plugin
    /// calls still exists.
    /// </summary>
    public int? DefaultPageSize { get; init; }

    /// <summary>
    /// Contract 1.20.0. Renders each <see cref="PluginPageRowKeys.GroupKey"/> group as a card whose
    /// header shows the group's first row (title, header fields, group command dropdown) instead of
    /// a data row. <c>null</c> keeps the plain grouped table. The host does not page such a page.
    /// </summary>
    public PluginPageGroupLayout? GroupLayout { get; init; }
}

/// <summary>
/// Contract 1.20.0. How a page with <see cref="PluginPageRowKeys.GroupKey"/> rows renders its groups.
/// Every group's first row is its header row and feeds the card header.
/// </summary>
public sealed record PluginPageGroupLayout
{
    /// <summary>Header-row values shown as label/value pairs next to the group title.</summary>
    public IReadOnlyList<PluginPageColumn> HeaderFields { get; init; } = [];

    /// <summary>
    /// Commands offered in the group's "Aktionen" dropdown, run with the header row's entity key and
    /// <see cref="PluginPageRowKeys.CommandArguments"/>. They are not shown as hero or row buttons.
    /// </summary>
    public IReadOnlyList<string> GroupCommandKeys { get; init; } = [];

    /// <summary>
    /// A command offered as an inline create row at the end of each group, run with the header row's
    /// <see cref="PluginPageRowKeys.CommandArguments"/> (and its entity key only when the command
    /// <see cref="PluginPageCommand.RequiresEntityKey"/>). Each schema field sits under the column named
    /// by <see cref="PluginFieldSchema.ColumnKey"/>. When a field has no column, its column is not
    /// shown, a field is a File field, or the header row disables the command, the host offers a
    /// "+ {Label}" modal button or the disabled reason instead. Not shown as a hero or row button.
    /// </summary>
    public string? InlineCreateCommandKey { get; init; }

    /// <summary>Text for a group without data rows. <c>null</c> shows "Keine Einträge vorhanden.".</summary>
    public string? EmptyGroupText { get; init; }
}

public sealed record PluginPageColumn(
    string Key,
    string Label)
{
    /// <summary>
    /// Contract 1.11.0. Offers this column as a sort option in the host's table header.
    /// Init-only for the same binary-compatibility reason as
    /// <see cref="PluginPageDefinition.DefaultPageSize"/>.
    /// </summary>
    public bool Sortable { get; init; }

    /// <summary>
    /// Contract 1.15.0. When set, the host renders this column's cell value as a Bootstrap Icon
    /// (<c>&lt;i class="bi {value}"&gt;&lt;/i&gt;</c>) instead of plain text, in both the list and
    /// detail views — the same rendering already used for <see cref="PluginPageCommand.Icon"/> and
    /// <see cref="PluginNavEntry.Icon"/>, extended to a per-row column. Defaults to <c>false</c> so
    /// every already-compiled plugin keeps rendering this column as text, unchanged.
    /// </summary>
    public bool IsIconColumn { get; init; }

    /// <summary>
    /// Contract 1.17.0. When set, the cell value holds zero or more stored-file references
    /// (separated by comma or whitespace). The host renders each reference it knows for this
    /// module as a thumbnail (images) or a download link, both served by
    /// <c>/plugin-files/{reference}</c>; unknown or foreign references render nothing. Defaults
    /// to <c>false</c>, so every already-compiled plugin keeps rendering this column as text.
    /// </summary>
    public bool IsFileColumn { get; init; }

    /// <summary>
    /// Contract 1.20.0. When <c>false</c>, the column starts hidden: a user switches it on in the
    /// host's column picker. Defaults to <c>true</c>; the initializer runs in this assembly, so
    /// every already-compiled plugin keeps all its columns visible as before.
    /// </summary>
    public bool DefaultVisible { get; init; } = true;

    /// <summary>
    /// Contract 1.20.0. A locked column is always shown and cannot be switched off in the column
    /// picker, regardless of a stored preference or empty cells. Defaults to <c>false</c>.
    /// </summary>
    public bool Locked { get; init; }

    /// <summary>
    /// Contract 1.20.0. The cell holds a date: an ISO 8601 date renders as <c>dd.MM.yyyy</c>, an ISO
    /// date-time (a missing offset means UTC) as Europe/Berlin <c>dd.MM.yyyy HH:mm</c>, both inside
    /// <c>&lt;time datetime&gt;</c>; anything else renders verbatim. Sorting by this column orders by
    /// date (<see cref="PluginPageQuery.SortAsDate"/>). Defaults to <c>false</c>: the host never
    /// reinterprets a cell unless the column opts in.
    /// </summary>
    public bool IsDateColumn { get; init; }

    /// <summary>
    /// Contract 1.21.0. The cell holds a signed amount as an invariant decimal
    /// (<see cref="PluginPageRows.TryParseAmount"/>, e.g. <c>-1234.5</c>). The host renders it German
    /// with a sign and colour (<c>+3</c> green, <c>−1.234,5</c> red, <c>0</c> plain), keeping the
    /// plugin's decimal places; an unparseable value renders verbatim. Sorting by this column orders
    /// by amount (<see cref="PluginPageQuery.SortAsNumber"/>). A unit belongs in the
    /// <see cref="Label"/> (<c>Betrag (€)</c>). When <see cref="IsDateColumn"/> is also set, date wins.
    /// Defaults to <c>false</c>.
    /// </summary>
    public bool IsSignedAmountColumn { get; init; }

    /// <summary>
    /// Contract 1.20.0. Non-null makes this a status column: each cell renders as a badge that always
    /// shows the cell text, coloured by the tone mapped to the value (case-insensitive lookup;
    /// an unmapped value is <see cref="PluginBadgeTone.Neutral"/>, an empty value renders nothing).
    /// Plugins choose a tone, never a CSS class. Defaults to <c>null</c>.
    /// </summary>
    public IReadOnlyDictionary<string, PluginBadgeTone>? StatusBadges { get; init; }
}

/// <summary>Contract 1.20.0. Host-owned badge colours for <see cref="PluginPageColumn.StatusBadges"/>.</summary>
public enum PluginBadgeTone
{
    Neutral,
    Info,
    Success,
    Warning,
    Danger
}

public sealed record PluginPageCommand(
    string Key,
    string Label,
    string? Icon,
    string? RequiredPermission,
    IReadOnlyList<PluginFieldSchema>? Schema,
    bool RequiresEntityKey)
{
    /// <summary>
    /// Contract 1.20.0. When set, the host asks the user to confirm before it runs the command (and
    /// before it opens the command's form). <c>null</c> runs it without asking, as before.
    /// </summary>
    public PluginCommandConfirmation? Confirmation { get; init; }
}

/// <summary>
/// Contract 1.20.0. The confirmation dialog of a <see cref="PluginPageCommand"/>. <see cref="Message"/>
/// may hold <c>{Key}</c> placeholders: the host fills them as plain text from the row's cells, then
/// from its <c>CommandArguments</c>; an unknown placeholder stays as written.
/// </summary>
/// <param name="Message">The question shown to the user, plain text.</param>
public sealed record PluginCommandConfirmation(string Message)
{
    /// <summary>Dialog title; <c>null</c> uses the command label.</summary>
    public string? Title { get; init; }

    /// <summary>Text of the confirm button; <c>null</c> uses the command label.</summary>
    public string? ConfirmLabel { get; init; }

    /// <summary>Marks an irreversible command: the host styles its buttons as dangerous.</summary>
    public bool IsDestructive { get; init; }
}

/// <summary>
/// Contract 1.20.0. Reserved row keys: a page row may carry these next to its column values. They
/// are not columns and are never rendered as cells. The values are stable (CORE-48).
/// </summary>
public static class PluginPageRowKeys
{
    /// <summary>
    /// Comma-separated keys of the row commands offered for this row. A missing key or a
    /// <c>null</c> value means every row command. An empty or whitespace value means none, but only
    /// for a plugin whose manifest declares contract 1.20.0 or later; for older plugins it keeps
    /// meaning every row command.
    /// </summary>
    public const string AvailableCommands = "AvailableCommands";

    /// <summary>A JSON object of preset arguments sent with this row's commands.</summary>
    public const string CommandArguments = "CommandArguments";

    /// <summary>
    /// The group's title. Without <see cref="GroupKey"/>, a non-empty value starts a new table group
    /// titled with it (grouping by adjacency); with it, the header row's value titles the group.
    /// </summary>
    public const string GroupTitle = "GroupTitle";

    /// <summary>
    /// A stable group id. Rows with the same key form one group, returned contiguously; the first row
    /// of each key is the group's header row. Takes precedence over <see cref="GroupTitle"/> adjacency.
    /// </summary>
    public const string GroupKey = "GroupKey";

    /// <summary>
    /// Contract 1.23.0. On a group's header row: how deep the group sits in the plugin's hierarchy,
    /// as a non-negative integer (<c>0</c> = top level). The host indents the group's card by it,
    /// capped at three levels so narrow screens never scroll sideways. A missing, negative or
    /// non-numeric value means <c>0</c>. Layout only; it does not reorder rows.
    /// </summary>
    public const string GroupDepth = "GroupDepth";

    /// <summary>
    /// A JSON object <c>{ "commandKey": "reason" }</c>: these commands show disabled with the reason.
    /// Display only — the plugin must still reject them in <c>ExecuteCommandAsync</c>.
    /// </summary>
    public const string DisabledCommands = "DisabledCommands";
}
