using System.Runtime.Loader;
using System.Security.Claims;
using ClubGear.ArchitectureTests.Plugins;
using ClubGear.Models;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Core;
using ClubGear.Services.Plugins.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ClubGear.ArchitectureTests;

public sealed class PluginBackgroundJobRunnerTests
{
    // ---------------------------------------------------------------
    // helpers
    // ---------------------------------------------------------------

    private static RegisteredPluginRuntime MakeRuntime(
        string moduleId,
        IReadOnlyList<PluginBackgroundJobContribution> jobs)
        => new RegisteredPluginRuntime(
            moduleId,
            moduleId,
            new Version(1, 0, 0),
            $"test:{moduleId}",
            Array.Empty<PluginRouteContribution>(),
            Array.Empty<PluginServiceContribution>(),
            Array.Empty<PluginMemberProviderContribution>(),
            jobs,
            Array.Empty<PluginNavEntry>(),
            Array.Empty<PluginAuditSinkContribution>(),
            Array.Empty<PluginIdentityProviderContribution>(),
            Array.Empty<PluginSelfServiceProfileProviderContribution>());

    private static PluginBackgroundJobRunner BuildRunner(
        IPluginRuntimeRegistry registry,
        IHostApplicationLifetime? lifetime = null,
        IPluginContributionActivator? activator = null,
        RecordingPermissions? permissions = null,
        IFileStorageService? fileStorage = null)
    {
        var services = new ServiceCollection();
        // K-13. The runner builds each job's host context from the real adapter in its scope.
        var permissionFacade = permissions ?? new RecordingPermissions();
        if (fileStorage is not null)
        {
            services.AddSingleton(fileStorage);
        }

        services.AddScoped<IPluginRuntimeAdapter>(sp => new PluginRuntimeAdapter(
            permissionFacade,
            new NoOpAudit(),
            new NoOpNotifications(),
            // Members is never touched by these jobs, so no database is needed.
            new MemberFeatureService(null!, new NoOpAudit()),
            NullLogger<PluginRuntimeAdapter>.Instance,
            scopeFactory: sp.GetRequiredService<IServiceScopeFactory>()));
        var scopeFactory = services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
        lifetime ??= new StubHostApplicationLifetime();
        activator ??= registry is StubPluginRuntimeRegistry stub
            ? new StubPluginContributionActivator(stub.CreateProvider)
            : new StubPluginContributionActivator((_, _) => null);
        return new PluginBackgroundJobRunner(registry, activator, scopeFactory, lifetime);
    }

    // ---------------------------------------------------------------
    // test 1: GetJobStatuses returns empty list when no jobs started
    // ---------------------------------------------------------------

    [Fact]
    public void GetJobStatuses_ReturnsEmpty_WhenNoJobsStarted()
    {
        var registry = new StubPluginRuntimeRegistry(
            Array.Empty<RegisteredPluginRuntime>(),
            (moduleId, providerType) => null);
        var runner = BuildRunner(registry);

        var statuses = runner.GetJobStatuses("some.module");

        Assert.Empty(statuses);
    }

    // ---------------------------------------------------------------
    // test 2: StartJobsForModuleAsync does nothing when no background jobs registered
    // ---------------------------------------------------------------

    [Fact]
    public async Task StartJobsForModuleAsync_DoesNothing_WhenNoBackgroundJobsRegistered()
    {
        var runtime = MakeRuntime("plugin.a", Array.Empty<PluginBackgroundJobContribution>());
        var registry = new StubPluginRuntimeRegistry([runtime], (_, _) => null);
        var runner = BuildRunner(registry);

        await runner.StartJobsForModuleAsync("plugin.a");

        Assert.Empty(runner.GetJobStatuses("plugin.a"));
    }

    // ---------------------------------------------------------------
    // test 3: Idle → Running → Completed state transition (happy path)
    // ---------------------------------------------------------------

