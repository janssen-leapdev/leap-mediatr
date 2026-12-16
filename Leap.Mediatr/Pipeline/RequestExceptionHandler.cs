namespace Leap.Mediatr;

/// <summary>
/// An exception handler that only runs for exceptions of type <typeparamref name="TException"/>.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
/// <typeparam name="TException">The exception type this handler recovers from.</typeparam>
public abstract class RequestExceptionHandler<TRequest, TResponse, TException> : IRequestExceptionHandler<TRequest, TResponse>
    where TRequest : notnull
    where TException : Exception
{
    /// <inheritdoc />
    public Task<ExceptionHandlerResult<TResponse>> Handle(
        TRequest request,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is not TException typed)
            return System.Threading.Tasks.Task.FromResult(Unhandled);

        return HandleException(request, typed, cancellationToken);
    }

    /// <summary>Recovers from <paramref name="exception"/> or returns <see cref="Unhandled"/>.</summary>
    protected abstract Task<ExceptionHandlerResult<TResponse>> HandleException(
        TRequest request,
        TException exception,
        CancellationToken cancellationToken);

    /// <summary>Creates a recovered result.</summary>
    protected static ExceptionHandlerResult<TResponse> Handled(TResponse response)
        => ExceptionHandlerResult<TResponse>.For(response);

    /// <summary>Creates a result that leaves the exception unhandled.</summary>
    protected static ExceptionHandlerResult<TResponse> Unhandled
        => ExceptionHandlerResult<TResponse>.Unhandled;
}
