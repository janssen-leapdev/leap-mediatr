namespace Leap.Mediatr;

/// <summary>
/// Handles a notification of type <typeparamref name="TNotification"/>.
/// </summary>
/// <typeparam name="TNotification">The notification type.</typeparam>
public interface INotificationHandler<in TNotification>
    where TNotification : INotification
{
    /// <summary>Handles <paramref name="notification"/>.</summary>
    Task Handle(TNotification notification, CancellationToken cancellationToken);
}
