using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Core;
using Xunit;

namespace ClubGear.ArchitectureTests;

public sealed class PluginPageRenderRulesTests
{
    private static Dictionary<string, string?> Row(string? availableCommands)
        => new() { ["Id"] = "1", [PluginPageRowKeys.AvailableCommands] = availableCommands };

    [Fact]
    public void ParseAvailableCommands_MissingKey_MeansAll()
        => Assert.Null(PluginPageRenderRules.ParseAvailableCommands(new Dictionary<string, string?> { ["Id"] = "1" }));

    [Fact]
    public void ParseAvailableCommands_NullValue_MeansAll()
        => Assert.Null(PluginPageRenderRules.ParseAvailableCommands(Row(null)));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" , ")]
    public void ParseAvailableCommands_EmptyOrWhitespace_MeansNone(string value)
    {
        var parsed = PluginPageRenderRules.ParseAvailableCommands(Row(value));

        Assert.NotNull(parsed);
        Assert.Empty(parsed);
    }

    [Fact]
    public void ParseAvailableCommands_TrimsAndIgnoresCase()
    {
        var parsed = PluginPageRenderRules.ParseAvailableCommands(Row("a, b"));

        Assert.NotNull(parsed);
        Assert.Equal(2, parsed.Count);
        Assert.Contains("a", parsed);
        Assert.Contains("B", parsed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void NormalizeRows_BelowContract_1_20_DropsAnEmptyValue_SoItKeepsMeaningAll(string value)
    {
        var rows = PluginPageRenderRules.NormalizeRows([Row(value), Row("edit")], new Version(1, 19, 0));

        Assert.Null(PluginPageRenderRules.ParseAvailableCommands(rows[0]));
        Assert.Equal("1", rows[0]["Id"]);
        Assert.Equal("edit", rows[1][PluginPageRowKeys.AvailableCommands]);
    }

    [Fact]
    public void NormalizeRows_FromContract_1_20_KeepsAnEmptyValue_SoItMeansNone()
    {
        IReadOnlyList<IReadOnlyDictionary<string, string?>> rows = [Row("")];

        var normalized = PluginPageRenderRules.NormalizeRows(rows, new Version(1, 20, 0));

        Assert.Same(rows, normalized);
        Assert.Empty(PluginPageRenderRules.ParseAvailableCommands(normalized[0])!);
    }

    [Fact]
    public void NormalizeRows_KeepsTheRowsKeyComparer()
    {
        var row = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["Id"] = "1",
            [PluginPageRowKeys.AvailableCommands] = ""
        };

        var normalized = PluginPageRenderRules.NormalizeRows([row], new Version(1, 13, 0));

        Assert.Equal("1", normalized[0]["id"]);
        Assert.False(normalized[0].ContainsKey(PluginPageRowKeys.AvailableCommands));
    }

    // ---- ResolveColumns (CORE-40a) ----

    private static readonly IReadOnlySet<string> NoInlineFields = new HashSet<string>();

    private static PluginPageDefinition Page(params PluginPageColumn[] columns)
        => new("p", "P", "Id", columns, [], null, null);

    private static IReadOnlyList<IReadOnlyDictionary<string, string?>> Rows(Dictionary<string, string?> row) => [row];

    private static PluginPageColumnPreferenceState Preference(string[] hidden, string[]? order)
        => new(hidden.ToHashSet(StringComparer.OrdinalIgnoreCase), order);

    private static string[] Keys(IEnumerable<PluginPageColumn> columns) => columns.Select(c => c.Key).ToArray();

    [Fact]
    public void ResolveColumns_WithoutPreference_ShowsColumnsWithDataInDeclarationOrder()
    {
        // Today's behaviour without a saved choice: empty columns of this group are hidden.
        var page = Page(new("Id", "ID"), new("Name", "Name"), new("Iban", "IBAN"));
        var rows = Rows(new() { ["Id"] = "1", ["Name"] = "A", ["Iban"] = " " });

        Assert.Equal(["Id", "Name"], Keys(PluginPageRenderRules.ResolveColumns(page, null, rows, NoInlineFields)));
    }

    [Fact]
    public void ResolveColumns_LegacyPreferenceWithoutOrder_HidesTheHiddenKeys()
    {
        var page = Page(new("Id", "ID"), new("Name", "Name"), new("Ort", "Ort"));
        var rows = Rows(new() { ["Id"] = "1", ["Name"] = "A", ["Ort"] = "B" });

        var shown = PluginPageRenderRules.ResolveColumns(page, Preference(["name"], null), rows, NoInlineFields);

        Assert.Equal(["Id", "Ort"], Keys(shown));
    }

    [Fact]
    public void ResolveColumns_DefaultHiddenColumn_StaysHiddenUntilTheUserSavesItOn()
    {
        var page = Page(new("Id", "ID"), new("Notiz", "Notiz") { DefaultVisible = false });
        var rows = Rows(new() { ["Id"] = "1", ["Notiz"] = "x" });

        Assert.Equal(["Id"], Keys(PluginPageRenderRules.ResolveColumns(page, null, rows, NoInlineFields)));
        // A legacy preference does not know the column: the default still applies.
        Assert.Equal(["Id"], Keys(PluginPageRenderRules.ResolveColumns(page, Preference([], null), rows, NoInlineFields)));
        // Saved with the full order and not hidden: the user switched it on.
        Assert.Equal(["Id", "Notiz"], Keys(PluginPageRenderRules.ResolveColumns(page, Preference([], ["Id", "Notiz"]), rows, NoInlineFields)));
        // A column added after the save is not known, so its default applies.
        var later = Page(new("Id", "ID"), new("Notiz", "Notiz") { DefaultVisible = false }, new("Neu", "Neu") { DefaultVisible = false });
        Assert.Equal(["Id", "Notiz"], Keys(PluginPageRenderRules.ResolveColumns(later, Preference([], ["Id", "Notiz"]), rows, NoInlineFields)));
    }

    [Fact]
    public void ResolveColumns_LockedColumn_IsShownEvenWhenHiddenOrEmpty()
    {
        var page = Page(new("Id", "ID") { Locked = true }, new("Name", "Name"));
        var rows = Rows(new() { ["Name"] = "A" });

        var shown = PluginPageRenderRules.ResolveColumns(page, Preference(["Id"], ["Id", "Name"]), rows, NoInlineFields);

        Assert.Equal(["Id", "Name"], Keys(shown));
        Assert.True(PluginPageRenderRules.IsWanted(page.Columns[0], Preference(["Id"], ["Id"])));
    }

    [Fact]
    public void ResolveColumns_UnknownStoredKeys_AreDropped()
    {
        var page = Page(new("Id", "ID"), new("Name", "Name"));
        var rows = Rows(new() { ["Id"] = "1", ["Name"] = "A", ["Weg"] = "x" });

        var shown = PluginPageRenderRules.ResolveColumns(page, Preference(["Gone"], ["Weg", "Name", "name", "Id"]), rows, NoInlineFields);

        Assert.Equal(["Name", "Id"], Keys(shown));
    }

    [Fact]
    public void ResolveColumns_AfterASave_EmptyColumnsStayHiddenPerGroup()
    {
        var page = Page(new("Id", "ID"), new("Iban", "IBAN"));
        var preference = Preference([], ["Id", "Iban"]);

        var withIban = PluginPageRenderRules.ResolveColumns(page, preference, Rows(new() { ["Id"] = "1", ["Iban"] = "DE" }), NoInlineFields);
        var withoutIban = PluginPageRenderRules.ResolveColumns(page, preference, Rows(new() { ["Id"] = "2" }), NoInlineFields);
        var inlineField = PluginPageRenderRules.ResolveColumns(page, preference, Rows(new() { ["Id"] = "2" }), new HashSet<string> { "Iban" });

        Assert.Equal(["Id", "Iban"], Keys(withIban));
        Assert.Equal(["Id"], Keys(withoutIban));
        Assert.Equal(["Id", "Iban"], Keys(inlineField));
    }

    [Fact]
    public void OrderColumns_InsertsMissingColumnsAfterTheirNearestPrecedingDeclaredColumn()
    {
        var page = Page(new("A", "A"), new("B", "B"), new("C", "C"), new("D", "D"));

        Assert.Equal(["A", "B", "C", "D"], Keys(PluginPageRenderRules.OrderColumns(page, null)));
        // Stored C, A: B follows A, D follows C; a missing first column goes to the start.
        Assert.Equal(["C", "D", "A", "B"], Keys(PluginPageRenderRules.OrderColumns(page, Preference([], ["C", "A"]))));
        Assert.Equal(["A", "B", "D", "C"], Keys(PluginPageRenderRules.OrderColumns(page, Preference([], ["B", "D", "C"]))));
    }

    [Fact]
    public void ResolveColumns_UserOrder_MovesLockedColumns_InsertsNewOnes_AndDropsUnknownKeys()
    {
        // "Neu" was declared after the save: it follows "Name", its nearest preceding present column.
        var page = Page(new("Id", "ID") { Locked = true }, new("Name", "Name"), new("Neu", "Neu"), new("Ort", "Ort"));
        var rows = Rows(new() { ["Id"] = "1", ["Name"] = "A", ["Neu"] = "n", ["Ort"] = "B" });
        var preference = Preference([], ["Ort", "Weg", "Name", "Id"]);

        Assert.Equal(["Ort", "Name", "Neu", "Id"], Keys(PluginPageRenderRules.ResolveColumns(page, preference, rows, NoInlineFields)));
        Assert.Equal(["Ort", "Name", "Neu", "Id"], Keys(PluginPageRenderRules.OrderColumns(page, preference)));
    }

    // ----------------------------------------------------------------
    // Slice 3: Group and ParseDisabledCommands
    // ----------------------------------------------------------------

    private static IReadOnlyDictionary<string, string?> Cells(params (string Key, string? Value)[] cells)
        => cells.ToDictionary(c => c.Key, c => c.Value);

    [Fact]
    public void Group_WithoutGroupInformation_IsOneHeaderlessGroup()
    {
        var groups = PluginPageRenderRules.Group([Cells(("Id", "1")), Cells(("Id", "2"))]);

        var group = Assert.Single(groups);
        Assert.Null(group.Key);
        Assert.Null(group.Title);
        Assert.False(group.HasHeader);
        Assert.Null(group.Header);
        Assert.Equal(2, group.Rows.Count);
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData("0", 0)]
    [InlineData("2", 2)]
    [InlineData("7", 3)]
    [InlineData("-1", 0)]
    [InlineData("zwei", 0)]
    [InlineData(" 1", 0)]
    public void Group_Depth_ComesFromTheHeaderRow_CappedAndDefaultingToZero(string? depth, int expected)
    {
        var groups = PluginPageRenderRules.Group(
        [
            Cells(("Id", "1"), (PluginPageRowKeys.GroupKey, "a"), (PluginPageRowKeys.GroupDepth, depth)),
            Cells(("Id", "2"), (PluginPageRowKeys.GroupKey, "a"), (PluginPageRowKeys.GroupDepth, "3")),
        ]);

        Assert.Equal(expected, Assert.Single(groups).Depth);
    }

    [Fact]
    public void Group_Depth_IsZero_WithoutHeader()
    {
        var group = Assert.Single(PluginPageRenderRules.Group([Cells(("Id", "1"), (PluginPageRowKeys.GroupDepth, "2"))]));

        Assert.Equal(0, group.Depth);
    }

    [Fact]
    public void Group_LegacyGroupTitle_GroupsByAdjacency()
    {
        var groups = PluginPageRenderRules.Group(
        [
            Cells(("Id", "0")),
            Cells(("Id", "1"), (PluginPageRowKeys.GroupTitle, "Kasse")),
            Cells(("Id", "2")),
            Cells(("Id", "3"), (PluginPageRowKeys.GroupTitle, " ")),
            Cells(("Id", "4"), (PluginPageRowKeys.GroupTitle, "Bank")),
        ]);

        Assert.Equal([null, "Kasse", "Bank"], groups.Select(g => g.Title));
        Assert.Equal([1, 3, 1], groups.Select(g => g.Rows.Count));
        Assert.Equal([false, true, true], groups.Select(g => g.HasHeader));
        Assert.Equal("1", groups[1].Header!["Id"]);
        Assert.All(groups, g => Assert.Null(g.Key));
    }

    [Fact]
    public void Group_ByGroupKey_IsContiguous_WithTheFirstRowAsHeader()
    {
        var groups = PluginPageRenderRules.Group(
        [
            Cells(("Id", "a"), (PluginPageRowKeys.GroupKey, "acc:1"), (PluginPageRowKeys.GroupTitle, "Kasse")),
            Cells(("Id", "a1"), (PluginPageRowKeys.GroupKey, "acc:1"), (PluginPageRowKeys.GroupTitle, "ignored")),
            Cells(("Id", "x"), (PluginPageRowKeys.GroupKey, null)),
            Cells(("Id", "b"), (PluginPageRowKeys.GroupKey, "acc:2")),
        ]);

        Assert.Equal(["acc:1", null, "acc:2"], groups.Select(g => g.Key));
        Assert.Equal(["Kasse", null, null], groups.Select(g => g.Title));
        Assert.Equal([true, false, true], groups.Select(g => g.HasHeader));
        Assert.Equal("a", groups[0].Header!["Id"]);
        Assert.Equal(["a", "a1"], groups[0].Rows.Select(r => r["Id"]));
        Assert.Equal("b", groups[2].Header!["Id"]);
    }

    [Fact]
    public void Group_RowsWithoutAnyRows_AreNoGroups()
        => Assert.Empty(PluginPageRenderRules.Group([]));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[\"delete\"]")]
    [InlineData("{\"delete\": ")]
    public void ParseDisabledCommands_MissingOrInvalid_DisablesNothing(string? json)
    {
        var row = Cells(("Id", "1"), (PluginPageRowKeys.DisabledCommands, json));

        Assert.Empty(PluginPageRenderRules.ParseDisabledCommands(row));
        Assert.Empty(PluginPageRenderRules.ParseDisabledCommands(Cells(("Id", "1"))));
    }

    [Fact]
    public void ParseDisabledCommands_ReadsStringReasons_CaseInsensitively_AndIgnoresOtherValues()
    {
        var row = Cells((PluginPageRowKeys.DisabledCommands,
            "{\"delete\": \"Konto hat Buchungen\", \"close\": \"\", \"edit\": 5, \"view\": null}"));

        var disabled = PluginPageRenderRules.ParseDisabledCommands(row);

        Assert.Equal(2, disabled.Count);
        Assert.Equal("Konto hat Buchungen", disabled["DELETE"]);
        Assert.Equal("", disabled["close"]);
        Assert.False(disabled.ContainsKey("edit"));
    }

    [Fact]
    public void ParseDisabledCommands_CapsTheReason_AndKeepsMarkupAsText()
    {
        var longReason = "<b>" + new string('x', 300);
        var row = Cells((PluginPageRowKeys.DisabledCommands,
            System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string> { ["delete"] = longReason })));

        var reason = PluginPageRenderRules.ParseDisabledCommands(row)["delete"];

        Assert.Equal(PluginPageRenderRules.MaxDisabledReasonLength, reason.Length);
        Assert.StartsWith("<b>", reason, StringComparison.Ordinal); // plain text: the views Razor-encode it
    }

    [Fact]
    public void ResolveConfirmation_FillsPlaceholders_FromCellsFirst_ThenArguments()
    {
        var row = Cells(("Name", "Vereinskonto"), ("Id", "12"));

        var text = PluginPageRenderRules.ResolveConfirmation(
            "Konto {Name} ({Id}) in {Year} löschen?", row, "{\"Name\": \"aus Argument\", \"Year\": 2026}");

        Assert.Equal("Konto Vereinskonto (12) in 2026 löschen?", text);
    }

    [Fact]
    public void ResolveConfirmation_NullCell_FallsBackToTheArgument_ArgumentKeysIgnoreCase()
    {
        var row = Cells(("Name", null));

        Assert.Equal("Konto X", PluginPageRenderRules.ResolveConfirmation("Konto {Name}", row, "{\"name\": \"X\"}"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[1, 2]")]
    [InlineData("{\"Other\": \"x\", \"Nested\": {\"a\": 1}, \"Missing\": null}")]
    public void ResolveConfirmation_UnknownPlaceholder_StaysVerbatim(string? arguments)
    {
        var text = PluginPageRenderRules.ResolveConfirmation("{Missing} {Nested} { Name } {}", Cells(("Id", "1")), arguments);

        Assert.Equal("{Missing} {Nested} { Name } {}", text);
    }

    [Fact]
    public void ResolveConfirmation_SubstitutesPlainText_InOnePass()
    {
        // A cell holding a placeholder or markup is inserted as is: not resolved again, not interpreted.
        var row = Cells(("Name", "{Id} <b>x</b>"), ("Id", "1"));

        Assert.Equal("Löschen: {Id} <b>x</b> / 1", PluginPageRenderRules.ResolveConfirmation("Löschen: {Name} / {Id}", row, null));
    }

    [Fact]
    public void ResolveConfirmation_WithoutRow_UsesOnlyArguments()
    {
        Assert.Equal("Ja 5", PluginPageRenderRules.ResolveConfirmation("Ja {N}", null, "{\"N\": 5}"));
    }

    // ---- Inline create row (CORE-42b) ----

    private static readonly IReadOnlyDictionary<string, string?> Header =
        Cells((PluginPageRowKeys.GroupKey, "g1"), (PluginPageRowKeys.CommandArguments, "{\"KontoId\": 5}"));

    private static PluginPageDefinition InlinePage(params PluginFieldSchema[] fields)
        => new("p", "P", "Id",
            [new PluginPageColumn("Datum", "Datum"), new PluginPageColumn("Betrag", "Betrag"), new PluginPageColumn("Notiz", "Notiz") { DefaultVisible = false }],
            [new PluginPageCommand("buchen", "Buchen", null, "x.write", fields, false)],
            null, null)
        {
            GroupLayout = new PluginPageGroupLayout { InlineCreateCommandKey = "buchen" }
        };

    private static PluginFieldSchema Field(string key, string? columnKey, PluginSchemaFieldType type = PluginSchemaFieldType.Text)
        => new(key, key, type) { ColumnKey = columnKey };

    [Fact]
    public void ResolveInlineCreate_PlacesEachFieldUnderItsColumn()
    {
        var inline = PluginPageRenderRules.ResolveInlineCreate(
            InlinePage(Field("Datum", "Datum", PluginSchemaFieldType.Date), Field("Betrag", "betrag", PluginSchemaFieldType.Number)),
            null, Header);

        Assert.NotNull(inline);
        Assert.Equal(PluginPageInlineCreateMode.Inline, inline.Mode);
        Assert.Equal("buchen", inline.Command.Key);
        Assert.Equal(2, inline.FieldColumns.Count);
        Assert.Contains("Datum", inline.FieldColumns);
        Assert.Contains("Betrag", inline.FieldColumns);
        Assert.Null(inline.DisabledReason);
    }

    [Fact]
    public void ResolveInlineCreate_IsAbsent_WithoutLayoutKey_HeaderRow_Permission_OrAvailability()
    {
        var page = InlinePage(Field("Datum", "Datum"));

        Assert.Null(PluginPageRenderRules.ResolveInlineCreate(page with { GroupLayout = new PluginPageGroupLayout() }, null, Header));
        Assert.Null(PluginPageRenderRules.ResolveInlineCreate(page with { GroupLayout = null }, null, Header));
        Assert.Null(PluginPageRenderRules.ResolveInlineCreate(page, null, null));
        // The permission-filtered definition no longer holds the command: no inline row, no fallback.
        Assert.Null(PluginPageRenderRules.ResolveInlineCreate(page with { Commands = [] }, null, Header));
        // The header row's AvailableCommands leave it out ("" means none on 1.20.0).
        Assert.Null(PluginPageRenderRules.ResolveInlineCreate(page, null, Cells((PluginPageRowKeys.AvailableCommands, "andere"))));
        Assert.Null(PluginPageRenderRules.ResolveInlineCreate(page, null, Cells((PluginPageRowKeys.AvailableCommands, ""))));
        Assert.NotNull(PluginPageRenderRules.ResolveInlineCreate(page, null, Cells((PluginPageRowKeys.AvailableCommands, "BUCHEN"))));
    }

    [Fact]
    public void ResolveInlineCreate_DisabledForTheGroup_ShowsTheReason()
    {
        var header = Cells((PluginPageRowKeys.DisabledCommands, "{\"buchen\": \"Konto gesperrt\"}"));

        var inline = PluginPageRenderRules.ResolveInlineCreate(InlinePage(Field("Datum", "Datum")), null, header);

        Assert.NotNull(inline);
        Assert.Equal(PluginPageInlineCreateMode.Disabled, inline.Mode);
        Assert.Equal("Konto gesperrt", inline.DisabledReason);
        Assert.Empty(inline.FieldColumns);
    }

    [Theory]
    [InlineData("Datum", null, PluginSchemaFieldType.Text)]
    [InlineData("Datum", "Unbekannt", PluginSchemaFieldType.Text)]
    [InlineData("Notiz", "Notiz", PluginSchemaFieldType.Text)] // default-hidden column
    [InlineData("Beleg", "Datum", PluginSchemaFieldType.File)]
    public void ResolveInlineCreate_FallsBackToTheModal_WhenAFieldCannotSitInline(string key, string? columnKey, PluginSchemaFieldType type)
    {
        var inline = PluginPageRenderRules.ResolveInlineCreate(InlinePage(Field("Betrag", "Betrag"), Field(key, columnKey, type)), null, Header);

        Assert.NotNull(inline);
        Assert.Equal(PluginPageInlineCreateMode.Modal, inline.Mode);
        Assert.Empty(inline.FieldColumns);
    }

    [Fact]
    public void ResolveInlineCreate_FollowsTheUsersColumnChoice()
    {
        var page = InlinePage(Field("Betrag", "Betrag"), Field("Notiz", "Notiz"));

        // The user hid "Betrag": modal. The user switched on the default-hidden "Notiz": inline.
        Assert.Equal(PluginPageInlineCreateMode.Modal,
            PluginPageRenderRules.ResolveInlineCreate(page, Preference(["Betrag"], ["Datum", "Betrag", "Notiz"]), Header)!.Mode);
        Assert.Equal(PluginPageInlineCreateMode.Inline,
            PluginPageRenderRules.ResolveInlineCreate(page, Preference([], ["Datum", "Betrag", "Notiz"]), Header)!.Mode);
    }

    [Fact]
    public void ResolveInlineCreate_InlineColumns_StayVisible_OnAnEmptyGroup()
    {
        var page = InlinePage(Field("Betrag", "Betrag"));
        var inline = PluginPageRenderRules.ResolveInlineCreate(page, null, Header)!;

        Assert.Equal(["Betrag"], Keys(PluginPageRenderRules.ResolveColumns(page, null, [], inline.FieldColumns)));
        Assert.Empty(PluginPageRenderRules.ResolveColumns(page, null, [], NoInlineFields));
    }

    [Fact]
    public void ResolveInlineCreate_WithoutSchema_IsAnInlineRowWithOnlyTheButton()
    {
        var page = InlinePage() with { Commands = [new PluginPageCommand("buchen", "Buchen", null, null, null, false)] };

        var inline = PluginPageRenderRules.ResolveInlineCreate(page, null, Header)!;

        Assert.Equal(PluginPageInlineCreateMode.Inline, inline.Mode);
        Assert.Empty(inline.FieldColumns);
    }

    [Fact]
    public void PresetValue_TakesTheArgument_ThenTheDefault_NeverSecretOrFile()
    {
        var arguments = PluginPageRenderRules.ParseArguments("{\"kontoid\": 5, \"Text\": \"a\", \"Leer\": null}");

        Assert.Equal("5", PluginPageRenderRules.PresetValue(new PluginFieldSchema("KontoId", "Konto"), arguments));
        Assert.Equal("a", PluginPageRenderRules.PresetValue(new PluginFieldSchema("Text", "Text") { DefaultValue = "d" }, arguments));
        Assert.Equal("d", PluginPageRenderRules.PresetValue(new PluginFieldSchema("Leer", "Leer") { DefaultValue = "d" }, arguments));
        Assert.Null(PluginPageRenderRules.PresetValue(new PluginFieldSchema("Neu", "Neu"), arguments));
        Assert.Null(PluginPageRenderRules.PresetValue(
            new PluginFieldSchema("Text", "Text", PluginSchemaFieldType.Secret) { DefaultValue = "d" }, arguments));
        Assert.Null(PluginPageRenderRules.PresetValue(
            new PluginFieldSchema("Text", "Text", PluginSchemaFieldType.File) { DefaultValue = "d" }, arguments));
        Assert.Empty(PluginPageRenderRules.ParseArguments("not json"));
    }

    [Fact]
    public void PresetValue_NeverPrefillsAMemberField()
    {
        // CORE-56. A prefilled member label would need an id-to-name lookup that could enumerate members.
        var arguments = PluginPageRenderRules.ParseArguments("{\"Mitglied\": 7}");

        Assert.Null(PluginPageRenderRules.PresetValue(
            new PluginFieldSchema("Mitglied", "Mitglied", PluginSchemaFieldType.Member) { DefaultValue = "8" }, arguments));
    }

    // Slice 7 (CORE-40c): status badges

    [Theory]
    [InlineData(PluginBadgeTone.Neutral, "bg-secondary")]
    [InlineData(PluginBadgeTone.Info, "bg-info text-dark")]
    [InlineData(PluginBadgeTone.Success, "bg-success")]
    [InlineData(PluginBadgeTone.Warning, "bg-warning text-dark")]
    [InlineData(PluginBadgeTone.Danger, "bg-danger")]
    [InlineData((PluginBadgeTone)42, "bg-secondary")]
    public void BadgeClass_MapsEachToneToItsBootstrap51Class(PluginBadgeTone tone, string expected)
    {
        Assert.Equal(expected, PluginPageRenderRules.BadgeClass(tone));
    }

    [Fact]
    public void BadgeTone_LooksUpIgnoringCase_AndFallsBackToNeutral()
    {
        var badges = new Dictionary<string, PluginBadgeTone>
        {
            ["Offen"] = PluginBadgeTone.Warning,
            ["offen"] = PluginBadgeTone.Info,
            ["Bezahlt"] = PluginBadgeTone.Success
        };

        Assert.Equal(PluginBadgeTone.Info, PluginPageRenderRules.BadgeTone(badges, "offen"));
        Assert.Equal(PluginBadgeTone.Warning, PluginPageRenderRules.BadgeTone(badges, "Offen"));
        Assert.Equal(PluginBadgeTone.Success, PluginPageRenderRules.BadgeTone(badges, "BEZAHLT"));
        Assert.Equal(PluginBadgeTone.Neutral, PluginPageRenderRules.BadgeTone(badges, "storniert"));
        Assert.Equal(PluginBadgeTone.Neutral, PluginPageRenderRules.BadgeTone(new Dictionary<string, PluginBadgeTone>(), "x"));
    }

    [Theory]
    [InlineData("-1234.5", "\u22121.234,5", -1)]
    [InlineData("3", "+3", 1)]
    [InlineData("+1234567.25", "+1.234.567,25", 1)]
    [InlineData("0.00", "0,00", 0)]
    [InlineData("-0", "0", 0)]
    public void FormatSignedAmount_RendersGermanWithSign_KeepingDecimalPlaces(string value, string text, int sign)
        => Assert.Equal((text, sign), PluginPageRenderRules.FormatSignedAmount(value));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1,5")]
    [InlineData("1.234,56 €")]
    [InlineData("abc")]
    public void FormatSignedAmount_ReturnsNull_ForAnUnparseableValue(string? value)
        => Assert.Null(PluginPageRenderRules.FormatSignedAmount(value));
}
