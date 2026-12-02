namespace ClubGear.Services.Abstractions;

/// <summary>
/// Sends a mail after the request has been answered. Used where the time a send takes must not show in
/// the response: a password-reset request would otherwise answer more slowly for an address that has an
/// account than for one that has not.
/// </summary>
public interface IBackgroundMailQueue
{
    /// <summary>
    /// Queues the message and returns at once. False when the queue is full (the message is dropped).
    /// A message whose <c>CorrelationId</c> is already waiting is not queued a second time (true).
    /// </summary>
    bool TryEnqueue(NotificationMessage message);
}
