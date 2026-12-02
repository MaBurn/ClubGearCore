using System.Net;
using System.Net.Mail;
using ClubGear.Models;
using ClubGear.Services.Abstractions;
using MimeKit;

namespace ClubGear.Services.Channels;

public class SmtpEmailNotificationChannel : INotificationChannel
{
    public const string Name = "email";
    private const string EmailSection = "Email";

    private readonly ISystemConfigService _systemConfigService;
    private readonly IImapMailboxService _imapMailboxService;
    private readonly ILogger<SmtpEmailNotificationChannel> _logger;

    public SmtpEmailNotificationChannel(
        ISystemConfigService systemConfigService,
        IImapMailboxService imapMailboxService,
        ILogger<SmtpEmailNotificationChannel> logger)
    {
        _systemConfigService = systemConfigService;
        _imapMailboxService = imapMailboxService;
        _logger = logger;
    }

    public string ChannelName => Name;

    public string DisplayName => "E-Mail";

    public async Task<NotificationResult> SendAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        try
        {
            var cfg = await LoadSettingsAsync(cancellationToken);

            if (cfg.UsePickupDirectory)
            {
                var dir = Path.IsPathRooted(cfg.PickupDirectory)
                    ? cfg.PickupDirectory
                    : Path.Combine(AppContext.BaseDirectory, cfg.PickupDirectory);
                Directory.CreateDirectory(dir);

                using var client = new SmtpClient(cfg.Host, cfg.Port)
                {
                    DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory,
                    PickupDirectoryLocation = dir
                };

                using var mail = BuildMessage(cfg, message);
                await client.SendMailAsync(mail, cancellationToken);
                await MirrorToSentFolderAsync(cfg, message, cancellationToken);
                return new NotificationResult(true, ChannelName, message.Recipient);
            }

            using (var client = new SmtpClient(cfg.Host, cfg.Port))
            {
                client.EnableSsl = cfg.UseStartTls;
                if (!string.IsNullOrWhiteSpace(cfg.Username))
                {
                    client.Credentials = new NetworkCredential(cfg.Username, cfg.Password);
                }

                using var mail = BuildMessage(cfg, message);
                await client.SendMailAsync(mail, cancellationToken);
            }

            await MirrorToSentFolderAsync(cfg, message, cancellationToken);
            return new NotificationResult(true, ChannelName, message.Recipient);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fehler beim Versand über {Channel} (Zustellung {DeliveryId})", ChannelName, message.DeliveryId);
            return new NotificationResult(false, ChannelName, message.Recipient, ex.Message);
        }
    }

    private async Task<EmailSettings> LoadSettingsAsync(CancellationToken cancellationToken)
    {
        var defaults = new EmailSettings();

        var senderName = await _systemConfigService.GetValueAsync(EmailSection, nameof(EmailSettings.SenderName), cancellationToken) ?? defaults.SenderName;
        var senderAddress = await _systemConfigService.GetValueAsync(EmailSection, nameof(EmailSettings.SenderAddress), cancellationToken) ?? defaults.SenderAddress;
        var host = await _systemConfigService.GetValueAsync(EmailSection, nameof(EmailSettings.Host), cancellationToken) ?? defaults.Host;
        var portValue = await _systemConfigService.GetValueAsync(EmailSection, nameof(EmailSettings.Port), cancellationToken);
        var useStartTlsValue = await _systemConfigService.GetValueAsync(EmailSection, nameof(EmailSettings.UseStartTls), cancellationToken);
        var username = await _systemConfigService.GetValueAsync(EmailSection, nameof(EmailSettings.Username), cancellationToken);
        var password = await _systemConfigService.GetValueAsync(EmailSection, nameof(EmailSettings.Password), cancellationToken);
        var usePickupDirectoryValue = await _systemConfigService.GetValueAsync(EmailSection, nameof(EmailSettings.UsePickupDirectory), cancellationToken);
        var pickupDirectory = await _systemConfigService.GetValueAsync(EmailSection, nameof(EmailSettings.PickupDirectory), cancellationToken) ?? defaults.PickupDirectory;
        var imapHost = await _systemConfigService.GetValueAsync(EmailSection, nameof(EmailSettings.ImapHost), cancellationToken);
        var appendSentValue = await _systemConfigService.GetValueAsync(EmailSection, nameof(EmailSettings.AppendSentEnabled), cancellationToken);

        return new EmailSettings
        {
            ImapHost = string.IsNullOrWhiteSpace(imapHost) ? defaults.ImapHost : imapHost.Trim(),
            AppendSentEnabled = bool.TryParse(appendSentValue, out var appendSentEnabled) && appendSentEnabled,
            SenderName = string.IsNullOrWhiteSpace(senderName) ? defaults.SenderName : senderName,
            SenderAddress = string.IsNullOrWhiteSpace(senderAddress) ? defaults.SenderAddress : senderAddress,
            Host = string.IsNullOrWhiteSpace(host) ? defaults.Host : host,
            Port = int.TryParse(portValue, out var port) ? port : defaults.Port,
            UseStartTls = bool.TryParse(useStartTlsValue, out var useStartTls) && useStartTls,
            Username = string.IsNullOrWhiteSpace(username) ? null : username,
            Password = string.IsNullOrWhiteSpace(password) ? null : password,
            UsePickupDirectory = bool.TryParse(usePickupDirectoryValue, out var usePickupDirectory) ? usePickupDirectory : defaults.UsePickupDirectory,
            PickupDirectory = string.IsNullOrWhiteSpace(pickupDirectory) ? defaults.PickupDirectory : pickupDirectory
        };
    }

    /// <summary>
    /// Best-effort copy of a just-sent mail into the IMAP Sent folder. Never fails the send:
    /// the message is already on its way when this runs.
    /// </summary>
    private async Task MirrorToSentFolderAsync(EmailSettings cfg, NotificationMessage message, CancellationToken cancellationToken)
    {
        if (!cfg.AppendSentEnabled || string.IsNullOrWhiteSpace(cfg.ImapHost))
        {
            return;
        }

        try
        {
            using var mime = BuildSentMirror(cfg, message);
            await _imapMailboxService.AppendToSentAsync(mime, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Kopie in den Gesendet-Ordner fehlgeschlagen über {Channel} (Zustellung {DeliveryId})", ChannelName, message.DeliveryId);
        }
    }

    private static MimeMessage BuildSentMirror(EmailSettings cfg, NotificationMessage message)
    {
        var mime = new MimeMessage
        {
            Subject = message.Subject,
            Date = DateTimeOffset.UtcNow
        };

        mime.From.Add(new MailboxAddress(cfg.SenderName, cfg.SenderAddress));
        mime.To.Add(MailboxAddress.Parse(message.Recipient));
        mime.Body = new BodyBuilder { HtmlBody = message.Body }.ToMessageBody();
        return mime;
    }

    private static MailMessage BuildMessage(EmailSettings cfg, NotificationMessage message)
    {
        var mail = new MailMessage
        {
            From = new MailAddress(cfg.SenderAddress, cfg.SenderName),
            Subject = message.Subject,
            Body = message.Body,
            IsBodyHtml = true,
            Priority = message.Metadata?.GetValueOrDefault("priority") == "high" ? MailPriority.High : MailPriority.Normal
        };

        mail.To.Add(message.Recipient);
        return mail;
    }
}
