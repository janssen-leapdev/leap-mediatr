namespace Leap.Mediatr;

/// <summary>
/// Awaits each notification handler in registration order.
/// The first exception stops later handlers.
/// </summary>
public sealed class SequentialNotificationPublisher : INotificationPublisher
{
    /// <inheritdoc />
    public Task Publish(
        IEnumerable<NotificationHandlerExecutor> handlers,
        INotification notification,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handlers);
        ArgumentNullException.ThrowIfNull(notification);

        if (handlers is ICollection<NotificationHandlerExecutor> { Count: 0 })
            return Task.CompletedTask;

        return PublishInOrder(handlers, notification, cancellationToken);
    }

    private static async Task PublishInOrder(
        IEnumerable<NotificationHandlerExecutor> handlers,
        INotification notification,
        CancellationToken cancellationToken)
    {
        foreach (var handler in handlers)
            await handler.Handle(notification, cancellationToken).ConfigureAwait(false);
    }
}
