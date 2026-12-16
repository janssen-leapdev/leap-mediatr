namespace Leap.Mediatr;

/// <summary>Sends requests and stream requests to their handlers.</summary>
public interface ISender
{
    /// <summary>
    /// Sends <paramref name="request"/> to its handler and returns the response.
    /// </summary>
    Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a request whose type is known only at runtime.
    /// The request must implement exactly one <see cref="IRequest{TResponse}"/>.
    /// </summary>
    Task<object?> Send(object request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends <paramref name="request"/> to its stream handler.
    /// </summary>
    IAsyncEnumerable<TResponse> CreateStream<TResponse>(
        IStreamRequest<TResponse> request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a stream request whose type is known only at runtime.
    /// The request must implement exactly one <see cref="IStreamRequest{TResponse}"/>.
    /// </summary>
    IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default);
}

/// <summary>Publishes notifications to their handlers.</summary>
public interface IPublisher
{
    /// <summary>
    /// Publishes <paramref name="notification"/> to every handler registered for <typeparamref name="TNotification"/>.
    /// </summary>
    Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
        where TNotification : INotification;

    /// <summary>
    /// Publishes <paramref name="notification"/> to every handler registered for its runtime type.
    /// </summary>
    Task Publish(object notification, CancellationToken cancellationToken = default);
}

/// <summary>
/// Routes requests, notifications, and streams to handlers resolved from dependency injection.
/// </summary>
public interface IMediator : ISender, IPublisher;
