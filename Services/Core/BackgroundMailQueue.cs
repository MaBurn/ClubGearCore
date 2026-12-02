using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using ClubGear.Services.Abstractions;

namespace ClubGear.Services.Core;

/// <summary>
/// An in-process queue (lost on restart, which is fine for a mail the user can request again). A message
/// with a correlation id is queued only once while an earlier one with the same id still waits: asking
/// again and again for the same account neither fills the queue (and so starves other people's mails)
/// nor floods that account's inbox faster than the mails are sent.
/// </summary>
public sealed class BackgroundMailQueue : IBackgroundMailQueue
{
    private readonly Channel<NotificationMessage> _channel = Channel.CreateBounded<NotificationMessage>(
        new BoundedChannelOptions(200) { FullMode = BoundedChannelFullMode.Wait, SingleReader = true });

    private readonly ConcurrentDictionary<string, byte> _waiting = new(StringComparer.Ordinal);

    public async IAsyncEnumerable<NotificationMessage> ReadAllAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var message in _channel.Reader.ReadAllAsync(cancellationToken))
        {
            // From here on a new request for the same id is a new mail again.
            if (message.CorrelationId is { } id)
            {
                _waiting.TryRemove(id, out _);
            }

            yield return message;
        }
    }

    public bool TryEnqueue(NotificationMessage message)
    {
        var id = message.CorrelationId;
        if (id is not null && !_waiting.TryAdd(id, 0))
        {
            // The same mail is already on its way; one is enough.
            return true;
        }

        if (_channel.Writer.TryWrite(message))
        {
            return true;
        }

        if (id is not null)
        {
            _waiting.TryRemove(id, out _);
        }

        return false;
    }
}

/// <summary>Sends the queued mails through the normal notification service, one at a time.</summary>
public sealed class BackgroundMailSender : BackgroundService
{
    private readonly BackgroundMailQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BackgroundMailSender> _logger;

    public BackgroundMailSender(BackgroundMailQueue queue, IServiceScopeFactory scopeFactory, ILogger<BackgroundMailSender> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in _queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                await scope.ServiceProvider.GetRequiredService<INotificationService>().NotifyAsync(message, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Neither the address nor the text (it may hold a link): the delivery id leads to the record.
                _logger.LogWarning(ex, "Eine Hintergrund-E-Mail konnte nicht gesendet werden (Zustellung {DeliveryId}).", message.DeliveryId);
            }
        }
    }
}
