using System.Text.Json;
using ClubGear.Plugin.Contracts;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// Contract 1.17.0 (CORE-02). The file additions are additive: a plugin built against 1.16.0 keeps
/// compiling and loading, so the compatibility floor stays at 1.13.0.
/// </summary>
public sealed class PluginFileContractTests
{
    [Fact]
    public void FileReference_ArgumentEncoding_RoundTrips()
    {
        IReadOnlyList<PluginFileReference> files =
        [
            new("0123456789abcdef0123456789abcdef", "Beleg März.pdf", "application/pdf", 1234),
            new("fedcba9876543210fedcba9876543210", "foto \"1\".jpg", "image/jpeg", 10L * 1024 * 1024),
        ];

        var parsed = PluginFileReference.ParseArgument(PluginFileReference.ToArgument(files));

        Assert.Equal(files, parsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"reference\":\"x\"}")]
    public void FileReference_ParseArgument_ReturnsEmpty_ForMissingOrMalformedValues(string? value)
    {
        Assert.Empty(PluginFileReference.ParseArgument(value));
    }

    [Fact]
    public async Task Files_DefaultImplementation_DeletesNothing()
    {
        IPluginHostContext legacy = new ContextWrittenAgainst116();

        Assert.False(await legacy.Files.DeleteAsync("0123456789abcdef0123456789abcdef"));
    }

    [Fact]
    public async Task CanReadFile_LegacyProviderWithoutOverride_IsDenied()
    {
        IPluginPageProvider legacy = new ProviderWrittenAgainst116();

        Assert.False(await legacy.CanReadFileAsync(new ContextWrittenAgainst116(), "0123456789abcdef0123456789abcdef"));
    }

    [Fact]
    public void PageColumn_IsFileColumn_DefaultsToFalse()
    {
        Assert.False(new PluginPageColumn("belege", "Belege").IsFileColumn);
    }

    [Fact]
    public void Version_IsAtLeast_1_17_0_And_TheFloor_StaysAt_1_13_0()
    {
        Assert.True(ContractVersion.Current >= new Version(1, 17, 0));
        Assert.Equal(new Version(1, 13, 0), ContractVersion.MinimumSupported);
    }

    [Fact]
    public void FieldType_ExistingValues_AreUnchanged_AndFileIsAppended()
    {
        Assert.Equal(
            ["Text", "MultilineText", "Number", "Date", "Boolean", "Select", "Combo", "Secret"],
            Enumerable.Range(0, 8).Select(value => ((PluginSchemaFieldType)value).ToString()));
        Assert.Equal(8, (int)PluginSchemaFieldType.File);
    }

    [Theory]
    [InlineData(typeof(PluginFieldSchema), 9)]
    [InlineData(typeof(PluginPageCommand), 6)]
    [InlineData(typeof(PluginFieldSchemaConstraint), 8)]
    public void ExistingConstructors_KeepTheirArity(Type type, int arity)
    {
        Assert.Contains(type.GetConstructors(), ctor => ctor.GetParameters().Length == arity);
    }

    [Fact]
    public void FileFieldOptions_Default_ToOneFile_WithinHostLimits()
    {
        var options = new PluginFileFieldOptions();

        Assert.Equal(1, options.MaxFiles);
        Assert.Null(options.MaxBytesPerFile);
        Assert.Null(options.AllowedContentTypes);
        Assert.Null(new PluginFieldSchema("Name", "Name").File);
    }

    [Fact]
    public void FieldSchema_JsonRoundTrip_WithAndWithoutFile()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var plain = new PluginFieldSchema("Name", "Name", Required: true);
        var file = new PluginFieldSchema("Beleg", "Beleg", PluginSchemaFieldType.File)
        {
            File = new PluginFileFieldOptions { MaxFiles = 3, MaxBytesPerFile = 1024, AllowedContentTypes = ["image/png"] }
        };

        var plainBack = JsonSerializer.Deserialize<PluginFieldSchema>(JsonSerializer.Serialize(plain, options), options);
        var fileBack = JsonSerializer.Deserialize<PluginFieldSchema>(JsonSerializer.Serialize(file, options), options)!;

        Assert.Equal(plain, plainBack);
        Assert.Equal(PluginSchemaFieldType.File, fileBack.InputType);
        Assert.Equal(3, fileBack.File!.MaxFiles);
        Assert.Equal(1024, fileBack.File.MaxBytesPerFile);
        Assert.Equal(["image/png"], fileBack.File.AllowedContentTypes!);
    }

    /// <summary>A plugin test double written before 1.17.0: it does not implement Files.</summary>
    private sealed class ProviderWrittenAgainst116 : IPluginPageProvider
    {
        public Task<PluginPageDefinition> GetPageDefinitionAsync(IPluginHostContext context, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<IReadOnlyDictionary<string, string?>>> GetRowsAsync(
            IPluginHostContext context, string? filterValue, string? entityKey, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task<PluginCommandResult> ExecuteCommandAsync(
            IPluginHostContext context, string commandKey, string? entityKey,
            IReadOnlyDictionary<string, string> arguments, CancellationToken ct = default)
            => throw new NotSupportedException();
    }

    private sealed class ContextWrittenAgainst116 : IPluginHostContext
    {
        public IPluginMetadataFacade Metadata => throw new NotSupportedException();
        public IPluginMemberReader Members => throw new NotSupportedException();
        public IPluginMemberActionFacade MemberActions => throw new NotSupportedException();
        public IPluginDataStore Persistence => throw new NotSupportedException();
        public IPluginPermissionFacade Permissions => throw new NotSupportedException();
    }
}
