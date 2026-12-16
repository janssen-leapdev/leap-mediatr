namespace Leap.Mediatr;

/// <summary>
/// Runs before a request handler. Register one or more processors for a request type.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
public interface IRequestPreProcessor<in TRequest>
    where TRequest : notnull
{
    /// <summary>Processes <paramref name="request"/> before the handler runs.</summary>
    Task Process(TRequest request, CancellationToken cancellationToken);
}
