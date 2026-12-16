namespace Leap.Mediatr;

/// <summary>Continues the rest of the stream pipeline.</summary>
/// <typeparam name="TResponse">The type of each item in the stream.</typeparam>
public delegate IAsyncEnumerable<TResponse> StreamHandlerDelegate<TResponse>();

/// <summary>
/// Wraps a stream handler. Behaviors run outside-in, in the order they were registered.
/// </summary>
/// <typeparam name="TRequest">The stream request type.</typeparam>
/// <typeparam name="TResponse">The type of each item in the stream.</typeparam>
public interface IStreamPipelineBehavior<in TRequest, TResponse>
    where TRequest : notnull
{
    /// <summary>
    /// Handles <paramref name="request"/>, optionally calling <paramref name="next"/> to continue the pipeline.
    /// </summary>
    IAsyncEnumerable<TResponse> Handle(
        TRequest request,
        StreamHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken);
}
