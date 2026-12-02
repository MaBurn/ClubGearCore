using System.Reflection;
using ClubGear.Controllers;
using ClubGear.Controllers.Admin;
using ClubGear.Controllers.Api;
using ClubGear.Models;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace ClubGear.ArchitectureTests;

public sealed class ControllerThinnessTests
{
    [Theory]
    [MemberData(nameof(ExpectedControllerDependencies))]
    public void FeatureControllers_DependenOnlyOnFeatureServices(Type controllerType, Type[] expectedDependencies)
    {
        var ctor = controllerType
            .GetConstructors(BindingFlags.Public | BindingFlags.Instance)
            .OrderByDescending(candidate => candidate.GetParameters().Length)
            .First();
        var parameterTypes = ctor.GetParameters().Select(parameter => parameter.ParameterType).ToArray();

        Assert.Equal(expectedDependencies, parameterTypes);
    }

    [Theory]
    [MemberData(nameof(FeatureControllerTypes))]
    public void FeatureControllers_DoNotDependOnDataLayer(Type controllerType)
    {
        var fieldTypes = controllerType
            .GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .Select(f => f.FieldType)
            .ToArray();

        Assert.DoesNotContain(fieldTypes, t => t.Namespace is not null && t.Namespace.StartsWith("ClubGear.Data", StringComparison.Ordinal));
    }

    [Fact]
    public void MembersController_DoesNotDependOnAuthorizationServices()
    {
        var ctor = typeof(MembersController)
            .GetConstructors(BindingFlags.Public | BindingFlags.Instance)
            .OrderByDescending(candidate => candidate.GetParameters().Length)
            .First();
        var dependencyTypes = ctor.GetParameters().Select(parameter => parameter.ParameterType).ToArray();

        Assert.DoesNotContain(dependencyTypes, type => type == typeof(IPermissionService));
        Assert.DoesNotContain(dependencyTypes, type => type.Namespace is not null && type.Namespace.StartsWith("Microsoft.AspNetCore.Identity", StringComparison.Ordinal));
    }

    public static IEnumerable<object[]> FeatureControllerTypes()
    {
        yield return new object[] { typeof(MembersController) };
        yield return new object[] { typeof(AccountController) };
        yield return new object[] { typeof(PluginAdminController) };
        yield return new object[] { typeof(SelfServiceController) };
        yield return new object[] { typeof(MemberApiController) };
        yield return new object[] { typeof(AccountApiController) };
        yield return new object[] { typeof(SelfServiceApiController) };
        yield return new object[] { typeof(PluginsController) };
        yield return new object[] { typeof(PluginProviderSelectionController) };
        yield return new object[] { typeof(PluginPageApiController) };
        yield return new object[] { typeof(PluginFileController) };
        yield return new object[] { typeof(PluginPageController) };
        yield return new object[] { typeof(NavigationAdminController) };
        yield return new object[] { typeof(MailTemplatesAdminController) };
        yield return new object[] { typeof(PasswordController) };
    }

    public static IEnumerable<object[]> ExpectedControllerDependencies()
    {
        yield return new object[] { typeof(MembersController), new[] { typeof(IMemberFeatureService), typeof(IMemberPluginSlotService), typeof(IMembershipTypeService) } };
        yield return new object[] { typeof(AccountController), new[] { typeof(IAccountFeatureService), typeof(IExternalLoginService) } };
        yield return new object[] { typeof(PluginAdminController), new[] { typeof(IPluginInstallerService), typeof(IPluginLifecycleService), typeof(IPluginAdminQueryService), typeof(IPluginUninstallService) } };
        yield return new object[] { typeof(SelfServiceController), new[] { typeof(ISelfServiceFeatureService), typeof(IMemberPluginSlotService), typeof(ISelfServiceSectionService), typeof(IMemberNotificationPreferenceService) } };
        yield return new object[] { typeof(MemberApiController), new[] { typeof(IMemberFeatureService), typeof(IMemberPluginSlotService) } };
        yield return new object[] { typeof(AccountApiController), new[] { typeof(IAccountFeatureService) } };
        yield return new object[] { typeof(SelfServiceApiController), new[] { typeof(ISelfServiceFeatureService), typeof(IMemberPluginSlotService), typeof(ISelfServiceSectionService) } };
        yield return new object[] { typeof(PluginsController), new[] { typeof(IPluginInstallerService), typeof(IPluginLifecycleService), typeof(IPluginAdminQueryService) } };
        yield return new object[] { typeof(PluginProviderSelectionController), new[] { typeof(IPluginProviderSelectionService) } };
        yield return new object[] { typeof(PluginPageApiController), new[] { typeof(IPluginPageService), typeof(IPluginPageColumnPreferenceService), typeof(UserManager<ApplicationUser>) } };
        yield return new object[] { typeof(PluginFileController), new[] { typeof(IPluginPageService) } };
        yield return new object[] { typeof(PluginPageController), new[] { typeof(IPluginPageService), typeof(IPluginPageColumnPreferenceService), typeof(UserManager<ApplicationUser>), typeof(IFileStorageService) } };
        yield return new object[] { typeof(NavigationAdminController), new[] { typeof(INavigationLayoutService) } };
        yield return new object[] { typeof(MailTemplatesAdminController), new[] { typeof(IMailTemplateService) } };
        yield return new object[] { typeof(PasswordController), new[] { typeof(IPasswordService) } };
    }
}
