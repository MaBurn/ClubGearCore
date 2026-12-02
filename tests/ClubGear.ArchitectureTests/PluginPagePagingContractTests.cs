using ClubGear.Plugin.Contracts;
using ClubGear.Services.Core;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// CORE-03 increment 1 (contract 1.11.0): the page contract gained sorting and paging.
///
/// The compatibility requirement for this increment is that a plugin compiled against 1.10.0 —
/// one that implements only the three original members — keeps working and picks up sorting and
/// paging through the default interface implementation, without being recompiled.
/// </summary>
public sealed class PluginPagePagingContractTests
{
    [Fact]
    public void GroupingMetadata_IsAdditive_AndPreservesExistingConstructor()
    {
        var navEntry = new PluginNavEntry("Eintrag", "bi-box", "/entry", null, 10)
        {
            GroupKey = "group",
            GroupLabel = "Gruppe",
            GroupIcon = "bi-collection"
        };

        Assert.Equal("group", navEntry.GroupKey);
        Assert.Equal("Gruppe", navEntry.GroupLabel);
        Assert.Equal("bi-collection", navEntry.GroupIcon);
    }

    [Fact]
    public void IsIconColumn_IsAdditive_AndDefaultsToFalse()
    {
        var textColumn = new PluginPageColumn("Status", "Status");
        var iconColumn = new PluginPageColumn("Icon", "Symbol") { IsIconColumn = true };

        Assert.False(textColumn.IsIconColumn);
        Assert.True(iconColumn.IsIconColumn);
    }

    // ---------------------------------------------------------------------------------------
    // Compatibility: a provider that knows nothing about 1.11.0
    // ---------------------------------------------------------------------------------------

    /// <summary>
    /// Implements exactly the members that existed in contract 1.10.0 and nothing else. If this
    /// class stops compiling, the contract change was not additive.
    /// </summary>
    private sealed class LegacyProvider : IPluginPageProvider
    {
        private readonly IReadOnlyList<IReadOnlyDictionary<string, string?>> _rows;

        public int GetRowsCallCount { get; private set; }

        public LegacyProvider(params string[] names)
        {
            _rows = names
                .Select(IReadOnlyDictionary<string, string?> (n) => new Dictionary<string, string?>
                {
                    ["id"] = n,
                    ["name"] = n
                })
                .ToList();
        }

        public Task<PluginPageDefinition> GetPageDefinitionAsync(IPluginHostContext context, CancellationToken ct = default)
            => Task.FromResult(new PluginPageDefinition(
                "legacy", "Legacy", "id",
                [new PluginPageColumn("name", "Name")],
                [],
                null,
                null));

        public Task<IReadOnlyList<IReadOnlyDictionary<string, string?>>> GetRowsAsync(
            IPluginHostContext context, string? filterValue, string? entityKey, CancellationToken ct = default)
        {
            GetRowsCallCount++;
            return Task.FromResult(_rows);
        }

        public Task<PluginCommandResult> ExecuteCommandAsync(
            IPluginHostContext context, string commandKey, string? entityKey,
            IReadOnlyDictionary<string, string> arguments, CancellationToken ct = default)
            => Task.FromResult(new PluginCommandResult(true, "ok"));
    }

    /// <summary>A provider that does its own paging, as a large plugin would.</summary>
    private sealed class PagingAwareProvider : IPluginPageProvider
    {
        public PluginPageQuery? ReceivedQuery { get; private set; }

        public Task<PluginPageDefinition> GetPageDefinitionAsync(IPluginHostContext context, CancellationToken ct = default)
            => Task.FromResult(new PluginPageDefinition(
                "aware", "Aware", "id", [], [], null, null));

        public Task<IReadOnlyList<IReadOnlyDictionary<string, string?>>> GetRowsAsync(
            IPluginHostContext context, string? filterValue, string? entityKey, CancellationToken ct = default)
            => throw new InvalidOperationException(
                "The host must not fall back to the unpaged method when the provider overrides GetRowsPageAsync.");

        public Task<PluginCommandResult> ExecuteCommandAsync(
            IPluginHostContext context, string commandKey, string? entityKey,
            IReadOnlyDictionary<string, string> arguments, CancellationToken ct = default)
            => Task.FromResult(new PluginCommandResult(true, "ok"));

        public Task<PluginPageRows> GetRowsPageAsync(
            IPluginHostContext context, PluginPageQuery query, CancellationToken ct = default)
        {
            ReceivedQuery = query;
            return Task.FromResult(new PluginPageRows(
                [new Dictionary<string, string?> { ["id"] = "served-by-plugin" }],
                TotalCount: 4711));
        }
    }

