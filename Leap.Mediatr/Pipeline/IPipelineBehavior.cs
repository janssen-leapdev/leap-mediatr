namespace Leap.Mediatr;

/// <summary>Continues the rest of the request pipeline.</summary>
/// <typeparam name="TResponse">The response produced by the pipeline.</typeparam>
public delegate Task<TResponse> RequestHandlerDelegate<TResponse>();

/// <summary>
/// Wraps a request handler. Behaviors run outside-in, in the order they were registered.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface IPipelineBehavior<in TRequest, TResponse>
    where TRequest : notnull
{
    /// <summary>
    /// Handles <paramref name="request"/>, optionally calling <paramref name="next"/> to continue the pipeline.
    /// </summary>
    Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken);
}
