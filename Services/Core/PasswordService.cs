using System.Diagnostics;
using System.Security.Claims;
using System.Text;
using ClubGear.Models;
using ClubGear.Services.Abstractions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace ClubGear.Services.Core;

public sealed class PasswordService : IPasswordService
{
    /// <summary>System config entry (section System): the address links in mails point to.</summary>
    internal const string PublicBaseUrlSection = "System";
    internal const string PublicBaseUrlName = "PublicBaseUrl";

    internal const string InvalidLinkMessage = "Der Link ist ungültig oder abgelaufen. Fordere bitte einen neuen an.";
    internal const string MismatchMessage = "Die beiden neuen Passwörter stimmen nicht überein.";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IBackgroundMailQueue _mailQueue;
    private readonly IMessageComposer _messageComposer;
    private readonly ISystemConfigService _systemConfigService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PasswordService> _logger;

    public PasswordService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IBackgroundMailQueue mailQueue,
        IMessageComposer messageComposer,
        ISystemConfigService systemConfigService,
        IConfiguration configuration,
        ILogger<PasswordService> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _mailQueue = mailQueue;
        _messageComposer = messageComposer;
        _systemConfigService = systemConfigService;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<bool> HasPasswordAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.GetUserAsync(principal);
        return user is not null && await _userManager.HasPasswordAsync(user);
    }

    public async Task<PasswordOutcome> ChangeAsync(ClaimsPrincipal principal, string? currentPassword, string newPassword, string confirmPassword, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.GetUserAsync(principal);
        if (user is null)
        {
            return PasswordOutcome.Fail("Du bist nicht angemeldet.");
        }

        if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
        {
            return PasswordOutcome.Fail(MismatchMessage);
        }

        IdentityResult result;
        if (await _userManager.HasPasswordAsync(user))
        {
            if (string.IsNullOrEmpty(currentPassword))
            {
                return PasswordOutcome.Fail("Bitte das aktuelle Passwort eingeben.");
            }

            result = await _userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        }
        else
        {
            result = await _userManager.AddPasswordAsync(user, newPassword);
        }

        if (!result.Succeeded)
        {
            return new PasswordOutcome(false, result.Errors.Select(e => e.Description).ToArray());
        }

        // The security stamp changed; refresh so this session stays signed in and other sessions end.
        await _signInManager.RefreshSignInAsync(user);
        return PasswordOutcome.Ok;
    }

    /// <summary>
    /// Every request takes at least this long. The work for an existing account (token, text) is only a
    /// few milliseconds more than for an unknown address and the send itself runs in the background, so
    /// this padding hides the rest and the response time says nothing about whether an account exists.
    /// </summary>
    internal TimeSpan MinimumRequestDuration { get; init; } = TimeSpan.FromMilliseconds(400);

    public async Task RequestResetAsync(string email, Func<string, string, string> resetPathFactory, CancellationToken cancellationToken = default)
    {
        var clock = Stopwatch.StartNew();
        try
        {
            await QueueResetAsync(email, resetPathFactory, cancellationToken);
        }
        finally
        {
            var remaining = MinimumRequestDuration - clock.Elapsed;
            if (remaining > TimeSpan.Zero)
            {
                await Task.Delay(remaining, cancellationToken);
            }
        }
    }

    private async Task QueueResetAsync(string email, Func<string, string, string> resetPathFactory, CancellationToken cancellationToken)
    {
        email = (email ?? string.Empty).Trim();
        if (email.Length == 0)
        {
            return;
        }

        var user = await _userManager.FindByEmailAsync(email);
        if (user is null || string.IsNullOrWhiteSpace(user.Email))
        {
            return;
        }

        var baseUrl = await PublicBaseUrlAsync(cancellationToken);
        if (baseUrl is null)
        {
            // No secret in the log: only that the feature cannot send.
            _logger.LogWarning("Passwort zurücksetzen angefordert, aber die öffentliche Adresse ist nicht konfiguriert (Administrative Funktionen → Konfiguration → Verein, oder die Umgebungsvariable PublicBaseUrl). Es wurde keine E-Mail gesendet.");
            return;
        }

        try
        {
            var token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await _userManager.GeneratePasswordResetTokenAsync(user)));
            var link = baseUrl + resetPathFactory(user.Email, token);
            var rendered = await _messageComposer.ComposeTemplateAsync(
                MailTemplateKeys.PasswordReset,
                new Dictionary<string, string>
                {
                    ["FullName"] = string.IsNullOrWhiteSpace(user.FullName) ? user.Email : user.FullName,
                    ["ResetUrl"] = link
                },
                cancellationToken);

            var queued = _mailQueue.TryEnqueue(new NotificationMessage(
                Recipient: user.Email,
                Subject: rendered.Subject,
                Body: rendered.Body,
                Channel: "email",
                CorrelationId: $"password-reset:{user.Id}")
            {
                // The link is a live secret: keep it out of the notification log.
                RedactBody = true
            });
            if (!queued)
            {
                _logger.LogWarning("Die Warteschlange für E-Mails ist voll; die E-Mail zum Zurücksetzen des Passworts wurde verworfen.");
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A failure only for existing accounts would reveal them, so it ends here and is logged.
            _logger.LogWarning(ex, "Die E-Mail zum Zurücksetzen des Passworts konnte nicht erstellt oder gesendet werden.");
        }
    }

    public async Task<PasswordOutcome> ResetAsync(string email, string encodedToken, string newPassword, string confirmPassword, CancellationToken cancellationToken = default)
    {
        if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
        {
            return PasswordOutcome.Fail(MismatchMessage);
        }

        string token;
        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encodedToken ?? string.Empty));
        }
        catch (FormatException)
        {
            return PasswordOutcome.Fail(InvalidLinkMessage);
        }

        var user = await _userManager.FindByEmailAsync((email ?? string.Empty).Trim());
        if (user is null)
        {
            return PasswordOutcome.Fail(InvalidLinkMessage);
        }

        var result = await _userManager.ResetPasswordAsync(user, token, newPassword);
        if (result.Succeeded)
        {
            return PasswordOutcome.Ok;
        }

        // An invalid token must read like an unknown address.
        return result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken))
            ? PasswordOutcome.Fail(InvalidLinkMessage)
            : new PasswordOutcome(false, result.Errors.Select(e => e.Description).ToArray());
    }

    /// <summary>
    /// The public address without a trailing slash, or null when missing or not a plain http(s) address.
    /// The setting in the administration wins; the <c>PublicBaseUrl</c> configuration value (for example
    /// the environment variable of the deployment) is the fallback, so an administrator who cannot sign in
    /// can still be sent a reset link.
    /// </summary>
    private async Task<string?> PublicBaseUrlAsync(CancellationToken cancellationToken)
    {
        var configured = (await _systemConfigService.GetValueAsync(PublicBaseUrlSection, PublicBaseUrlName, cancellationToken))?.Trim();
        if (string.IsNullOrEmpty(configured))
        {
            configured = _configuration[PublicBaseUrlName]?.Trim();
        }

        return Uri.TryCreate(configured, UriKind.Absolute, out var uri)
               && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
               && uri.UserInfo.Length == 0
               && uri.Query.Length == 0
               && uri.Fragment.Length == 0
            ? uri.GetLeftPart(UriPartial.Path).TrimEnd('/')
            : null;
    }
}
