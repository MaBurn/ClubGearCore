using ClubGear.Models.Feedback;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubGear.Controllers.Admin;

[Route("Admin/MailTemplates")]
[Authorize]
[PermissionAuthorize(PermissionKeys.AdminAccess)]
public sealed class MailTemplatesAdminController : Controller
{
    private readonly IMailTemplateService _mailTemplateService;

    public MailTemplatesAdminController(IMailTemplateService mailTemplateService)
    {
        _mailTemplateService = mailTemplateService;
    }

    [HttpGet("")]
    [HttpGet("Index")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken = default)
    {
        ViewData["Feedback"] = ActionFeedbackViewModel.FromTempData(TempData);
        // The view lives under Views/Admin, like those of the other administration controllers.
        return View("~/Views/Admin/MailTemplates/Index.cshtml", await _mailTemplateService.GetAllAsync(cancellationToken));
    }

    [HttpPost("Save")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(string key, string? subject, string? body, CancellationToken cancellationToken = default)
    {
        var outcome = await _mailTemplateService.SaveAsync(key, subject ?? string.Empty, body ?? string.Empty, cancellationToken);
        return Done(outcome.Succeeded
            ? ActionFeedbackViewModel.Success("Mailtext gespeichert.")
            : ActionFeedbackViewModel.Error(string.Join(" ", outcome.Errors)));
    }

    [HttpPost("Reset")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reset(string key, CancellationToken cancellationToken = default)
    {
        await _mailTemplateService.ResetAsync(key, cancellationToken);
        return Done(ActionFeedbackViewModel.Success("Mailtext auf den Standard zurückgesetzt."));
    }

    private IActionResult Done(ActionFeedbackViewModel feedback)
    {
        TempData[ActionFeedbackViewModel.TempDataKindKey] = feedback.Kind;
        TempData[ActionFeedbackViewModel.TempDataMessageKey] = feedback.Message;
        return RedirectToAction(nameof(Index));
    }
}
