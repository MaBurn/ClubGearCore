using ClubGear.Services.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace ClubGear.Controllers;

/// <summary>
/// CORE-02. Delivers files stored for plugin pages. The owning plugin decides per request whether
/// the member may read the file; the host alone decides how the response is served.
/// </summary>
[Authorize]
[Route("plugin-files")]
public sealed class PluginFileController : Controller
{
    /// <summary>The only types a browser may render in place; everything else is a download.</summary>
    internal static readonly IReadOnlySet<string> InlineContentTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/png", "image/gif", "image/webp"
    };

    private readonly IPluginPageService _pluginPageService;

    public PluginFileController(IPluginPageService pluginPageService)
    {
        _pluginPageService = pluginPageService;
    }

    [HttpGet("{reference}")]
    public async Task<IActionResult> Get(string reference, CancellationToken cancellationToken = default)
    {
        var result = await _pluginPageService.OpenFileAsync(reference, User, cancellationToken);

        // Unknown, denied, failed and unavailable all look the same: no existence oracle.
        if (!result.IsSuccess || result.Value is null)
        {
            return NotFound();
        }

        var file = result.Value;
        var disposition = new ContentDispositionHeaderValue(
            InlineContentTypes.Contains(file.ContentType) ? "inline" : "attachment");
        disposition.SetHttpFileName(file.FileName);

        var headers = Response.Headers;
        headers.ContentDisposition = disposition.ToString();
        headers.XContentTypeOptions = "nosniff";
        headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        headers.CacheControl = "private, no-cache";

        return File(file.Content, file.ContentType);
    }
}
