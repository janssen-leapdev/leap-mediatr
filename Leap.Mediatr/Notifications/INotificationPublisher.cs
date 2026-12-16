namespace Leap.Mediatr;

/// <summary>
/// Publishes one notification to an already resolved set of handlers.
/// </summary>
public interface INotificationPublisher
{
    /// <summary>
    /// Invokes <paramref name="handlers"/> for <paramref name="notification"/>.
    /// </summary>
    Task Publish(
        IEnumerable<NotificationHandlerExecutor> handlers,
        INotification notification,
        CancellationToken cancellationToken);
}