    [Fact]
    public async Task LegacyProvider_GainsPaging_ThroughTheDefaultImplementation()
    {
        // Through the interface: a default interface method is only reachable that way, which
        // is exactly how the host calls it.
        IPluginPageProvider provider = new LegacyProvider("a", "b", "c", "d", "e");

        var page = await provider.GetRowsPageAsync(
            context: null!,
            new PluginPageQuery { SortKey = "name", Page = 2, PageSize = 2 });

        Assert.Equal(["c", "d"], page.Rows.Select(r => r["name"]));
    }

    [Fact]
    public async Task LegacyProvider_TotalCount_Counts_All_Matches_Not_The_Page()
    {
        // Through the interface: a default interface method is only reachable that way, which
        // is exactly how the host calls it.
        IPluginPageProvider provider = new LegacyProvider("a", "b", "c", "d", "e");

        var page = await provider.GetRowsPageAsync(
            context: null!,
            new PluginPageQuery { SortKey = "name", Page = 1, PageSize = 2 });

        Assert.Equal(2, page.Rows.Count);
        Assert.Equal(5, page.TotalCount);
    }

    [Fact]
    public async Task LegacyProvider_WithoutPageSize_Returns_Every_Row_As_Before_1_11()
    {
        IPluginPageProvider provider = new LegacyProvider("a", "b", "c");

        var page = await provider.GetRowsPageAsync(context: null!, new PluginPageQuery());

        Assert.Equal(3, page.Rows.Count);
        Assert.Equal(3, page.TotalCount);
    }

    [Fact]
    public async Task Overriding_Provider_Is_Used_Instead_Of_The_Fallback()
    {
        var concrete = new PagingAwareProvider();
        IPluginPageProvider provider = concrete;

        var page = await provider.GetRowsPageAsync(
            context: null!,
            new PluginPageQuery { PageSize = 10 });

        // GetRowsAsync throws, so reaching this line at all proves the override was taken.
        Assert.Equal(4711, page.TotalCount);
        Assert.Equal(10, concrete.ReceivedQuery!.PageSize);
    }

    // ---------------------------------------------------------------------------------------
    // Ordering
    // ---------------------------------------------------------------------------------------

    [Theory]
    [InlineData(PluginSortDirection.Ascending, new[] { "alpha", "Beta", "gamma" })]
    [InlineData(PluginSortDirection.Descending, new[] { "gamma", "Beta", "alpha" })]
    public void SortAndPageInMemory_Orders_Case_Insensitively(PluginSortDirection direction, string[] expected)
    {
        var rows = Rows("gamma", "alpha", "Beta");

        var page = PluginPageRows.SortAndPageInMemory(
            rows, new PluginPageQuery { SortKey = "name", SortDirection = direction });

        Assert.Equal(expected, page.Rows.Select(r => r["name"]));
    }

    [Theory]
    [InlineData(PluginSortDirection.Ascending)]
    [InlineData(PluginSortDirection.Descending)]
    public void SortAndPageInMemory_Sorts_Blanks_Last_In_Both_Directions(PluginSortDirection direction)
    {
        IReadOnlyList<IReadOnlyDictionary<string, string?>> rows =
        [
            new Dictionary<string, string?> { ["name"] = "b" },
            new Dictionary<string, string?> { ["name"] = null },
            new Dictionary<string, string?> { ["name"] = "a" },
            new Dictionary<string, string?> { ["name"] = "" },
        ];

        var page = PluginPageRows.SortAndPageInMemory(
            rows, new PluginPageQuery { SortKey = "name", SortDirection = direction });

        var trailing = page.Rows.TakeLast(2).Select(r => r["name"]).ToList();
        Assert.All(trailing, v => Assert.True(string.IsNullOrEmpty(v)));
    }

    [Fact]
    public void SortAndPageInMemory_Without_SortKey_Preserves_The_Plugin_Order()
    {
        var rows = Rows("zulu", "alpha", "mike");

        var page = PluginPageRows.SortAndPageInMemory(rows, new PluginPageQuery());

        Assert.Equal(["zulu", "alpha", "mike"], page.Rows.Select(r => r["name"]));
    }

    // ---------------------------------------------------------------------------------------
    // Contract 1.20.0: grouped sort (GroupKey)
    // ---------------------------------------------------------------------------------------

