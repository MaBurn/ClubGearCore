using System.Net;
using System.Text.RegularExpressions;
using ClubGear.Services.Abstractions;

namespace ClubGear.Services.Core;

public sealed partial class MailTemplateService : IMailTemplateService
{
    internal const string ConfigSection = "MailTemplates";
    internal const int MaxSubjectLength = 200;
    internal const int MaxBodyLength = 20000;

    internal static readonly IReadOnlyList<MailTemplateDefinition> Catalog =
    [
        new(
            MailTemplateKeys.Welcome,
            "Willkommen nach der Registrierung",
            "Wird gesendet, sobald sich jemand neu registriert hat.",
            "Willkommen bei ClubGear, {{FullName}}",
            "<p>Hallo {{FullName}},</p><p>dein Konto wurde erfolgreich erstellt.</p>",
            [new("FullName", "Name der Person"), new("Email", "E-Mail-Adresse des Kontos")]),
        new(
            MailTemplateKeys.ProfileUpdated,
            "Profil aktualisiert",
            "Wird gesendet, nachdem ein Mitglied sein Profil im Selfservice gespeichert hat.",
            "Dein ClubGear-Profil wurde aktualisiert",
            "<p>Hallo {{FullName}},</p><p>deine Profildaten wurden erfolgreich gespeichert.</p>",
            [new("FullName", "Name der Person"), new("Email", "E-Mail-Adresse des Kontos")]),
        new(
            MailTemplateKeys.PasswordReset,
            "Passwort zurücksetzen",
            "Wird gesendet, wenn jemand über „Passwort vergessen“ ein neues Passwort anfordert.",
            "Passwort zurücksetzen – ClubGear",
            "<p>Hallo {{FullName}},</p>"
            + "<p>für dein Konto wurde ein neues Passwort angefordert. Über diesen Link kannst du eines vergeben (24 Stunden gültig):</p>"
            + "<p><a href=\"{{ResetUrl}}\">{{ResetUrl}}</a></p>"
            + "<p>Wenn du das nicht angefordert hast, ignoriere diese Nachricht. Dein Passwort bleibt dann unverändert.</p>",
            [new("FullName", "Name der Person"), new("ResetUrl", "Persönlicher Link zum Vergeben des neuen Passworts", Required: true)]),
    ];

    private readonly ISystemConfigService _systemConfigService;
    private readonly ITemplateRenderer _templateRenderer;

    public MailTemplateService(ISystemConfigService systemConfigService, ITemplateRenderer templateRenderer)
    {
        _systemConfigService = systemConfigService;
        _templateRenderer = templateRenderer;
    }

    public async Task<IReadOnlyList<MailTemplateView>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var views = new List<MailTemplateView>(Catalog.Count);
        foreach (var definition in Catalog)
        {
            var (subject, body, customized) = await ReadAsync(definition, cancellationToken);
            views.Add(new MailTemplateView(definition, subject, body, customized));
        }

        return views;
    }

    public async Task<(string Subject, string Body)> RenderAsync(string key, IReadOnlyDictionary<string, string> values, CancellationToken cancellationToken = default)
    {
        var definition = Find(key) ?? throw new ArgumentException($"Unbekannte Mailvorlage '{key}'.", nameof(key));
        var (subject, body, _) = await ReadAsync(definition, cancellationToken);

        // The subject is plain text: no markup to escape, but no line break either (header injection).
        var plain = values.ToDictionary(pair => pair.Key, pair => LineBreaks().Replace(pair.Value, " "));
        var html = values.ToDictionary(pair => pair.Key, pair => WebUtility.HtmlEncode(pair.Value));
        return (_templateRenderer.Render(subject, plain), _templateRenderer.Render(body, html));
    }

    public async Task<MailTemplateSaveOutcome> SaveAsync(string key, string subject, string body, CancellationToken cancellationToken = default)
    {
        var definition = Find(key);
        if (definition is null)
        {
            return new MailTemplateSaveOutcome(false, ["Diese Mailvorlage gibt es nicht."]);
        }

        subject = (subject ?? string.Empty).Trim();
        body = (body ?? string.Empty).Trim();
        var errors = Validate(definition, subject, body);
        if (errors.Count > 0)
        {
            return new MailTemplateSaveOutcome(false, errors);
        }

        await _systemConfigService.UpsertAsync(ConfigSection, key + ".Subject", subject, $"Betreff: {definition.Title}", cancellationToken);
        await _systemConfigService.UpsertAsync(ConfigSection, key + ".Body", body, $"Text: {definition.Title}", cancellationToken);
        return MailTemplateSaveOutcome.Ok;
    }

    public async Task ResetAsync(string key, CancellationToken cancellationToken = default)
    {
        if (Find(key) is null)
        {
            return;
        }

        // An empty value means "use the default", so the entries stay and the default shows again.
        await _systemConfigService.UpsertAsync(ConfigSection, key + ".Subject", string.Empty, "Betreff (leer = Standard)", cancellationToken);
        await _systemConfigService.UpsertAsync(ConfigSection, key + ".Body", string.Empty, "Text (leer = Standard)", cancellationToken);
    }

    internal static List<string> Validate(MailTemplateDefinition definition, string subject, string body)
    {
        var errors = new List<string>();
        if (subject.Length == 0)
        {
            errors.Add("Der Betreff darf nicht leer sein.");
        }
        else if (subject.Length > MaxSubjectLength)
        {
            errors.Add($"Der Betreff darf höchstens {MaxSubjectLength} Zeichen lang sein.");
        }

        if (body.Length == 0)
        {
            errors.Add("Der Text darf nicht leer sein.");
        }
        else if (body.Length > MaxBodyLength)
        {
            errors.Add($"Der Text darf höchstens {MaxBodyLength} Zeichen lang sein.");
        }

        var known = definition.Placeholders.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var used = Placeholder().Matches(subject + "\n" + body).Select(m => m.Groups[1].Value).ToList();
        foreach (var unknown in used.Where(name => !known.Contains(name)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            errors.Add($"„{{{{{unknown}}}}}“ ist kein bekannter Platzhalter. Erlaubt: {string.Join(", ", known.Select(n => "{{" + n + "}}"))}.");
        }

        foreach (var required in definition.Placeholders.Where(p => p.Required))
        {
            if (!Placeholder().Matches(body).Any(m => string.Equals(m.Groups[1].Value, required.Name, StringComparison.OrdinalIgnoreCase)))
            {
                errors.Add($"Der Text muss „{{{{{required.Name}}}}}“ enthalten ({required.Description}).");
            }
        }

        return errors;
    }

    private static MailTemplateDefinition? Find(string key)
        => Catalog.FirstOrDefault(definition => string.Equals(definition.Key, key, StringComparison.Ordinal));

    private async Task<(string Subject, string Body, bool Customized)> ReadAsync(MailTemplateDefinition definition, CancellationToken cancellationToken)
    {
        var subject = await _systemConfigService.GetValueAsync(ConfigSection, definition.Key + ".Subject", cancellationToken);
        var body = await _systemConfigService.GetValueAsync(ConfigSection, definition.Key + ".Body", cancellationToken);
        var customized = !string.IsNullOrWhiteSpace(subject) || !string.IsNullOrWhiteSpace(body);
        return (
            string.IsNullOrWhiteSpace(subject) ? definition.DefaultSubject : subject,
            string.IsNullOrWhiteSpace(body) ? definition.DefaultBody : body,
            customized);
    }

    [GeneratedRegex(@"\{\{\s*([A-Za-z][A-Za-z0-9_]*)\s*\}\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"[\r\n  ]+")]
    private static partial Regex LineBreaks();
}
