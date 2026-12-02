namespace ClubGear.Services.Abstractions;

public interface IMessageComposer
{
    (string Subject, string Body) Compose(
        string subjectTemplate,
        string bodyTemplate,
        IReadOnlyDictionary<string, string>? values = null);

    /// <summary>
    /// A core mail by template key (see <see cref="MailTemplateKeys"/>): the administrator's text if one
    /// was saved, else the default, with <paramref name="values"/> encoded for the mail.
    /// </summary>
    Task<(string Subject, string Body)> ComposeTemplateAsync(
        string templateKey,
        IReadOnlyDictionary<string, string> values,
        CancellationToken cancellationToken = default);
}
