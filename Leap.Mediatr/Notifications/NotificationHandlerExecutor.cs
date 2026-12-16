namespace Leap.Mediatr;

/// <summary>A single notification handler ready to be invoked by an <see cref="INotificationPublisher"/>.</summary>
public readonly struct NotificationHandlerExecutor
{
    private readonly Func<INotification, CancellationToken, Task> _callback;

    /// <summary>Creates an executor for <paramref name="handlerType"/>.</summary>
    public NotificationHandlerExecutor(Type handlerType, Func<INotification, CancellationToken, Task> callback)
    {
        ArgumentNullException.ThrowIfNull(handlerType);
        ArgumentNullException.ThrowIfNull(callback);
        HandlerType = handlerType;
        _callback = callback;
    }

    /// <summary>The concrete handler type.</summary>
    public Type HandlerType { get; }

    /// <summary>Invokes the handler.</summary>
    public Task Handle(INotification notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        return _callback(notification, cancellationToken);
    }
}
