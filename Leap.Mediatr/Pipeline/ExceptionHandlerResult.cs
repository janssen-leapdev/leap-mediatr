namespace Leap.Mediatr;

/// <summary>The outcome of an <see cref="IRequestExceptionHandler{TRequest, TResponse}"/>.</summary>
/// <typeparam name="TResponse">The response type of the request that failed.</typeparam>
public readonly struct ExceptionHandlerResult<TResponse>
{
    /// <summary>Creates a result that recovers the pipeline with <paramref name="response"/>.</summary>
    public static ExceptionHandlerResult<TResponse> For(TResponse response) => new(true, response);

    /// <summary>Creates a result that does not recover the pipeline.</summary>
    public static ExceptionHandlerResult<TResponse> Unhandled => default;

    private ExceptionHandlerResult(bool isHandled, TResponse response)
    {
        IsHandled = isHandled;
        Response = response;
    }

    /// <summary><see langword="true"/> when <see cref="Response"/> should replace the exception.</summary>
    public bool IsHandled { get; }

    /// <summary>The recovered response. Meaningful when <see cref="IsHandled"/> is <see langword="true"/>.</summary>
    public TResponse Response { get; }
}