    private static IReadOnlyDictionary<string, string?> GroupRow(string? groupKey, string name)
        => new Dictionary<string, string?> { [PluginPageRowKeys.GroupKey] = groupKey, ["name"] = name };

    [Theory]
    [InlineData(PluginSortDirection.Ascending, new[] { "B-head", "b1", "b2", "A-head", "a1", "a3", "solo", "Z-head" })]
    [InlineData(PluginSortDirection.Descending, new[] { "B-head", "b2", "b1", "A-head", "a3", "a1", "solo", "Z-head" })]
    public void SortAndPageInMemory_WithGroupKey_KeepsHeadersFirst_AndGroupOrder(PluginSortDirection direction, string[] expected)
    {
        IReadOnlyList<IReadOnlyDictionary<string, string?>> rows =
        [
            GroupRow("b", "B-head"),
            GroupRow("b", "b2"),
            GroupRow("a", "A-head"),
            GroupRow("a", "a3"),
            GroupRow("b", "b1"),   // returned out of place: still sorted into its group
            GroupRow(null, "solo"), // no key: its own partition, in place
            GroupRow("a", "a1"),
            GroupRow("z", "Z-head"), // header-only group
        ];

        var page = PluginPageRows.SortAndPageInMemory(
            rows, new PluginPageQuery { SortKey = "name", SortDirection = direction });

        Assert.Equal(expected, page.Rows.Select(r => r["name"]));
        Assert.Equal(8, page.TotalCount);
    }

    [Fact]
    public void SortAndPageInMemory_WithGroupKey_PagesTheFlattenedGroups()
    {
        IReadOnlyList<IReadOnlyDictionary<string, string?>> rows =
            [GroupRow("a", "head"), GroupRow("a", "z"), GroupRow("a", "m")];

        var page = PluginPageRows.SortAndPageInMemory(
            rows, new PluginPageQuery { SortKey = "name", PageSize = 2, Page = 1 });

        Assert.Equal(["head", "m"], page.Rows.Select(r => r["name"]));
        Assert.Equal(3, page.TotalCount);
    }

    [Fact]
    public void SortAndPageInMemory_WithGroupTitleOnly_KeepsTheGlobalSortAndPaging()
    {
        IReadOnlyList<IReadOnlyDictionary<string, string?>> rows =
        [
            new Dictionary<string, string?> { [PluginPageRowKeys.GroupTitle] = "Konto", ["name"] = "zeta" },
            new Dictionary<string, string?> { ["name"] = "beta" },
            new Dictionary<string, string?> { ["name"] = "alpha" },
        ];

        var page = PluginPageRows.SortAndPageInMemory(
            rows, new PluginPageQuery { SortKey = "name", PageSize = 2, Page = 1 });

        Assert.Equal(["alpha", "beta"], page.Rows.Select(r => r["name"]));
        Assert.Equal(3, page.TotalCount);
    }

    // ---------------------------------------------------------------------------------------
    // Contract 1.20.0: date sort (SortAsDate)
    // ---------------------------------------------------------------------------------------

    private static IReadOnlyList<IReadOnlyDictionary<string, string?>> DateRows(params string?[] values)
        => values.Select((v, i) => (IReadOnlyDictionary<string, string?>)new Dictionary<string, string?> { ["id"] = $"r{i}", ["at"] = v }).ToList();

    [Theory]
    [InlineData(PluginSortDirection.Ascending, new[] { "02.01.2026", "2026-01-03", "2026-01-10T08:00:00Z", "10.01.2026 09:30", "2026-02-01T00:00:00+01:00", "bald", "unbekannt", "", null })]
    [InlineData(PluginSortDirection.Descending, new[] { "2026-02-01T00:00:00+01:00", "10.01.2026 09:30", "2026-01-10T08:00:00Z", "2026-01-03", "02.01.2026", "bald", "unbekannt", "", null })]
    public void SortAndPageInMemory_SortAsDate_OrdersByInstant_UnparseableNext_EmptyLast(PluginSortDirection direction, string?[] expected)
    {
        // "bald" comes before "unbekannt" in the input: unparseable cells keep their input order.
        var rows = DateRows("10.01.2026 09:30", "bald", "", "2026-01-03", "2026-02-01T00:00:00+01:00", null, "unbekannt", "2026-01-10T08:00:00Z", "02.01.2026");

        var page = PluginPageRows.SortAndPageInMemory(
            rows, new PluginPageQuery { SortKey = "at", SortDirection = direction, SortAsDate = true });

        Assert.Equal(expected, page.Rows.Select(r => r["at"]));
    }

