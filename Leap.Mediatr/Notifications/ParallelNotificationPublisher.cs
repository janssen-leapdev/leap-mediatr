namespace Leap.Mediatr;

/// <summary>
/// Runs notification handlers concurrently and waits for all of them.
/// Every handler is invoked even when another fails. The returned task then faults
/// with an <see cref="AggregateException"/> that contains each failure.
/// </summary>
public sealed class ParallelNotificationPublisher : INotificationPublisher
{
    /// <inheritdoc />
    public Task Publish(
        IEnumerable<NotificationHandlerExecutor> handlers,
        INotification notification,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handlers);
        ArgumentNullException.ThrowIfNull(notification);

        var tasks = new List<Task>();
        foreach (var handler in handlers)
            tasks.Add(handler.Handle(notification, cancellationToken));

        return Task.WhenAll(tasks);
    }
}
