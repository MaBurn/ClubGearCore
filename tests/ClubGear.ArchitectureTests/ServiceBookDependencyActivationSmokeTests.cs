using ClubGear.ArchitectureTests.Fixtures;
using ClubGear.Data;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Plugins;
using ClubGear.Services.Plugins.Catalog;
using ClubGear.Services.Plugins.Installation;
using ClubGear.Services.Plugins.Manifest;
using ClubGear.Services.Plugins.Persistence;
using ClubGear.Services.Plugins.Runtime;
using ClubGear.Services.Plugins.Security;
using ClubGear.Services.Plugins.Status;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// Slice 5 end-to-end smoke check: uploads the real packaged ServiceBook ZIP produced by
/// scripts/package-plugin.sh (with the "clubgear.plugin.carinfo@>=1.0.5" dependency declared
/// in plugin.json) through the real installer service, then attempts activation through the
/// real lifecycle service while CarInfo is not registered in the runtime. The activation must
/// be rejected with status "dependency-not-met".
/// </summary>
public sealed class ServiceBookDependencyActivationSmokeTests
{
    [Fact]
    public async Task InstallPackagedZip_ThenActivateWithoutCarInfo_ReturnsDependencyNotMet()
    {
        if (OpenCoreSnapshot.IsCurrent(GetProjectFilePath()))
        {
            return; // Public open-core snapshot: no plugins/ to inspect.
        }

        var (zipBytes, sha256Hex, signatureBase64, publicKeyPem) = ReadPackagedArtifacts();

        await using var fixture = await CreateFixtureAsync();

        // Note: the shared ContractCompatibilityService is replaced with an always-compatible
        // stub here. The packaged ServiceBook plugin.json declares "requiredCoreVersion": ">=1.0.0",
        // which is below ContractVersion.MinimumSupported — since CORE-18 that is 1.13.0, because
        // the parameterless construction contract was removed. Adopting the new contract is the
        // submodule's own work (see docs/backlog/plugins.md), so this test stubs the check out to
        // keep proving what it exists to prove: the dependency guard end-to-end. The break itself
        // is pinned by RealServiceBookPackage_IsRefused_ForMissingCanonicalConstructor below.
        var installer = new PluginInstallerService(
            Array.Empty<IPluginCatalogProvider>(),
            new NotConfiguredDownloader(),
            new PluginIntegrityVerifier(),
            new AlwaysCompatibleContractCompatibilityService(),
            new PluginManifestParser(),
            fixture.PackageStore,
            fixture.Store,
            NullLogger<PluginInstallerService>.Instance);

        var installResult = await installer.InstallOrUpgradeFromZipAsync(
            "ServiceBook-1.0.3.zip",
            zipBytes,
            sha256Hex,
            signatureBase64,
            publicKeyPem);

        Assert.True(installResult.Success, $"Expected install success but got [{installResult.Status}] {installResult.Message}");
        Assert.NotNull(installResult.Plugin);
        Assert.Equal(new Version(1, 0, 3), installResult.Plugin!.PluginVersion);

        var storedRecord = fixture.Store.GetByKey("clubgear.plugin.servicebook");
        Assert.NotNull(storedRecord);
        Assert.Contains("clubgear.plugin.carinfo", storedRecord!.DependenciesJson, StringComparison.Ordinal);
        Assert.Contains("1.0.5", storedRecord.DependenciesJson, StringComparison.Ordinal);

        // CarInfo is intentionally never registered in the runtime registry, simulating
        // an environment where CarInfo is not active.
        var lifecycleService = new PluginLifecycleService(
            fixture.Store,
            fixture.Registry,
            new PluginEndpointRegistrar(new NotSupportedRuntimeAdapter(), fixture.Registry),
            new PluginLoader(fixture.PackageStore, NullLogger<PluginLoader>.Instance, new AlwaysCompatibleContractCompatibilityService()),
            new PluginMigrationRunner(fixture.DbContext, new PluginSchemaNamePolicy(), NullLogger<PluginMigrationRunner>.Instance),
            new NoOpJobRunner(),
            NullLogger<PluginLifecycleService>.Instance);

        var activationResult = await lifecycleService.ActivateAsync("clubgear.plugin.servicebook");

        Assert.False(activationResult.Success);
        Assert.Equal("dependency-not-met", activationResult.Status);
        Assert.Contains("clubgear.plugin.carinfo", activationResult.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// CORE-18. The pinning test for the deliberate break. With the contract floor stubbed out,
    /// the real ServiceBook package gets as far as the constructor-shape gate — and is refused
    /// there, because its provider types still use the parameterless construction contract that
    /// 1.13.0 removed. When the submodule adopts <c>T(IPluginHostContext)</c> and re-packages,
    /// this test is the one that has to change.
    /// </summary>
    [Fact]
    public async Task RealServiceBookPackage_IsRefused_ForMissingCanonicalConstructor()
    {
        if (OpenCoreSnapshot.IsCurrent(GetProjectFilePath()))
        {
            return; // Public open-core snapshot: no plugins/ to inspect.
        }

        var (zipBytes, sha256Hex, signatureBase64, publicKeyPem) = ReadPackagedArtifacts();

        await using var fixture = await CreateFixtureAsync();

        var installer = new PluginInstallerService(
            Array.Empty<IPluginCatalogProvider>(),
            new NotConfiguredDownloader(),
            new PluginIntegrityVerifier(),
            new AlwaysCompatibleContractCompatibilityService(),
            new PluginManifestParser(),
            fixture.PackageStore,
            fixture.Store,
            NullLogger<PluginInstallerService>.Instance);

        var installResult = await installer.InstallOrUpgradeFromZipAsync(
            "ServiceBook-1.0.3.zip",
            zipBytes,
            sha256Hex,
            signatureBase64,
            publicKeyPem);

        Assert.True(installResult.Success, $"Expected install success but got [{installResult.Status}] {installResult.Message}");

        var storedRecord = fixture.Store.GetByKey("clubgear.plugin.servicebook");
        Assert.NotNull(storedRecord);

        // The loader is given the same always-compatible stub, so the load reaches the
        // constructor-shape gate instead of stopping at the version gate.
        var loader = new PluginLoader(
            fixture.PackageStore,
            NullLogger<PluginLoader>.Instance,
            new AlwaysCompatibleContractCompatibilityService());

        var loadResult = await loader.LoadAsync(storedRecord!);

        Assert.False(loadResult.Success);
        Assert.Contains("clubgear.plugin.servicebook", loadResult.Error!, StringComparison.Ordinal);
        Assert.Contains("IPluginHostContext", loadResult.Error!, StringComparison.Ordinal);
    }

    private static (byte[] ZipBytes, string Sha256Hex, string SignatureBase64, string PublicKeyPem) ReadPackagedArtifacts()
    {
        var distDir = GetProjectFilePath("plugins", "ServiceBook", "dist");
        var zipPath = Path.Combine(distDir, "ServiceBook-1.0.3.zip");
        var shaPath = Path.Combine(distDir, "ServiceBook-1.0.3.sha256");
        var signatureBase64Path = Path.Combine(distDir, "ServiceBook-1.0.3.signature.b64");
        // ServiceBook rotated its signing key with 1.1.0, so dist/signer-public.pem no longer verifies
        // 1.0.3. The fixture is the public key that signed 1.0.0 to 1.0.4 (plugin commit 8db11f9).
        var publicKeyPath = GetProjectFilePath("tests", "ClubGear.ArchitectureTests", "Fixtures", "servicebook-1.0.x-signer-public.pem");

        Assert.True(File.Exists(zipPath), $"Packaged ZIP not found at {zipPath}. Run scripts/package-plugin.sh for ServiceBook first.");
        Assert.True(File.Exists(shaPath), $"SHA-256 file not found at {shaPath}.");
        Assert.True(File.Exists(signatureBase64Path), $"Signature file not found at {signatureBase64Path}.");
        Assert.True(File.Exists(publicKeyPath), $"Public key file not found at {publicKeyPath}.");

        var zipBytes = File.ReadAllBytes(zipPath);
        var sha256Hex = File.ReadAllText(shaPath).Trim();
        var signatureBase64 = File.ReadAllText(signatureBase64Path).Trim();
        var publicKeyPem = File.ReadAllText(publicKeyPath);

        return (zipBytes, sha256Hex, signatureBase64, publicKeyPem);
    }

    private static string GetProjectFilePath(params string[] segments)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var projectPath = Path.Combine(current.FullName, "ClubGear.csproj");
            if (File.Exists(projectPath))
            {
                return Path.Combine(new[] { current.FullName }.Concat(segments).ToArray());
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Projektwurzel wurde nicht gefunden.");
    }

    private static async Task<Fixture> CreateFixtureAsync()
    {
        var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;

        var dbContext = new ApplicationDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();

        var store = new DbPluginStatusStore(dbContext);
        var registry = new PluginRegistry();
        var packageRootPath = Path.Combine(Path.GetTempPath(), "clubgear-servicebook-smoke", Guid.NewGuid().ToString("N"));
        var packageStore = new FileSystemPluginPackageStore(packageRootPath);

        return new Fixture(connection, dbContext, store, registry, packageStore, packageRootPath);
    }

    private sealed class NotConfiguredDownloader : IPluginPackageDownloader
    {
        public Task<byte[]> DownloadAsync(string location, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("This smoke test only installs via ZIP upload.");
    }

    private sealed class AlwaysCompatibleContractCompatibilityService : IContractCompatibilityService
    {
        public ContractCompatibilityResult Validate(Version pluginContractVersion)
            => new(true);
    }

    private sealed class NotSupportedRuntimeAdapter : IPluginRuntimeAdapter
    {
        public IPluginRuntimeBridge CreateBridge(IPluginModule pluginModule, System.Security.Claims.ClaimsPrincipal user)
            => throw new NotSupportedException();

        public Task<TResult> InvokeAsync<TResult>(IPluginModule pluginModule, System.Security.Claims.ClaimsPrincipal user, Func<IPluginRuntimeBridge, CancellationToken, Task<TResult>> capability, string? requiredPermissionKey = null, Delegate? isolatedDelegate = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task RunAsync(IPluginModule pluginModule, System.Security.Claims.ClaimsPrincipal user, Func<IPluginRuntimeBridge, CancellationToken, Task> capability, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public void EnsureIsolated(Delegate pluginDelegate) { }
    }

    private sealed class NoOpJobRunner : IPluginBackgroundJobRunner
    {
        public Task StartJobsForModuleAsync(string moduleId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task StopJobsForModuleAsync(string moduleId) => Task.CompletedTask;

        public IReadOnlyList<PluginJobStatus> GetJobStatuses(string moduleId) => Array.Empty<PluginJobStatus>();
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly string _packageRootPath;

        public Fixture(
            SqliteConnection connection,
            ApplicationDbContext dbContext,
            DbPluginStatusStore store,
            PluginRegistry registry,
            FileSystemPluginPackageStore packageStore,
            string packageRootPath)
        {
            Connection = connection;
            DbContext = dbContext;
            Store = store;
            Registry = registry;
            PackageStore = packageStore;
            _packageRootPath = packageRootPath;
        }

        public SqliteConnection Connection { get; }
        public ApplicationDbContext DbContext { get; }
        public DbPluginStatusStore Store { get; }
        public PluginRegistry Registry { get; }
        public FileSystemPluginPackageStore PackageStore { get; }

        public async ValueTask DisposeAsync()
        {
            await DbContext.DisposeAsync();
            await Connection.DisposeAsync();

            if (Directory.Exists(_packageRootPath))
            {
                Directory.Delete(_packageRootPath, recursive: true);
            }
        }
    }
}