    [Fact]
    public void SortAndPageInMemory_WithoutSortAsDate_KeepsTheTextOrder()
    {
        var rows = DateRows("10.01.2025", "02.02.2026");

        var text = PluginPageRows.SortAndPageInMemory(rows, new PluginPageQuery { SortKey = "at" });
        var date = PluginPageRows.SortAndPageInMemory(rows, new PluginPageQuery { SortKey = "at", SortAsDate = true });

        Assert.Equal(["02.02.2026", "10.01.2025"], text.Rows.Select(r => r["at"]));
        Assert.Equal(["10.01.2025", "02.02.2026"], date.Rows.Select(r => r["at"]));
    }

    [Fact]
    public void SortAndPageInMemory_SortAsDate_AppliesInsideGroupPartitions()
    {
        IReadOnlyList<IReadOnlyDictionary<string, string?>> rows =
        [
            new Dictionary<string, string?> { [PluginPageRowKeys.GroupKey] = "g", ["at"] = "Kopf" },
            new Dictionary<string, string?> { [PluginPageRowKeys.GroupKey] = "g", ["at"] = "05.03.2026" },
            new Dictionary<string, string?> { [PluginPageRowKeys.GroupKey] = "g", ["at"] = "2025-12-24" },
            new Dictionary<string, string?> { [PluginPageRowKeys.GroupKey] = "g", ["at"] = "" },
            new Dictionary<string, string?> { [PluginPageRowKeys.GroupKey] = "g", ["at"] = "2026-01-01T12:00" },
        ];

        var page = PluginPageRows.SortAndPageInMemory(
            rows, new PluginPageQuery { SortKey = "at", SortAsDate = true });

        Assert.Equal(["Kopf", "2025-12-24", "2026-01-01T12:00", "05.03.2026", ""], page.Rows.Select(r => r["at"]));
    }

    // ---------------------------------------------------------------------------------------
    // Contract 1.21.0: amount sort (SortAsNumber)
    // ---------------------------------------------------------------------------------------

    [Theory]
    [InlineData(PluginSortDirection.Ascending, new[] { "-10", "-2", "0", "3", "100", "viel", "1,5", "", null })]
    [InlineData(PluginSortDirection.Descending, new[] { "100", "3", "0", "-2", "-10", "viel", "1,5", "", null })]
    public void SortAndPageInMemory_SortAsNumber_OrdersByAmount_UnparseableNext_EmptyLast(PluginSortDirection direction, string?[] expected)
    {
        // Text order would put "-10" before "-2" and "100" before "3"; "viel" precedes "1,5" in the input.
        var rows = DateRows("3", "viel", "", "-2", "100", null, "1,5", "0", "-10");

        var page = PluginPageRows.SortAndPageInMemory(
            rows, new PluginPageQuery { SortKey = "at", SortDirection = direction, SortAsNumber = true });

        Assert.Equal(expected, page.Rows.Select(r => r["at"]));
    }

    [Fact]
    public void SortAndPageInMemory_SortAsNumber_AppliesInsideGroupPartitions()
    {
        IReadOnlyList<IReadOnlyDictionary<string, string?>> rows =
        [
            new Dictionary<string, string?> { [PluginPageRowKeys.GroupKey] = "g", ["at"] = "500" },
            new Dictionary<string, string?> { [PluginPageRowKeys.GroupKey] = "g", ["at"] = "" },
            new Dictionary<string, string?> { [PluginPageRowKeys.GroupKey] = "g", ["at"] = "12.5" },
            new Dictionary<string, string?> { [PluginPageRowKeys.GroupKey] = "g", ["at"] = "-7" },
            new Dictionary<string, string?> { [PluginPageRowKeys.GroupKey] = "h", ["at"] = "Kopf" },
            new Dictionary<string, string?> { [PluginPageRowKeys.GroupKey] = "h", ["at"] = "2" },
            new Dictionary<string, string?> { [PluginPageRowKeys.GroupKey] = "h", ["at"] = "-1" },
        ];

        var page = PluginPageRows.SortAndPageInMemory(
            rows, new PluginPageQuery { SortKey = "at", SortDirection = PluginSortDirection.Descending, SortAsNumber = true });

        Assert.Equal(["500", "12.5", "-7", "", "Kopf", "2", "-1"], page.Rows.Select(r => r["at"]));
    }