    [Fact]
    public async Task StartJobsForModuleAsync_TransitionsToCompleted_ForSuccessfulJob()
    {
        var jobTypeFullName = typeof(RuntimeLoadedBackgroundJobA).FullName!;
        var runtime = MakeRuntime("plugin.a", [new PluginBackgroundJobContribution("sync", jobTypeFullName)]);
        var completingJob = new CompletingBackgroundJob();

        var registry = new StubPluginRuntimeRegistry(
            [runtime],
            (moduleId, providerType) => string.Equals(providerType, jobTypeFullName, StringComparison.Ordinal)
                ? completingJob
                : null);

        var runner = BuildRunner(registry);

        await runner.StartJobsForModuleAsync("plugin.a");

        // Allow the fire-and-forget task to complete.
        await Task.Delay(200);

        var statuses = runner.GetJobStatuses("plugin.a");
        Assert.Single(statuses);
        var status = statuses[0];
        Assert.Equal("plugin.a", status.ModuleId);
        Assert.Equal("sync", status.JobKey);
        Assert.Equal(jobTypeFullName, status.JobType);
        Assert.Equal(PluginJobRunState.Completed, status.State);
        Assert.NotNull(status.LastRunUtc);
        Assert.Null(status.LastError);
    }

    // ---------------------------------------------------------------
    // test 4: Idle → Running → Faulted when job throws
    // ---------------------------------------------------------------

    [Fact]
    public async Task StartJobsForModuleAsync_TransitionsToFaulted_WhenJobThrows()
    {
        var jobTypeFullName = typeof(RuntimeLoadedBackgroundJobA).FullName!;
        var runtime = MakeRuntime("plugin.a", [new PluginBackgroundJobContribution("faulty", jobTypeFullName)]);
        var throwingJob = new ThrowingBackgroundJob("simulated-failure");

        var registry = new StubPluginRuntimeRegistry(
            [runtime],
            (moduleId, providerType) => throwingJob);

        var runner = BuildRunner(registry);

        await runner.StartJobsForModuleAsync("plugin.a");

        // Allow the fire-and-forget task to complete.
        await Task.Delay(200);

        var statuses = runner.GetJobStatuses("plugin.a");
        Assert.Single(statuses);
        var status = statuses[0];
        Assert.Equal(PluginJobRunState.Faulted, status.State);
        Assert.Equal("simulated-failure", status.LastError);
        Assert.NotNull(status.LastRunUtc);
    }

    // ---------------------------------------------------------------
    // test 5: GetJobStatuses returns correct snapshot for module
    // ---------------------------------------------------------------

    [Fact]
    public async Task GetJobStatuses_ReturnsCorrectSnapshotForModule()
    {
        var jobTypeFullName = typeof(RuntimeLoadedBackgroundJobA).FullName!;
        var runtimeA = MakeRuntime("plugin.a", [
            new PluginBackgroundJobContribution("job1", jobTypeFullName),
            new PluginBackgroundJobContribution("job2", jobTypeFullName)
        ]);
        var runtimeB = MakeRuntime("plugin.b", [
            new PluginBackgroundJobContribution("job1", jobTypeFullName)
        ]);

        var completingJob = new CompletingBackgroundJob();

        var registry = new StubPluginRuntimeRegistry(
            [runtimeA, runtimeB],
            (_, _) => completingJob);

        var runner = BuildRunner(registry);

        await runner.StartJobsForModuleAsync("plugin.a");
        await runner.StartJobsForModuleAsync("plugin.b");

        await Task.Delay(200);

        var statusesA = runner.GetJobStatuses("plugin.a");
        var statusesB = runner.GetJobStatuses("plugin.b");

        Assert.Equal(2, statusesA.Count);
        Assert.Single(statusesB);
        Assert.All(statusesA, s => Assert.Equal("plugin.a", s.ModuleId));
        Assert.All(statusesB, s => Assert.Equal("plugin.b", s.ModuleId));
    }

    // ---------------------------------------------------------------
    // test 6: StopJobsForModuleAsync cancels running jobs within timeout
    // ---------------------------------------------------------------

