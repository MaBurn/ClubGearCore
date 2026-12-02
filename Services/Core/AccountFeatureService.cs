using ClubGear.Models;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace ClubGear.Services.Core;

public sealed class AccountFeatureService : IAccountFeatureService
{
    private const string MasterAdminClaimType = "clubgear.system-role";
    private const string MasterAdminClaimValue = "master-admin";

    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly INotificationService _notificationService;
    private readonly IMessageComposer _messageComposer;
    private readonly ILogger<AccountFeatureService> _logger;

    public AccountFeatureService(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        INotificationService notificationService,
        IMessageComposer messageComposer,
        ILogger<AccountFeatureService> logger)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _roleManager = roleManager;
        _notificationService = notificationService;
        _messageComposer = messageComposer;
        _logger = logger;
    }

    public async Task<AccountLoginOutcome> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return new AccountLoginOutcome(AccountLoginStatus.MissingCredentials);
        }

        // Phone keyboards and autofill often add a space; it never belongs to an address.
        var user = await _userManager.FindByEmailAsync(email.Trim());
        if (user is null)
        {
            // The page says the same for every refusal; only the log tells them apart. Never the address.
            _logger.LogWarning("Anmeldung abgelehnt: Zu dieser Adresse gibt es kein Konto.");
            return new AccountLoginOutcome(AccountLoginStatus.InvalidCredentials);
        }

        var result = await _signInManager.PasswordSignInAsync(user, password, true, lockoutOnFailure: false);
        if (!result.Succeeded)
        {
            _logger.LogWarning("Anmeldung abgelehnt für Konto {UserId}: {Reason}.", user.Id, DescribeRefusal(result, user));
            return new AccountLoginOutcome(AccountLoginStatus.InvalidCredentials);
        }

        await EnsureMasterAdminForFirstUserAsync(user, cancellationToken);
        await EnsureBootstrapAdminAsync(user);

        return new AccountLoginOutcome(AccountLoginStatus.Success);
    }

    private static string DescribeRefusal(Microsoft.AspNetCore.Identity.SignInResult result, ApplicationUser user)
    {
        if (result.IsLockedOut)
        {
            return "das Konto ist gesperrt";
        }

        if (result.RequiresTwoFactor)
        {
            return "für das Konto ist Zwei-Faktor aktiv";
        }

        if (result.IsNotAllowed)
        {
            return "die Anmeldung ist für das Konto nicht erlaubt";
        }

        return string.IsNullOrEmpty(user.PasswordHash)
            ? "das Konto hat kein lokales Passwort"
            : "falsches Passwort";
    }

    public async Task<AccountRegistrationOutcome> RegisterAsync(string fullName, string email, string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return new AccountRegistrationOutcome(false, new[] { "Bitte alle Felder ausfuellen." });
        }

        email = email.Trim();
        var isFirstUser = !await _userManager.Users.AsNoTracking().AnyAsync(cancellationToken);

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = fullName
        };

        var result = await _userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            return new AccountRegistrationOutcome(false, result.Errors.Select(e => e.Description).ToArray());
        }

        if (await _roleManager.RoleExistsAsync(RoleNames.MemberSelfService))
        {
            await _userManager.AddToRoleAsync(user, RoleNames.MemberSelfService);
        }

        if (isFirstUser)
        {
            if (await _roleManager.RoleExistsAsync(RoleNames.Admin))
            {
                await _userManager.AddToRoleAsync(user, RoleNames.Admin);
            }

            if (await _roleManager.RoleExistsAsync(RoleNames.MemberManager))
            {
                await _userManager.AddToRoleAsync(user, RoleNames.MemberManager);
            }

            await EnsureMasterAdminForFirstUserAsync(user, cancellationToken);
        }

        var rendered = await _messageComposer.ComposeTemplateAsync(
            MailTemplateKeys.Welcome,
            new Dictionary<string, string>
            {
                ["FullName"] = fullName,
                ["Email"] = email
            },
            cancellationToken);

        await _notificationService.NotifyAsync(new NotificationMessage(
            Recipient: email,
            Subject: rendered.Subject,
            Body: rendered.Body,
            Channel: "email",
            CorrelationId: $"register:{user.Id}"), cancellationToken);

        await _signInManager.SignInAsync(user, isPersistent: true);
        return new AccountRegistrationOutcome(true, Array.Empty<string>());
    }

    public Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        return _signInManager.SignOutAsync();
    }

    private async Task EnsureMasterAdminForFirstUserAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        var userCount = await _userManager.Users.AsNoTracking().CountAsync(cancellationToken);
        if (userCount != 1)
        {
            return;
        }

        var claims = await _userManager.GetClaimsAsync(user);
        var hasMasterAdminClaim = claims.Any(c =>
            string.Equals(c.Type, MasterAdminClaimType, StringComparison.OrdinalIgnoreCase)
            && string.Equals(c.Value, MasterAdminClaimValue, StringComparison.OrdinalIgnoreCase));

        if (!hasMasterAdminClaim)
        {
            await _userManager.AddClaimAsync(user, new Claim(MasterAdminClaimType, MasterAdminClaimValue));
        }

        if (await _roleManager.RoleExistsAsync(RoleNames.Admin) && !await _userManager.IsInRoleAsync(user, RoleNames.Admin))
        {
            await _userManager.AddToRoleAsync(user, RoleNames.Admin);
        }

        if (await _roleManager.RoleExistsAsync(RoleNames.MemberManager) && !await _userManager.IsInRoleAsync(user, RoleNames.MemberManager))
        {
            await _userManager.AddToRoleAsync(user, RoleNames.MemberManager);
        }
    }

    private async Task EnsureBootstrapAdminAsync(ApplicationUser user)
    {
        if (!await _roleManager.RoleExistsAsync(RoleNames.Admin))
        {
            await _roleManager.CreateAsync(new IdentityRole(RoleNames.Admin));
        }

        var adminUsers = await _userManager.GetUsersInRoleAsync(RoleNames.Admin);
        if (adminUsers.Count > 0)
        {
            return;
        }

        if (!await _userManager.IsInRoleAsync(user, RoleNames.Admin))
        {
            await _userManager.AddToRoleAsync(user, RoleNames.Admin);
        }

        if (await _roleManager.RoleExistsAsync(RoleNames.MemberManager) && !await _userManager.IsInRoleAsync(user, RoleNames.MemberManager))
        {
            await _userManager.AddToRoleAsync(user, RoleNames.MemberManager);
        }
    }
}
