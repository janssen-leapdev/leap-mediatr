namespace Leap.Mediatr;

internal sealed class RequestPreProcessorBehavior<TRequest, TResponse>(
    IEnumerable<IRequestPreProcessor<TRequest>> preProcessors) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var processors = AsCollection(preProcessors);
        if (processors.Count == 0)
            return next();

        return Invoke(processors, request, next, cancellationToken);
    }

    private static async Task<TResponse> Invoke(
        IReadOnlyCollection<IRequestPreProcessor<TRequest>> processors,
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        foreach (var processor in processors)
            await processor.Process(request, cancellationToken).ConfigureAwait(false);

        return await next().ConfigureAwait(false);
    }

    private static IReadOnlyCollection<T> AsCollection<T>(IEnumerable<T> source)
        => source as IReadOnlyCollection<T> ?? source.ToArray();
}

internal sealed class RequestPostProcessorBehavior<TRequest, TResponse>(
    IEnumerable<IRequestPostProcessor<TRequest, TResponse>> postProcessors) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var processors = AsCollection(postProcessors);
        if (processors.Count == 0)
            return next();

        return Invoke(processors, request, next, cancellationToken);
    }

    private static async Task<TResponse> Invoke(
        IReadOnlyCollection<IRequestPostProcessor<TRequest, TResponse>> processors,
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var response = await next().ConfigureAwait(false);

        foreach (var processor in processors)
            await processor.Process(request, response, cancellationToken).ConfigureAwait(false);

        return response;
    }

    private static IReadOnlyCollection<T> AsCollection<T>(IEnumerable<T> source)
        => source as IReadOnlyCollection<T> ?? source.ToArray();
}

internal sealed class RequestExceptionHandlerBehavior<TRequest, TResponse>(
    IEnumerable<IRequestExceptionHandler<TRequest, TResponse>> exceptionHandlers) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var handlers = AsCollection(exceptionHandlers);
        if (handlers.Count == 0)
            return next();

        return Invoke(handlers, request, next, cancellationToken);
    }

    private static async Task<TResponse> Invoke(
        IReadOnlyCollection<IRequestExceptionHandler<TRequest, TResponse>> handlers,
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        try
        {
            return await next().ConfigureAwait(false);
        }
        catch (Exception exception) when (!IsRequestedCancellation(exception, cancellationToken))
        {
            foreach (var handler in handlers)
            {
                var result = await handler.Handle(request, exception, cancellationToken).ConfigureAwait(false);
                if (result.IsHandled)
                    return result.Response;
            }

            throw;
        }
    }

    private static bool IsRequestedCancellation(Exception exception, CancellationToken cancellationToken)
        => exception is OperationCanceledException && cancellationToken.IsCancellationRequested;

    private static IReadOnlyCollection<T> AsCollection<T>(IEnumerable<T> source)
        => source as IReadOnlyCollection<T> ?? source.ToArray();
}