    [Fact]
    public async Task StopJobsForModuleAsync_CancelsRunningJobs_WithinTimeout()
    {
        var jobTypeFullName = typeof(RuntimeLoadedBackgroundJobA).FullName!;
        var runtime = MakeRuntime("plugin.a", [new PluginBackgroundJobContribution("long-job", jobTypeFullName)]);

        // A job that waits for cancellation and completes cleanly once cancelled.
        var cancellableJob = new CancellableBackgroundJob();

        var registry = new StubPluginRuntimeRegistry(
            [runtime],
            (_, _) => cancellableJob);

        var runner = BuildRunner(registry);

        await runner.StartJobsForModuleAsync("plugin.a");

        // Give the job time to start and begin waiting.
        await Task.Delay(50);

        // StopJobsForModuleAsync must complete well within the test timeout.
        var stopTask = runner.StopJobsForModuleAsync("plugin.a");
        var completed = await Task.WhenAny(stopTask, Task.Delay(6000)) == stopTask;

        Assert.True(completed, "StopJobsForModuleAsync did not complete within the expected time.");

        // After stopping, the module's jobs should be removed from state.
        var statuses = runner.GetJobStatuses("plugin.a");
        Assert.Empty(statuses);
    }

    // ---------------------------------------------------------------
    // test 7: StopJobsForModuleAsync removes jobs from both dictionaries
    // ---------------------------------------------------------------

    [Fact]
    public async Task StopJobsForModuleAsync_RemovesJobEntries_FromState()
    {
        var jobTypeFullName = typeof(RuntimeLoadedBackgroundJobA).FullName!;
        var runtime = MakeRuntime("plugin.a", [new PluginBackgroundJobContribution("sync", jobTypeFullName)]);
        var completingJob = new CompletingBackgroundJob();

        var registry = new StubPluginRuntimeRegistry(
            [runtime],
            (_, _) => completingJob);

        var runner = BuildRunner(registry);

        await runner.StartJobsForModuleAsync("plugin.a");
        await Task.Delay(200); // Let job finish.
        await runner.StopJobsForModuleAsync("plugin.a");

        Assert.Empty(runner.GetJobStatuses("plugin.a"));
    }

    // ---------------------------------------------------------------
    // K-13: the job receives the real host context, not one that throws
    // ---------------------------------------------------------------

    [Fact]
    public async Task Job_HostContext_Metadata_DoesNotThrow_AndDescribesTheModule()
    {
        var (status, job, _) = await RunCapturingJobAsync();

        Assert.Equal(PluginJobRunState.Completed, status.State);
        Assert.Null(status.LastError);
        Assert.Equal("plugin.a", job.Metadata?.ModuleId);
    }

    [Fact]
    public async Task Job_HostContext_Actor_IsNull()
    {
        var (status, job, _) = await RunCapturingJobAsync();

        Assert.Equal(PluginJobRunState.Completed, status.State);
        Assert.True(job.ActorResolved);
        Assert.Null(job.ActorMemberId);
    }

    [Fact]
    public async Task Job_HostContext_Permissions_AnswersForTheSystemPrincipal()
    {
        var (status, job, permissions) = await RunCapturingJobAsync();

        Assert.Equal(PluginJobRunState.Completed, status.State);
        Assert.True(job.HasPermission);
        Assert.Equal(CapturingBackgroundJob.PermissionKey, permissions.LastPermissionKey);
        Assert.Equal("system.plugin-job-runner", permissions.LastUser?.Identity?.Name);
    }

    // ---------------------------------------------------------------
    // CORE-02: a job deletes its plugin's files through the real context
    // ---------------------------------------------------------------

