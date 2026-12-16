namespace Leap.Mediatr;

/// <summary>
/// Inspects an exception thrown by a request pipeline and can replace it with a response.
/// The first handler that marks the result as handled stops the chain.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface IRequestExceptionHandler<in TRequest, TResponse>
    where TRequest : notnull
{
    /// <summary>
    /// Inspects <paramref name="exception"/>. Return <see cref="ExceptionHandlerResult{TResponse}.For"/>
    /// to recover, or <see cref="ExceptionHandlerResult{TResponse}.Unhandled"/> to let another handler try.
    /// </summary>
    Task<ExceptionHandlerResult<TResponse>> Handle(
        TRequest request,
        Exception exception,
        CancellationToken cancellationToken);
}
