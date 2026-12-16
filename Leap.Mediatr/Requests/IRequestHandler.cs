namespace Leap.Mediatr;

/// <summary>
/// Handles a request of type <typeparamref name="TRequest"/>.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface IRequestHandler<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    /// <summary>Handles <paramref name="request"/> and returns its response.</summary>
    Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Handles a request that does not return a value.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
public interface IRequestHandler<in TRequest> : IRequestHandler<TRequest, Unit>
    where TRequest : IRequest<Unit>
{
    /// <summary>Handles <paramref name="request"/>.</summary>
    new Task Handle(TRequest request, CancellationToken cancellationToken);

    Task<Unit> IRequestHandler<TRequest, Unit>.Handle(TRequest request, CancellationToken cancellationToken)
    {
        var task = Handle(request, cancellationToken) ?? throw new InvalidOperationException(
            $"{GetType().FullName}.{nameof(Handle)} returned null.");

        return task.IsCompletedSuccessfully
            ? Unit.Task
            : Await(task);
    }

    private static async Task<Unit> Await(Task task)
    {
        await task.ConfigureAwait(false);
        return Unit.Value;
    }
}