    [Fact]
    public async Task Job_HostContext_Files_DeletesThroughTheHost_BoundToTheJobsModule()
    {
        var jobTypeFullName = typeof(RuntimeLoadedBackgroundJobA).FullName!;
        var runtime = MakeRuntime("plugin.a", [new PluginBackgroundJobContribution("cleanup", jobTypeFullName)]);
        var job = new DeletingBackgroundJob();
        var fileStorage = new RecordingFileStorage();
        var registry = new StubPluginRuntimeRegistry([runtime], (_, _) => job);
        var runner = BuildRunner(registry, fileStorage: fileStorage);

        await runner.StartJobsForModuleAsync("plugin.a");
        await Task.Delay(200);

        var status = Assert.Single(runner.GetJobStatuses("plugin.a"));
        Assert.Equal(PluginJobRunState.Completed, status.State);
        Assert.True(job.Deleted);
        Assert.Equal(("plugin.a", DeletingBackgroundJob.Reference, "system.plugin-job-runner"), fileStorage.LastDelete);
    }

    private static async Task<(PluginJobStatus Status, CapturingBackgroundJob Job, RecordingPermissions Permissions)> RunCapturingJobAsync()
    {
        var jobTypeFullName = typeof(RuntimeLoadedBackgroundJobA).FullName!;
        var runtime = MakeRuntime("plugin.a", [new PluginBackgroundJobContribution("capture", jobTypeFullName)]);
        var job = new CapturingBackgroundJob();
        var permissions = new RecordingPermissions();
        var registry = new StubPluginRuntimeRegistry([runtime], (_, _) => job);
        var runner = BuildRunner(registry, permissions: permissions);

        await runner.StartJobsForModuleAsync("plugin.a");
        await Task.Delay(200);

        return (Assert.Single(runner.GetJobStatuses("plugin.a")), job, permissions);
    }

    // ---------------------------------------------------------------
    // stubs / fakes
    // ---------------------------------------------------------------

    private sealed class StubPluginRuntimeRegistry : IPluginRuntimeRegistry
    {
        private readonly IReadOnlyList<RegisteredPluginRuntime> _runtimes;
        private readonly Func<string, string, IPluginBackgroundJob?> _providerFactory;

        public StubPluginRuntimeRegistry(
            IReadOnlyList<RegisteredPluginRuntime> runtimes,
            Func<string, string, IPluginBackgroundJob?> providerFactory)
        {
            _runtimes = runtimes;
            _providerFactory = providerFactory;
        }

        public IReadOnlyList<RegisteredPluginRuntime> GetRegisteredPlugins() => _runtimes;

        public RegisteredPluginRuntime? GetByModuleId(string moduleId)
            => _runtimes.FirstOrDefault(r => string.Equals(r.ModuleId, moduleId, StringComparison.OrdinalIgnoreCase));

        public IPluginModule? GetModule(string moduleId)
            => GetByModuleId(moduleId) is null ? null : new TestModule(moduleId);

        public Type? ResolveContributionType(string moduleId, string contributionType) => null;

        /// <summary>CORE-18. Feeds <see cref="StubPluginContributionActivator"/>.</summary>
        public object? CreateProvider(string moduleId, string providerType)
            => _providerFactory(moduleId, providerType);

        public Task RegisterAsync(
            RegisteredPluginRuntime runtime,
            IPluginModule module,
            AssemblyLoadContext loadContext,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void AddOrReplaceRoute(string moduleId, PluginRouteContribution route) { }

        public Task<PluginUnloadOutcome> UnregisterAsync(string moduleId, CancellationToken cancellationToken = default)
            => Task.FromResult(new PluginUnloadOutcome(Removed: true, Drained: true, InFlightAtUnload: 0));
    }

    private sealed class TestModule(string moduleId) : IPluginModule
    {
        public PluginManifest Manifest { get; } = new(
            moduleId,
            moduleId,
            new Version(1, 0, 0),
            "Plugin Tests",
            "MIT",
            "Plugin.EntryPoint",
            ">=1.16.0",
            [CapturingBackgroundJob.PermissionKey],
            Array.Empty<string>());

        public void RegisterContributions(IPluginContributionSink sink)
        {
        }
    }

    private sealed class RecordingPermissions : IExtensionPermissionFacade
    {
        public ClaimsPrincipal? LastUser { get; private set; }
        public string? LastPermissionKey { get; private set; }

        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal user,
            string permissionKey,
            IReadOnlyCollection<string> declaredPermissions,
            CancellationToken cancellationToken = default)
        {
            LastUser = user;
            LastPermissionKey = permissionKey;
            return Task.FromResult(true);
        }
    }

