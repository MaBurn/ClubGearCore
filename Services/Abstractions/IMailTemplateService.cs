namespace ClubGear.Services.Abstractions;

/// <summary>Keys of the mails the core sends. Each has a default text and can be edited by an administrator.</summary>
public static class MailTemplateKeys
{
    public const string Welcome = "account.welcome";
    public const string ProfileUpdated = "account.profile-updated";
    public const string PasswordReset = "account.password-reset";
}

/// <param name="Name">The placeholder as written in the text, without braces: <c>{{Name}}</c>.</param>
/// <param name="Required">A text without it is refused on save, because the mail would be useless.</param>
public sealed record MailPlaceholder(string Name, string Description, bool Required = false);

public sealed record MailTemplateDefinition(
    string Key,
    string Title,
    string Description,
    string DefaultSubject,
    string DefaultBody,
    IReadOnlyList<MailPlaceholder> Placeholders);

/// <summary>A template as the administrator sees it: the text in use and whether it differs from the default.</summary>
public sealed record MailTemplateView(MailTemplateDefinition Definition, string Subject, string Body, bool IsCustomized);

public sealed record MailTemplateSaveOutcome(bool Succeeded, IReadOnlyList<string> Errors)
{
    public static MailTemplateSaveOutcome Ok { get; } = new(true, Array.Empty<string>());
}

/// <summary>
/// The texts of the mails the core sends, editable in the administration. Defaults live in code; a saved
/// text overrides them. Placeholder values are HTML-encoded in the body, and stripped of line breaks in
/// the subject, so a name or address can never inject markup or mail headers.
/// </summary>
public interface IMailTemplateService
{
    Task<IReadOnlyList<MailTemplateView>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>The subject and HTML body of the template with its placeholders filled in.</summary>
    /// <exception cref="ArgumentException">The key names no template.</exception>
    Task<(string Subject, string Body)> RenderAsync(string key, IReadOnlyDictionary<string, string> values, CancellationToken cancellationToken = default);

    /// <summary>Saves a text. Refused for an unknown key, an empty or too long text, an unknown placeholder or a missing required one.</summary>
    Task<MailTemplateSaveOutcome> SaveAsync(string key, string subject, string body, CancellationToken cancellationToken = default);

    /// <summary>Goes back to the default text.</summary>
    Task ResetAsync(string key, CancellationToken cancellationToken = default);
}
