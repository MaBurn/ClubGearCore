using ClubGear.Models;
using ClubGear.Services.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ClubGear.Controllers;

/// <summary>
/// A member sets or changes their own password: "Passwort vergessen" for signed-out visitors and
/// "Passwort ändern" for signed-in ones. All logic lives in <see cref="IPasswordService"/>.
/// </summary>
[Authorize]
public sealed class PasswordController : Controller
{
    /// <summary>Limits the three password forms: per signed-in user, else per client address.</summary>
    public const string RateLimitPolicy = "password";

    private readonly IPasswordService _passwordService;

    public PasswordController(IPasswordService passwordService)
    {
        _passwordService = passwordService;
    }

    [AllowAnonymous]
    [HttpGet("Account/ForgotPassword")]
    public IActionResult ForgotPassword() => View();

    [AllowAnonymous]
    [HttpPost("Account/ForgotPassword")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<IActionResult> ForgotPassword(string? email, CancellationToken cancellationToken = default)
    {
        // Same answer whether or not the address belongs to an account.
        await _passwordService.RequestResetAsync(
            email ?? string.Empty,
            (address, token) => Url.Action(nameof(ResetPassword), "Password", new { email = address, token })!,
            cancellationToken);
        return View("ForgotPasswordSent");
    }

    [AllowAnonymous]
    [HttpGet("Account/ResetPassword")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult ResetPassword(string? email, string? token)
    {
        // The address bar holds a live token: keep it out of Referer headers.
        Response.Headers["Referrer-Policy"] = "no-referrer";
        return View(new ResetPasswordViewModel(email ?? string.Empty, token ?? string.Empty));
    }

    [AllowAnonymous]
    [HttpPost("Account/ResetPassword")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<IActionResult> ResetPassword(string? email, string? token, string? password, string? confirmPassword, CancellationToken cancellationToken = default)
    {
        var outcome = await _passwordService.ResetAsync(email ?? string.Empty, token ?? string.Empty, password ?? string.Empty, confirmPassword ?? string.Empty, cancellationToken);
        if (outcome.Succeeded)
        {
            TempData["PasswordNotice"] = "Dein Passwort wurde geändert. Du kannst dich jetzt anmelden.";
            return RedirectToAction("Login", "Account");
        }

        Response.Headers["Referrer-Policy"] = "no-referrer";
        foreach (var error in outcome.Errors)
        {
            ModelState.AddModelError(string.Empty, error);
        }

        return View(new ResetPasswordViewModel(email ?? string.Empty, token ?? string.Empty));
    }

    [HttpGet("Account/ChangePassword")]
    public async Task<IActionResult> ChangePassword(CancellationToken cancellationToken = default)
        => View(new ChangePasswordViewModel(await _passwordService.HasPasswordAsync(User, cancellationToken)));

    [HttpPost("Account/ChangePassword")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<IActionResult> ChangePassword(string? currentPassword, string? password, string? confirmPassword, CancellationToken cancellationToken = default)
    {
        var outcome = await _passwordService.ChangeAsync(User, currentPassword, password ?? string.Empty, confirmPassword ?? string.Empty, cancellationToken);
        if (outcome.Succeeded)
        {
            TempData["PasswordNotice"] = "Dein Passwort wurde geändert.";
            return RedirectToAction(nameof(ChangePassword));
        }

        foreach (var error in outcome.Errors)
        {
            ModelState.AddModelError(string.Empty, error);
        }

        return View(new ChangePasswordViewModel(await _passwordService.HasPasswordAsync(User, cancellationToken)));
    }
}
