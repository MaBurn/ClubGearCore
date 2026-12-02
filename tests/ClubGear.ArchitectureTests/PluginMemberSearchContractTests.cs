using System.Reflection;
using ClubGear.Controllers.Api;
using ClubGear.Models;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Plugins.Runtime;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>Contract 1.21.0 (CORE-56). Least-data member search and the Member field type.</summary>
public sealed class PluginMemberSearchContractTests
{
    [Fact]
    public void MemberOption_CarriesOnlyIdAndDisplayName()
    {
        // No member number, no contact data: adding a property here is a privacy decision, not a refactor.
        var properties = typeof(PluginMemberOption)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(p => p.Name)
            .Order(StringComparer.Ordinal);

        Assert.Equal(["DisplayName", "MemberId"], properties);
    }

    [Fact]
    public void MemberFieldType_IsAppended_WithoutRenumbering()
    {
        Assert.Equal(8, (int)PluginSchemaFieldType.File);
        Assert.Equal(9, (int)PluginSchemaFieldType.Member);
    }

    [Fact]
    public void SearchEndpoint_IsAntiForgeryProtected_RateLimited_AndNotCached()
    {
        var action = typeof(PluginPageApiController).GetMethod(nameof(PluginPageApiController.SearchMembers))!;

        var post = action.GetCustomAttribute<HttpPostAttribute>();
        Assert.Equal("/api/plugin/page-member-search", post?.Template);
        Assert.NotNull(action.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        Assert.Equal("plugin-member-search", action.GetCustomAttribute<EnableRateLimitingAttribute>()?.PolicyName);
        Assert.True(action.GetCustomAttribute<ResponseCacheAttribute>()?.NoStore);
        Assert.NotNull(typeof(PluginPageApiController).GetCustomAttribute<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>());
    }

    [Fact]
    public async Task DefaultMemberSearch_AnswersEmpty_ForContextWrittenAgainst120()
    {
        IPluginHostContext context = new ContextWrittenAgainst120();

        Assert.Empty(await context.MemberSearch.SearchAsync("Lovelace"));
        Assert.Empty(await context.MemberSearch.GetDisplayNamesAsync([1, 2]));
    }

    [Fact]
    public async Task HostMemberSearch_MapsIdAndDisplayName_FromThePickerQuery()
    {
        var members = new PickerMemberService();
        var host = new PluginHostContext(
            new PluginManifest("plugin.search", "Search", new Version(1, 0, 0), "Tests", "MIT", "Plugin.EntryPoint", ">=1.0.0", [], []),
            members,
            new NoDataStore());

        var options = await host.MemberSearch.SearchAsync("Lov", 5);
        var names = await host.MemberSearch.GetDisplayNamesAsync([4]);

        Assert.Equal([new PluginMemberOption(4, "Ada Lovelace")], options);
        Assert.Equal(("Lov", 5), members.LastSearch);
        Assert.Equal("Ada Lovelace", names[4]);
    }

    /// <summary>A plugin test double written against 1.20.0: it implements neither Roles nor MemberSearch.</summary>
    private sealed class ContextWrittenAgainst120 : IPluginHostContext
    {
        public IPluginMetadataFacade Metadata => throw new NotSupportedException();
        public IPluginMemberReader Members => throw new NotSupportedException();
        public IPluginMemberActionFacade MemberActions => throw new NotSupportedException();
        public IPluginDataStore Persistence => throw new NotSupportedException();
        public IPluginPermissionFacade Permissions => throw new NotSupportedException();
    }

    private sealed class PickerMemberService : IMemberFeatureService
    {
        public (string? Query, int Limit)? LastSearch { get; private set; }

        public Task<IReadOnlyList<MemberReferenceOption>> SearchForPickerAsync(string? query, int limit = 10, CancellationToken cancellationToken = default)
        {
            LastSearch = (query, limit);
            return Task.FromResult<IReadOnlyList<MemberReferenceOption>>([new MemberReferenceOption(4, "Ada Lovelace")]);
        }

        public Task<IReadOnlyDictionary<int, string>> GetDisplayNamesAsync(IEnumerable<int> ids, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<int, string>>(ids.ToDictionary(id => id, _ => "Ada Lovelace"));

        public Task<IReadOnlyList<Member>> GetListAsync(string? search = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Member>> GetInactiveAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Member?> GetByIdAsync(int id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task CreateAsync(Member member, string? actor, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<MemberMutationStatus> UpdateAsync(Member member, string? actor, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<MemberMutationStatus> VerifyAsync(int id, string? actor, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<MemberMutationStatus> DeleteAsync(int id, string? actor, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<int> BulkDeleteAsync(IReadOnlyCollection<int> ids, string? actor, bool hasManagePermission, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<MembersImportResult> ImportCsvAsync(Stream csvStream, string? actor, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class NoDataStore : IPluginDataStore
    {
        public string ModuleId => "plugin.search";
        public string TablePrefix => throw new NotSupportedException();
        public string GetTableName(string localName) => throw new NotSupportedException();

        public Task ExecuteAsync(string sql, IReadOnlyDictionary<string, string?>? parameters = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<PluginDataRow>> QueryAsync(string sql, IReadOnlyDictionary<string, string?>? parameters = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
