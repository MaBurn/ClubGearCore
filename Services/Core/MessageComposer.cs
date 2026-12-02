using ClubGear.Services.Abstractions;

namespace ClubGear.Services.Core;

public class MessageComposer : IMessageComposer
{
    private readonly ITemplateRenderer _templateRenderer;
    private readonly IMailTemplateService _mailTemplateService;

    public MessageComposer(ITemplateRenderer templateRenderer, IMailTemplateService mailTemplateService)
    {
        _templateRenderer = templateRenderer;
        _mailTemplateService = mailTemplateService;
    }

    public Task<(string Subject, string Body)> ComposeTemplateAsync(
        string templateKey,
        IReadOnlyDictionary<string, string> values,
        CancellationToken cancellationToken = default)
        => _mailTemplateService.RenderAsync(templateKey, values, cancellationToken);

    public (string Subject, string Body) Compose(
        string subjectTemplate,
        string bodyTemplate,
        IReadOnlyDictionary<string, string>? values = null)
    {
        var subject = _templateRenderer.Render(subjectTemplate, values);
        var body = _templateRenderer.Render(bodyTemplate, values);
        return (subject, body);
    }
}
