using ClubGear.Models.Feedback;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubGear.Controllers.Admin;

[Route("Admin/Navigation")]
[Authorize]
[PermissionAuthorize(PermissionKeys.AdminAccess)]
public sealed class NavigationAdminController : Controller
{
    private readonly INavigationLayoutService _navigationLayoutService;

    public NavigationAdminController(INavigationLayoutService navigationLayoutService)
    {
        _navigationLayoutService = navigationLayoutService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken = default)
    {
        ViewData["Position"] = await _navigationLayoutService.GetPositionAsync(cancellationToken);
        ViewData["Feedback"] = ActionFeedbackViewModel.FromTempData(TempData);
        return View(await _navigationLayoutService.GetAdminTreeAsync(cancellationToken));
    }

    [HttpPost("Position")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Position(NavigationPosition position, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(position))
        {
            return BadRequest();
        }

        await _navigationLayoutService.SetPositionAsync(position, cancellationToken);
        return Done("Position der Navigation gespeichert.");
    }

    [HttpPost("AddGroup")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddGroup(string? label, string? icon, CancellationToken cancellationToken = default)
        => await _navigationLayoutService.AddGroupAsync(label ?? string.Empty, icon, cancellationToken)
            ? Done("Gruppe angelegt.")
            : Failed("Die Gruppe braucht einen Namen.");

    [HttpPost("UpdateGroup")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateGroup(string key, string? label, string? icon, CancellationToken cancellationToken = default)
        => await _navigationLayoutService.UpdateGroupAsync(key, label ?? string.Empty, icon, cancellationToken)
            ? Done("Gruppe gespeichert.")
            : Failed("Die Gruppe braucht einen Namen.");

    [HttpPost("DeleteGroup")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteGroup(string key, CancellationToken cancellationToken = default)
    {
        await _navigationLayoutService.DeleteGroupAsync(key, cancellationToken);
        return Done("Gruppe gelöscht. Ihre Einträge stehen jetzt eine Ebene höher.");
    }

    [HttpPost("Move")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Move(string key, bool up, CancellationToken cancellationToken = default)
    {
        await _navigationLayoutService.MoveAsync(key, up ? -1 : 1, cancellationToken);
        TempData["MovedKey"] = key;
        TempData["MovedUp"] = up;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("SetParent")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetParent(string key, string? parentKey, CancellationToken cancellationToken = default)
        => await _navigationLayoutService.SetParentAsync(key, string.IsNullOrEmpty(parentKey) ? null : parentKey, cancellationToken)
            ? Done("Eintrag verschoben.")
            : Failed($"Dorthin lässt sich der Eintrag nicht verschieben: höchstens {INavigationLayoutService.MaxDepth} Ebenen, und keine Gruppe in sich selbst.");

    [HttpPost("Reset")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reset(CancellationToken cancellationToken = default)
    {
        await _navigationLayoutService.ResetAsync(cancellationToken);
        return Done("Gruppen und Reihenfolge zurückgesetzt.");
    }

    private IActionResult Done(string message) => Redirect(ActionFeedbackViewModel.Success(message));

    private IActionResult Failed(string message) => Redirect(ActionFeedbackViewModel.Error(message));

    private IActionResult Redirect(ActionFeedbackViewModel feedback)
    {
        TempData[ActionFeedbackViewModel.TempDataKindKey] = feedback.Kind;
        TempData[ActionFeedbackViewModel.TempDataMessageKey] = feedback.Message;
        return RedirectToAction(nameof(Index));
    }
}
