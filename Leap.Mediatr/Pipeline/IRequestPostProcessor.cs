namespace Leap.Mediatr;

/// <summary>
/// Runs after a request handler has produced a response.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface IRequestPostProcessor<in TRequest, in TResponse>
    where TRequest : notnull
{
    /// <summary>Processes <paramref name="request"/> and the <paramref name="response"/> from the handler.</summary>
    Task Process(TRequest request, TResponse response, CancellationToken cancellationToken);
}
