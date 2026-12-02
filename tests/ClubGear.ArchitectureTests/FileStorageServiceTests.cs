using System.Security.Claims;
using System.Text;
using ClubGear.Data;
using ClubGear.Plugin.Contracts;
using ClubGear.Services;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Core;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>CORE-02. Validation, naming, ownership and backend rules of <see cref="FileStorageService"/>.</summary>
public sealed class FileStorageServiceTests : IDisposable
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private static readonly byte[] Pdf = "%PDF-1.7 body"u8.ToArray();

    private readonly string _root = Path.Combine(Path.GetTempPath(), "clubgear-files-" + Guid.NewGuid().ToString("N"));
    private readonly SqliteConnection _connection = new("Filename=:memory:");
    private readonly ApplicationDbContext _dbContext;
    private readonly StubProviderRegistry _providers = new();
    private readonly RecordingAudit _audit = new();

    public FileStorageServiceTests()
    {
        _connection.Open();
        _dbContext = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _dbContext.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        _connection.Dispose();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private FileStorageService CreateSut()
        => new(_dbContext, new LocalFileStorageBackend(_root), _providers, _providers, _audit, NullLogger<FileStorageService>.Instance);

    private Task<FileStoreResult> StoreAsync(string name, byte[] bytes, FileStoreRules? rules = null, string module = "plugin.a")
        => CreateSut().StoreAsync(module, "page", name, new MemoryStream(bytes), rules, "user-1");

    [Fact]
    public async Task Store_ValidFile_KeepsBytesUnderTheReference_AndAuditsWithoutTheFileName()
    {
        var result = await StoreAsync("Beleg.png", Png);

        var file = Assert.IsType<PluginFileReference>(result.File);
        Assert.Null(result.Error);
        Assert.Matches("^[0-9a-f]{32}$", file.Reference);
        Assert.Equal(("Beleg.png", "image/png", (long)Png.Length), (file.FileName, file.ContentType, file.SizeBytes));
        Assert.Equal(Png, await File.ReadAllBytesAsync(Path.Combine(_root, file.Reference[..2], file.Reference)));

        var row = await CreateSut().FindAsync(file.Reference);
        Assert.Equal(("plugin.a", "page", "local", "user-1"), (row!.OwnerModuleId, row.PageKey, row.Backend, row.CreatedByUserId));

        var audit = Assert.Single(_audit.Records);
        Assert.Equal(("file.stored", "plugin:plugin.a", file.Reference), (audit.Action, audit.Source, audit.TargetId));
        Assert.DoesNotContain("Beleg", System.Text.Json.JsonSerializer.Serialize(audit));
    }

    [Fact]
    public async Task Store_RejectsEmptyFiles_AndFilesOverTheHostOrFieldLimit()
    {
        Assert.NotNull((await StoreAsync("leer.txt", [])).Error);
        Assert.NotNull((await StoreAsync("gross.txt", Encoding.UTF8.GetBytes(new string('a', (int)FileStorageLimits.MaxFileBytes + 1)))).Error);
        Assert.NotNull((await StoreAsync("feld.txt", "elf zeichen"u8.ToArray(), new FileStoreRules(MaxBytesPerFile: 10))).Error);

        // A field cannot raise the host cap.
        var huge = Encoding.UTF8.GetBytes(new string('a', (int)FileStorageLimits.MaxFileBytes + 1));
        Assert.NotNull((await StoreAsync("gross.txt", huge, new FileStoreRules(MaxBytesPerFile: long.MaxValue))).Error);

        Assert.Empty(_dbContext.StoredFiles);
        Assert.False(Directory.Exists(_root) && Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories).Any());
    }

    [Theory]
    [InlineData("bild.png", "pdf")]      // extension and content disagree
    [InlineData("doku.pdf", "png")]
    [InlineData("text.txt", "nul")]      // NUL byte is not text
    [InlineData("bild.svg", "svg")]      // not on the host allowlist at all
    [InlineData("seite.html", "html")]
    [InlineData("ohne-endung", "pdf")]
    public async Task Store_RejectsTypesTheHostDoesNotAllow_OrContentThatDoesNotMatch(string name, string content)
    {
        var bytes = content switch
        {
            "pdf" => Pdf,
            "png" => Png,
            "nul" => "a\0b"u8.ToArray(),
            "svg" => "<svg onload=\"x\"/>"u8.ToArray(),
            _ => "<html><script>x</script></html>"u8.ToArray(),
        };

        Assert.NotNull((await StoreAsync(name, bytes)).Error);
        Assert.Empty(_dbContext.StoredFiles);
    }

    [Fact]
    public async Task Store_FieldAllowlist_NarrowsButCannotWidenTheHostAllowlist()
    {
        Assert.NotNull((await StoreAsync("bild.svg", "<svg/>"u8.ToArray(), new FileStoreRules(AllowedContentTypes: ["image/svg+xml"]))).Error);
        Assert.NotNull((await StoreAsync("doku.pdf", Pdf, new FileStoreRules(AllowedContentTypes: ["image/png"]))).Error);
        Assert.Null((await StoreAsync("bild.png", Png, new FileStoreRules(AllowedContentTypes: ["image/png"]))).Error);
    }

    [Theory]
    [InlineData("../../etc/passwd.txt", "passwd.txt")]
    [InlineData("..\\..\\windows\\win.txt", "win.txt")]
    [InlineData("/abs/path/notiz.txt", "notiz.txt")]
    [InlineData("we\u0001ird\nname.txt", "weirdname.txt")]
    [InlineData(".txt", "datei.txt")]
    public async Task Store_UnsafeClientNames_NeverReachThePath(string clientName, string expectedDisplayName)
    {
        var result = await StoreAsync(clientName, "hallo"u8.ToArray());

        var file = Assert.IsType<PluginFileReference>(result.File);
        Assert.Equal(expectedDisplayName, file.FileName);
        var stored = Assert.Single(Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories));
        Assert.Equal(Path.Combine(Path.GetFullPath(_root), file.Reference[..2], file.Reference), stored);
    }

    [Fact]
    public async Task Store_LongNames_AreShortenedAndKeepTheirExtension()
    {
        var file = (await StoreAsync(new string('x', 400) + ".pdf", Pdf)).File!;

        Assert.Equal(150, file.FileName.Length);
        Assert.EndsWith(".pdf", file.FileName);
    }

    [Fact]
    public async Task DisplayInfo_ReturnsOwnedFiles_AndDropsUnknownAndForeignReferences()
    {
        var own = (await StoreAsync("bild.png", Png)).File!;
        var foreign = (await StoreAsync("fremd.pdf", Pdf, module: "plugin.b")).File!;

        var info = await CreateSut().GetDisplayInfoAsync(
            "plugin.a", [own.Reference, foreign.Reference, "0123456789abcdef0123456789abcdef", own.Reference, " "]);

        var entry = Assert.Single(info);
        Assert.Equal(own, entry.Value);
        Assert.Empty(await CreateSut().GetDisplayInfoAsync("plugin.a", []));
    }

    [Fact]
    public async Task Delete_ByAnotherModule_IsRefused_AndChangesNothing()
    {
        var file = (await StoreAsync("bild.png", Png)).File!;

        Assert.False(await CreateSut().DeleteAsync("plugin.b", file.Reference, "mallory"));

        Assert.NotNull(await CreateSut().FindAsync(file.Reference));
        Assert.True(File.Exists(Path.Combine(_root, file.Reference[..2], file.Reference)));
        Assert.DoesNotContain(_audit.Records, r => r.Action == "file.deleted");
    }

    [Fact]
    public async Task Delete_ByTheOwner_RemovesBytesAndRow_AndAudits()
    {
        var file = (await StoreAsync("bild.png", Png)).File!;

        Assert.True(await CreateSut().DeleteAsync("plugin.a", file.Reference, actor: null));

        Assert.Null(await CreateSut().FindAsync(file.Reference));
        Assert.False(File.Exists(Path.Combine(_root, file.Reference[..2], file.Reference)));
        var audit = Assert.Single(_audit.Records, r => r.Action == "file.deleted");
        Assert.Equal(("system", file.Reference), (audit.Actor, audit.TargetId));
        Assert.False(await CreateSut().DeleteAsync("plugin.a", file.Reference, actor: null));
    }

    [Fact]
    public async Task SelectedPluginBackend_IsRecorded_AndServesReadsAndDeletes()
    {
        var blob = new MemoryBlobProvider();
        _providers.Select("plugin.s3", blob);

        var file = (await StoreAsync("doku.pdf", Pdf)).File!;
        var row = (await CreateSut().FindAsync(file.Reference))!;

        Assert.Equal("plugin.s3", row.Backend);
        Assert.False(Directory.Exists(_root));
        await using (var stream = await CreateSut().OpenReadAsync(row))
        {
            var copy = new MemoryStream();
            await stream!.CopyToAsync(copy);
            Assert.Equal(Pdf, copy.ToArray());
        }

        // The selection changing later does not move reads: the row says where the bytes are.
        _providers.Unselect();
        Assert.True(await CreateSut().DeleteAsync("plugin.a", file.Reference, "admin"));
        Assert.Empty(blob.Blobs);
    }

    [Fact]
    public async Task RecordedBackendUnavailable_FailsExplicitly_WithoutFallback()
    {
        var blob = new MemoryBlobProvider();
        _providers.Select("plugin.s3", blob);
        var file = (await StoreAsync("doku.pdf", Pdf)).File!;
        var row = (await CreateSut().FindAsync(file.Reference))!;
        _providers.Remove();

        await Assert.ThrowsAsync<FileStorageBackendUnavailableException>(() => CreateSut().OpenReadAsync(row));
        await Assert.ThrowsAsync<FileStorageBackendUnavailableException>(() => CreateSut().DeleteAsync("plugin.a", file.Reference, "admin"));

        Assert.NotNull(await CreateSut().FindAsync(file.Reference));
        Assert.False(Directory.Exists(_root));
    }

    [Fact]
    public async Task DeleteAll_RemovesOnlyTheModulesFiles_AndCountsAMissingBackend_StillRemovingItsRow()
    {
        var local = (await StoreAsync("bild.png", Png)).File!;
        var foreign = (await StoreAsync("fremd.png", Png, module: "plugin.b")).File!;
        _providers.Select("plugin.s3", new MemoryBlobProvider());
        var remote = (await StoreAsync("doku.pdf", Pdf, module: "PLUGIN.A")).File!;
        _providers.Remove();

        var result = await CreateSut().DeleteAllForModuleAsync("plugin.a");

        Assert.Equal(new FileBulkDeleteResult(Deleted: 2, Failed: 1), result);
        Assert.Null(await CreateSut().FindAsync(local.Reference));
        Assert.Null(await CreateSut().FindAsync(remote.Reference));
        Assert.False(File.Exists(Path.Combine(_root, local.Reference[..2], local.Reference)));
        Assert.NotNull(await CreateSut().FindAsync(foreign.Reference));
        Assert.True(File.Exists(Path.Combine(_root, foreign.Reference[..2], foreign.Reference)));
        Assert.DoesNotContain(_audit.Records, r => r.Action == "file.deleted");
    }

    [Fact]
    public void RootPath_DefaultsToAppDataFiles_UnderTheContentRoot()
    {
        var options = ResolveOptions(configuredRoot: null);

        Assert.Equal(Path.GetFullPath(Path.Combine(ContentRoot, "App_Data", "files")), options.Value.RootPath);
    }

    [Theory]
    [InlineData("wwwroot")]
    [InlineData("wwwroot/files")]
    [InlineData("WWWROOT/files")]
    public void RootPath_InsideWwwroot_IsRefused(string configuredRoot)
    {
        var options = ResolveOptions(configuredRoot);

        Assert.Throws<OptionsValidationException>(() => options.Value);
    }

    // ---------------------------------------------------------------
    // helpers
    // ---------------------------------------------------------------

    private static readonly string ContentRoot = Path.Combine(Path.GetTempPath(), "clubgear-content-root");

    private static IOptions<FileStorageOptions> ResolveOptions(string? configuredRoot)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["FileStorage:RootPath"] = configuredRoot })
            .Build());
        services.AddSingleton<IWebHostEnvironment>(new StubWebHostEnvironment());
        services.AddClubGearCoreServices();
        return services.BuildServiceProvider().GetRequiredService<IOptions<FileStorageOptions>>();
    }

    private sealed class StubWebHostEnvironment : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = Path.Combine(ContentRoot, "wwwroot");
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "ClubGear";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = ContentRoot;
        public string EnvironmentName { get; set; } = "Test";
    }

    private sealed class MemoryBlobProvider : IPluginBlobStorageProvider
    {
        public Dictionary<string, byte[]> Blobs { get; } = new();

        public async Task WriteAsync(string key, Stream content, CancellationToken cancellationToken = default)
        {
            var copy = new MemoryStream();
            await content.CopyToAsync(copy, cancellationToken);
            Blobs[key] = copy.ToArray();
        }

        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult<Stream?>(Blobs.TryGetValue(key, out var bytes) ? new MemoryStream(bytes) : null);

        public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
        {
            Blobs.Remove(key);
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// Both seams the service uses for plugin backends: the registry (selection and registrations)
    /// and the activator (renting the recorded backend).
    /// </summary>
    internal sealed class StubProviderRegistry : IPluginProviderRegistry, IPluginContributionActivator
    {
        private string? _moduleId;
        private IPluginBlobStorageProvider? _provider;
        private bool _selected;

        public void Select(string moduleId, IPluginBlobStorageProvider provider)
            => (_moduleId, _provider, _selected) = (moduleId, provider, true);

        public void Unselect() => _selected = false;

        public void Remove() => (_moduleId, _provider, _selected) = (null, null, false);

        public PluginContributionLease<TProvider> Resolve<TProvider>(string capabilityKey) where TProvider : class
            => _selected && _provider is TProvider provider
                ? PluginContributionLease<TProvider>.Rented(_moduleId!, "BlobProvider", provider)
                : PluginContributionLease<TProvider>.Empty(string.Empty, capabilityKey, "none selected");

        public IReadOnlyList<PluginProvider<TProvider>> ResolveAll<TProvider>(string capabilityKey) where TProvider : class
            => Array.Empty<PluginProvider<TProvider>>();

        public IReadOnlyList<PluginProviderRegistration> GetRegistrations(string capabilityKey)
            => _moduleId is null ? [] : [new PluginProviderRegistration(_moduleId, capabilityKey, "BlobProvider")];

        public PluginContributionLease<T> Rent<T>(string moduleId, string contributionType, ClaimsPrincipal? user = null)
            where T : class
            => moduleId == _moduleId && _provider is T provider
                ? PluginContributionLease<T>.Rented(moduleId, contributionType, provider)
                : PluginContributionLease<T>.Empty(moduleId, contributionType, "not active");
    }

    internal sealed class RecordingAudit : IAuditLogService
    {
        public List<AuditLogRecord> Records { get; } = new();

        public Task LogAsync(AuditLogRecord record, CancellationToken cancellationToken = default)
        {
            Records.Add(record);
            return Task.CompletedTask;
        }

        public Task LogChangeAsync(string action, object? before, object? after, string? actor = null, string? source = null,
            string? targetType = null, string? targetId = null, object? metadata = null, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}