    [Fact]
    public async Task LegacyProvider_SortsAmounts_ThroughTheDefaultImplementation()
    {
        IPluginPageProvider provider = new LegacyProvider("100", "-2", "3", "-10");

        var page = await provider.GetRowsPageAsync(
            context: null!, new PluginPageQuery { SortKey = "name", SortAsNumber = true });

        Assert.Equal(["-10", "-2", "3", "100"], page.Rows.Select(r => r["name"]));
    }

    [Theory]
    [InlineData("-1234.5", -1234.5)]
    [InlineData("+3", 3)]
    [InlineData(" 0.00 ", 0)]
    public void TryParseAmount_ReadsInvariantDecimals(string text, double expected)
    {
        Assert.True(PluginPageRows.TryParseAmount(text, out var value));
        Assert.Equal((decimal)expected, value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1,5")]
    [InlineData("1.234,56 €")]
    [InlineData("1e3")]
    [InlineData("abc")]
    public void TryParseAmount_RejectsAnythingElse(string? text)
        => Assert.False(PluginPageRows.TryParseAmount(text, out _));

    // ---------------------------------------------------------------------------------------
    // Host-side clamping
    // ---------------------------------------------------------------------------------------

    [Fact]
    public void Clamp_Caps_The_Page_Size_A_Query_String_Can_Ask_For()
    {
        var clamped = PluginPageService.Clamp(
            new PluginPageQuery { PageSize = 100_000 }, Definition());

        Assert.Equal(PluginPageService.MaxPageSize, clamped.PageSize);
    }

    [Fact]
    public void Clamp_Falls_Back_To_The_Definitions_DefaultPageSize()
    {
        var clamped = PluginPageService.Clamp(
            new PluginPageQuery { PageSize = null },
            Definition() with { DefaultPageSize = 25 });

        Assert.Equal(25, clamped.PageSize);
    }

    [Fact]
    public void Clamp_Leaves_Paging_Off_When_Neither_Side_Asks_For_It()
    {
        var clamped = PluginPageService.Clamp(new PluginPageQuery(), Definition());

        Assert.Null(clamped.PageSize);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Clamp_Normalises_A_Page_Below_One(int page)
    {
        var clamped = PluginPageService.Clamp(new PluginPageQuery { Page = page }, Definition());

        Assert.Equal(1, clamped.Page);
    }

    [Fact]
    public void Clamp_Drops_A_Sort_Key_The_Definition_Did_Not_Mark_Sortable()
    {
        var clamped = PluginPageService.Clamp(
            new PluginPageQuery { SortKey = "secret" }, Definition());

        Assert.Null(clamped.SortKey);
    }

    [Fact]
    public void Clamp_Keeps_A_Sort_Key_The_Definition_Marked_Sortable()
    {
        var clamped = PluginPageService.Clamp(
            new PluginPageQuery { SortKey = "name" }, Definition());

        Assert.Equal("name", clamped.SortKey);
    }

    // ---------------------------------------------------------------------------------------
    // Binary compatibility of the records that gained properties
    // ---------------------------------------------------------------------------------------

    [Fact]
    public void PluginPageDefinition_Still_Has_Its_Seven_Argument_Constructor()
    {
        // A plugin compiled against 1.10.0 calls this constructor by signature. Turning
        // DefaultPageSize into a constructor parameter would have changed the arity and broken
        // every already-packaged plugin at load time.
        var ctor = typeof(PluginPageDefinition).GetConstructors()
            .SingleOrDefault(c => c.GetParameters().Length == 7);

        Assert.NotNull(ctor);
    }

    [Fact]
    public void PluginPageColumn_Still_Has_Its_Two_Argument_Constructor()
    {
        var ctor = typeof(PluginPageColumn).GetConstructors()
            .SingleOrDefault(c => c.GetParameters().Length == 2);

        Assert.NotNull(ctor);
    }

    [Fact]
    public void New_Properties_Default_To_The_Pre_1_11_Behaviour()
    {
        var definition = new PluginPageDefinition("k", "T", "id", [], [], null, null);
        var column = new PluginPageColumn("name", "Name");

        Assert.Null(definition.DefaultPageSize);
        Assert.False(column.Sortable);
    }

    // ---------------------------------------------------------------------------------------

    private static IReadOnlyList<IReadOnlyDictionary<string, string?>> Rows(params string[] names)
        => names
            .Select(IReadOnlyDictionary<string, string?> (n) => new Dictionary<string, string?> { ["name"] = n })
            .ToList();

    private static PluginPageDefinition Definition()
        => new(
            "page", "Page", "id",
            [new PluginPageColumn("name", "Name") { Sortable = true }, new PluginPageColumn("secret", "Secret")],
            [],
            null,
            null);
}
