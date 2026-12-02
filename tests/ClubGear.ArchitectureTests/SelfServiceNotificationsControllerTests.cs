using System.Reflection;
using System.Security.Claims;
using ClubGear.Controllers;
using ClubGear.Models;
using ClubGear.Plugin.Contracts;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// CORE-04 (K-02), slice 4: the self-service preferences page always works on the signed-in
/// member, never on an id from the form.
/// </summary>
public sealed class SelfServiceNotificationsControllerTests
{
    private static readonly Member Anna = new() { Id = 42, MemberNumber = "M-42", FirstName = "Anna", LastName = "Beispiel" };

    [Fact]
    public async Task Get_Shows_The_Preferences_Of_The_Signed_In_Member()
    {
        var preferences = new RecordingPreferences();
        using var sut = CreateController(new SelfServiceDashboardOutcome(false, Anna, true), preferences);

        var view = Assert.IsType<ViewResult>(await sut.Notifications());

        Assert.Same(preferences.View, view.Model);
        Assert.Equal(42, preferences.ReadFor);
    }

    [Fact]
    public async Task Post_Saves_For_The_Signed_In_Member_And_Redirects_With_Success()
    {
        var preferences = new RecordingPreferences();
        using var sut = CreateController(new SelfServiceDashboardOutcome(false, Anna, true), preferences);
        List<MemberNotificationChoice> choices = [new() { ModuleId = "acme.rental", Kind = "rental.status-changed", Channel = "email", Enabled = true }];

        var redirect = Assert.IsType<RedirectToActionResult>(await sut.Notifications(choices));

        Assert.Equal(nameof(SelfServiceController.Notifications), redirect.ActionName);
        Assert.Equal(42, preferences.SavedFor);
        Assert.Same(choices, preferences.Saved);
        Assert.Equal("Benachrichtigungseinstellungen gespeichert.", sut.TempData["Success"]);
    }

    [Fact]
    public async Task Without_A_Linked_Member_Nothing_Is_Read_Or_Saved()
    {
        var preferences = new RecordingPreferences();
        using var sut = CreateController(new SelfServiceDashboardOutcome(false, null, false), preferences);

        Assert.Equal(nameof(SelfServiceController.Index), Assert.IsType<RedirectToActionResult>(await sut.Notifications()).ActionName);
        Assert.Equal(nameof(SelfServiceController.Index), Assert.IsType<RedirectToActionResult>(await sut.Notifications([])).ActionName);
        Assert.Null(preferences.ReadFor);
        Assert.Null(preferences.SavedFor);
    }

    [Fact]
    public async Task An_Unauthenticated_Request_Is_Challenged()
    {
        var preferences = new RecordingPreferences();
        using var sut = CreateController(new SelfServiceDashboardOutcome(true, null, false), preferences);

        Assert.IsType<ChallengeResult>(await sut.Notifications());
        Assert.IsType<ChallengeResult>(await sut.Notifications([]));
        Assert.Null(preferences.SavedFor);
    }

    [Fact]
    public void Post_Requires_Antiforgery_And_The_Class_Requires_Self_Service_Access()
    {
        var post = typeof(SelfServiceController).GetMethods()
            .Single(m => m.Name == nameof(SelfServiceController.Notifications) && m.GetCustomAttribute<HttpPostAttribute>() is not null);
        Assert.NotNull(post.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        Assert.DoesNotContain(post.GetParameters(), p => p.ParameterType == typeof(int));

        var access = typeof(SelfServiceController).GetCustomAttributes<PermissionAuthorizeAttribute>();
        Assert.Contains(access, a => a.Arguments?.Contains(PermissionKeys.SelfServiceAccess) == true);
    }

    private static SelfServiceController CreateController(SelfServiceDashboardOutcome dashboard, IMemberNotificationPreferenceService preferences)
    {
        var httpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) };
        return new SelfServiceController(new DashboardOnly(dashboard), null!, null!, preferences)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, new NullTempDataProvider()),
        };
    }

    private sealed class RecordingPreferences : IMemberNotificationPreferenceService
    {
        public MemberNotificationPreferencesView View { get; } = new([new("email", "E-Mail")], []);

        public int? ReadFor { get; private set; }

        public int? SavedFor { get; private set; }

        public IReadOnlyList<MemberNotificationChoice>? Saved { get; private set; }

        public Task<MemberNotificationPreferencesView> GetAsync(int memberId, CancellationToken cancellationToken = default)
        {
            ReadFor = memberId;
            return Task.FromResult(View);
        }

        public Task SaveAsync(int memberId, IReadOnlyList<MemberNotificationChoice> choices, CancellationToken cancellationToken = default)
        {
            SavedFor = memberId;
            Saved = choices;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<string>> ResolveExtraChannelsAsync(int memberId, string moduleId, PluginNotificationKind kind, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class NullTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

        public void SaveTempData(HttpContext context, IDictionary<string, object> values)
        {
        }
    }

    private sealed class DashboardOnly(SelfServiceDashboardOutcome dashboard) : ISelfServiceFeatureService
    {
        public Task<SelfServiceDashboardOutcome> GetDashboardAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default)
            => Task.FromResult(dashboard);

        public Task<SelfServiceProfileOutcome> GetProfileAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<SelfServiceProfileUpdateOutcome> UpdateProfileAsync(ClaimsPrincipal principal, SelfServiceProfileViewModel model, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<SelfServiceProfileImageOutcome> UploadProfileImageAsync(ClaimsPrincipal principal, string fileName, string contentType, Stream content, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<SelfServiceProfileImageOutcome> DeleteProfileImageAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