    private sealed class NoOpAudit : IExtensionAuditFacade, IAuditLogService
    {
        public Task LogAsync(AuditLogRecord record, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task LogChangeAsync(
            string action,
            object? before,
            object? after,
            string? actor = null,
            string? source = null,
            string? targetType = null,
            string? targetId = null,
            object? metadata = null,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class NoOpNotifications : IExtensionNotificationFacade
    {
        public Task<NotificationResult> NotifyAsync(NotificationMessage message, CancellationToken cancellationToken = default)
            => Task.FromResult(new NotificationResult(true, "none", string.Empty));
    }

    /// <summary>A job that touches the host context the way a real plugin job would.</summary>
    private sealed class CapturingBackgroundJob : IPluginBackgroundJob
    {
        public const string PermissionKey = "plugin.a.jobs.run";

        public PluginHostMetadata? Metadata { get; private set; }
        public bool ActorResolved { get; private set; }
        public int? ActorMemberId { get; private set; }
        public bool HasPermission { get; private set; }

        public async Task ExecuteAsync(IPluginHostContext hostContext, CancellationToken cancellationToken)
        {
            Metadata = hostContext.Metadata.GetCurrent();
            ActorMemberId = await hostContext.Actor.GetMemberIdAsync(cancellationToken);
            ActorResolved = true;
            HasPermission = await hostContext.Permissions.HasPermissionAsync(PermissionKey, cancellationToken);
        }
    }

    private sealed class DeletingBackgroundJob : IPluginBackgroundJob
    {
        public const string Reference = "0123456789abcdef0123456789abcdef";

        public bool Deleted { get; private set; }

        public async Task ExecuteAsync(IPluginHostContext hostContext, CancellationToken cancellationToken)
            => Deleted = await hostContext.Files.DeleteAsync(Reference, cancellationToken);
    }

    private sealed class RecordingFileStorage : IFileStorageService
    {
        public (string ModuleId, string Reference, string? Actor)? LastDelete { get; private set; }

        public Task<bool> DeleteAsync(string ownerModuleId, string reference, string? actor, CancellationToken cancellationToken = default)
        {
            LastDelete = (ownerModuleId, reference, actor);
            return Task.FromResult(true);
        }

        public Task<FileStoreResult> StoreAsync(string ownerModuleId, string pageKey, string clientFileName, Stream content,
            FileStoreRules? rules = null, string? uploaderUserId = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<StoredFile?> FindAsync(string reference, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<FileBulkDeleteResult> DeleteAllForModuleAsync(string ownerModuleId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyDictionary<string, PluginFileReference>> GetDisplayInfoAsync(
            string ownerModuleId, IReadOnlyCollection<string> references, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<Stream?> OpenReadAsync(StoredFile file, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class StubHostApplicationLifetime : IHostApplicationLifetime
    {
        private readonly CancellationTokenSource _cts = new();

        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopping => _cts.Token;
        public CancellationToken ApplicationStopped => CancellationToken.None;

        public void StopApplication() => _cts.Cancel();
    }

    /// <summary>A job that completes immediately without error.</summary>
    private sealed class CompletingBackgroundJob : IPluginBackgroundJob
    {
        public Task ExecuteAsync(IPluginHostContext hostContext, CancellationToken cancellationToken)
            => Task.CompletedTask;
    }

    /// <summary>A job that throws a specific exception message.</summary>
    private sealed class ThrowingBackgroundJob : IPluginBackgroundJob
    {
        private readonly string _message;

        public ThrowingBackgroundJob(string message) => _message = message;

        public Task ExecuteAsync(IPluginHostContext hostContext, CancellationToken cancellationToken)
            => throw new InvalidOperationException(_message);
    }

    /// <summary>A job that delays indefinitely until cancellation is signalled.</summary>
    private sealed class CancellableBackgroundJob : IPluginBackgroundJob
    {
        public async Task ExecuteAsync(IPluginHostContext hostContext, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }
}
