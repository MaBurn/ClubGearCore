using ClubGear.Plugin.Contracts;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// Contract 1.20.0 (generic plugin pages). Every addition is additive: the floor stays at 1.13.0.
/// </summary>
public sealed class PluginPageContractTests
{
    [Fact]
    public void Version_IsAtLeast_1_21_0_And_TheFloor_StaysAt_1_13_0()
    {
        Assert.True(ContractVersion.Current >= new Version(1, 21, 0));
        Assert.Equal(new Version(1, 13, 0), ContractVersion.MinimumSupported);
    }

    [Fact]
    public void ReservedRowKeys_KeepTheirValues()
    {
        // CORE-48. Plugins already send these literals; the values are a stable public API.
        Assert.Equal("AvailableCommands", PluginPageRowKeys.AvailableCommands);
        Assert.Equal("CommandArguments", PluginPageRowKeys.CommandArguments);
        Assert.Equal("GroupTitle", PluginPageRowKeys.GroupTitle);
        Assert.Equal("GroupKey", PluginPageRowKeys.GroupKey);
        Assert.Equal("DisabledCommands", PluginPageRowKeys.DisabledCommands);
        Assert.Equal("GroupDepth", PluginPageRowKeys.GroupDepth);
    }

    [Fact]
    public void Column_DefaultsToVisible_AndUnlocked()
    {
        var column = new PluginPageColumn("Id", "ID");

        Assert.True(column.DefaultVisible);
        Assert.False(column.Locked);
    }

    [Fact]
    public void Column_PositionalConstructor_IsUnchanged()
    {
        // Additive only: the new flags are init-only, already-compiled plugins call (Key, Label).
        var constructor = Assert.Single(typeof(PluginPageColumn).GetConstructors(),
            c => c.GetParameters().All(p => p.ParameterType != typeof(PluginPageColumn)));
        Assert.Equal(["Key", "Label"], constructor.GetParameters().Select(p => p.Name!));
    }

    [Fact]
    public void Definition_HasNoGroupLayout_ByDefault()
    {
        var definition = new PluginPageDefinition("page", "Seite", "Id", [], [], null, null);

        Assert.Null(definition.GroupLayout);
    }

    [Fact]
    public void GroupLayout_DefaultsToNoHeaderFields_NoGroupCommands_AndHostTexts()
    {
        var layout = new PluginPageGroupLayout();

        Assert.Empty(layout.HeaderFields);
        Assert.Empty(layout.GroupCommandKeys);
        Assert.Null(layout.InlineCreateCommandKey);
        Assert.Null(layout.EmptyGroupText);
    }

    [Fact]
    public void Command_HasNoConfirmation_ByDefault_AndKeepsItsPositionalConstructor()
    {
        var command = new PluginPageCommand("delete", "Löschen", null, null, null, true);

        Assert.Null(command.Confirmation);
        var constructor = Assert.Single(typeof(PluginPageCommand).GetConstructors(),
            c => c.GetParameters().All(p => p.ParameterType != typeof(PluginPageCommand)));
        Assert.Equal(["Key", "Label", "Icon", "RequiredPermission", "Schema", "RequiresEntityKey"],
            constructor.GetParameters().Select(p => p.Name!));
    }

    [Fact]
    public void Confirmation_DefaultsToTheCommandLabel_AndIsNotDestructive()
    {
        var confirmation = new PluginCommandConfirmation("Wirklich löschen?");

        Assert.Equal("Wirklich löschen?", confirmation.Message);
        Assert.Null(confirmation.Title);
        Assert.Null(confirmation.ConfirmLabel);
        Assert.False(confirmation.IsDestructive);
    }

    [Fact]
    public void FieldSchema_HasNoDefaultValue_ByDefault()
    {
        Assert.Null(new PluginFieldSchema("Name", "Name").DefaultValue);
    }

    [Fact]
    public void FieldSchema_DefaultValue_SerializesAsCamelCase_ForTheModal()
    {
        // The views serialize schemas camelCase; the modal reads field.defaultValue.
        var json = System.Text.Json.JsonSerializer.Serialize(
            new PluginFieldSchema("Datum", "Datum", PluginSchemaFieldType.Date) { DefaultValue = "2026-11-20" },
            new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase });

        Assert.Contains("\"defaultValue\":\"2026-11-20\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void FieldSchema_HasNoColumnKey_ByDefault()
    {
        Assert.Null(new PluginFieldSchema("Name", "Name").ColumnKey);
        Assert.Null(new PluginPageGroupLayout().InlineCreateCommandKey);
    }

    [Fact]
    public void Column_IsNoDateOrBadgeColumn_ByDefault_AndTheQueryDoesNotSortAsDate()
    {
        var column = new PluginPageColumn("Status", "Status");

        Assert.False(column.IsDateColumn);
        Assert.Null(column.StatusBadges);
        Assert.False(new PluginPageQuery().SortAsDate);
    }

    [Fact]
    public void BadgeTones_KeepTheirNamesAndOrder()
    {
        Assert.Equal(
            ["Neutral", "Info", "Success", "Warning", "Danger"],
            Enum.GetNames<PluginBadgeTone>());
        Assert.Equal(PluginBadgeTone.Neutral, default(PluginBadgeTone));
    }

    [Fact]
    public void Column_IsNoAmountColumn_ByDefault_AndTheQueryDoesNotSortAsNumber()
    {
        Assert.False(new PluginPageColumn("Betrag", "Betrag (€)").IsSignedAmountColumn);
        Assert.False(new PluginPageQuery().SortAsNumber);
    }

    [Fact]
    public void AmountAdditions_KeepTheConstructorArity()
    {
        // CORE-55 added init-only properties only: the constructors compiled plugins call still exist.
        Assert.Equal([2], typeof(PluginPageColumn).GetConstructors()
            .Where(c => c.GetParameters().All(p => p.ParameterType == typeof(string)))
            .Select(c => c.GetParameters().Length));
        Assert.NotNull(typeof(PluginPageQuery).GetConstructor(Type.EmptyTypes));
    }
}
