using ClubGear.Plugin.Contracts;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// Contract 1.19.0 (CORE-04). The notification additions are additive: a plugin built against
/// 1.17.0 keeps compiling and loading.
/// </summary>
public sealed class PluginNotificationContractTests
{
    [Fact]
    public void Manifest_PositionalConstructor_KeepsItsArity()
    {
        var constructor = Assert.Single(typeof(PluginManifest).GetConstructors(),
            ctor => ctor.GetParameters().All(parameter => parameter.ParameterType != typeof(PluginManifest)));

        Assert.Equal(9, constructor.GetParameters().Length);
    }

    [Fact]
    public void Manifest_NotificationKinds_AreEmpty_ByDefault()
    {
        var manifest = new PluginManifest("m", "M", new Version(1, 0, 0), "a", "l", "E", ">=1.13.0", [], []);

        Assert.Empty(manifest.NotificationKinds);
        Assert.True(typeof(PluginManifest).GetProperty(nameof(PluginManifest.NotificationKinds))!.SetMethod!
            .ReturnParameter.GetRequiredCustomModifiers()
            .Contains(typeof(System.Runtime.CompilerServices.IsExternalInit)));
    }

    [Fact]
    public void Version_IsAtLeast_1_19_0_And_TheFloor_StaysAt_1_13_0()
    {
        Assert.True(ContractVersion.Current >= new Version(1, 19, 0));
        Assert.Equal(new Version(1, 13, 0), ContractVersion.MinimumSupported);
    }

    [Fact]
    public void EmailChannel_Id_IsStable()
    {
        Assert.Equal("email", PluginNotificationChannels.Email);
    }

    [Fact]
    public async Task Notifications_DefaultInterfaceMember_AnswersNotSupported()
    {
        IPluginHostContext context = new ContextWrittenAgainst118();

        var result = await context.Notifications.NotifyMemberAsync(new PluginNotificationRequest(1, "k", "T", "x"));

        Assert.False(result.Success);
        Assert.Equal(PluginNotificationStatus.NotSupported, result.Status);
    }

    [Fact]
    public void Request_Defaults_To_Normal_Priority_And_No_Link()
    {
        var request = new PluginNotificationRequest(1, "k", "T", "x");

        Assert.Equal(PluginNotificationPriority.Normal, request.Priority);
        Assert.Null(request.Link);
        Assert.Equal(1, (int)PluginNotificationPriority.High);
    }

    [Fact]
    public void Status_Strings_AreStable()
    {
        Assert.Equal(
            ["sent", "partial", "not-supported", "plugin-inactive", "kind-not-declared", "invalid-request",
             "invalid-link", "member-unavailable", "rate-limited", "delivery-failed"],
            new[]
            {
                PluginNotificationStatus.Sent, PluginNotificationStatus.Partial, PluginNotificationStatus.NotSupported,
                PluginNotificationStatus.PluginInactive, PluginNotificationStatus.KindNotDeclared,
                PluginNotificationStatus.InvalidRequest, PluginNotificationStatus.InvalidLink,
                PluginNotificationStatus.MemberUnavailable, PluginNotificationStatus.RateLimited,
                PluginNotificationStatus.DeliveryFailed,
            });
    }

    /// <summary>A plugin test double written against 1.18.0: it does not implement Notifications.</summary>
    private sealed class ContextWrittenAgainst118 : IPluginHostContext
    {
        public IPluginMetadataFacade Metadata => throw new NotSupportedException();
        public IPluginMemberReader Members => throw new NotSupportedException();
        public IPluginMemberActionFacade MemberActions => throw new NotSupportedException();
        public IPluginDataStore Persistence => throw new NotSupportedException();
        public IPluginPermissionFacade Permissions => throw new NotSupportedException();
        public IPluginActorFacade Actor => throw new NotSupportedException();
        public IPluginFileFacade Files => throw new NotSupportedException();
    }
}
