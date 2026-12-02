using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ClubGear.Models;
using ClubGear.Services.Abstractions;

namespace ClubGear.Controllers;

[AllowAnonymous]
public class HomeController : Controller
{
    // Maintained by an administrator in Admin → Funktionen → Rechtliches.
    internal const string LegalSection = "Legal";

    private readonly ISystemConfigService _systemConfigService;

    public HomeController(ISystemConfigService systemConfigService)
    {
        _systemConfigService = systemConfigService;
    }

    public IActionResult Index()
    {
        return View();
    }

    public Task<IActionResult> Privacy(CancellationToken cancellationToken = default)
        => LegalPage("Datenschutz", "Privacy", cancellationToken);

    public Task<IActionResult> Imprint(CancellationToken cancellationToken = default)
        => LegalPage("Impressum", "Imprint", cancellationToken);

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    private async Task<IActionResult> LegalPage(string title, string configName, CancellationToken cancellationToken)
    {
        var text = await _systemConfigService.GetValueAsync(LegalSection, configName, cancellationToken);
        return View("Legal", new LegalPageViewModel(title, text ?? string.Empty));
    }
}
