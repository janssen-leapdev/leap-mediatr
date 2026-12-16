using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;

namespace Leap.Mediatr;

internal static class SingleHandler
{
    public static THandler Resolve<THandler>(IServiceProvider serviceProvider, Type requestType)
        where THandler : class
    {
        THandler? resolved = null;
        List<Type>? implementations = null;

        foreach (var handler in serviceProvider.GetServices<THandler>())
        {
            if (resolved is null)
            {
                resolved = handler;
                continue;
            }

            implementations ??= [resolved.GetType()];
            implementations.Add(handler.GetType());
        }

        if (resolved is null)
            throw new HandlerNotFoundException(requestType);

        if (implementations is not null)
            throw DuplicateHandlerRegistrationException.For(typeof(THandler), implementations);

        return resolved;
    }
}

internal static class RequestPipeline
{
    public static Task<TResponse> Execute<TRequest, TResponse>(
        TRequest request,
        IRequestHandler<TRequest, TResponse> handler,
        IEnumerable<IPipelineBehavior<TRequest, TResponse>> behaviors,
        CancellationToken cancellationToken)
        where TRequest : notnull, IRequest<TResponse>
    {
        RequestHandlerDelegate<TResponse> pipeline = () => handler.Handle(request, cancellationToken);
        var ordered = behaviors.ToArray();

        for (var index = ordered.Length - 1; index >= 0; index--)
        {
            var next = pipeline;
            var current = ordered[index];
            pipeline = () => current.Handle(request, next, cancellationToken);
        }

        return pipeline();
    }
}

internal static class StreamPipeline
{
    public static IAsyncEnumerable<TResponse> Execute<TRequest, TResponse>(
        TRequest request,
        IStreamRequestHandler<TRequest, TResponse> handler,
        IEnumerable<IStreamPipelineBehavior<TRequest, TResponse>> behaviors,
        CancellationToken cancellationToken)
        where TRequest : notnull, IStreamRequest<TResponse>
    {
        StreamHandlerDelegate<TResponse> pipeline = () => handler.Handle(request, cancellationToken);
        var ordered = behaviors.ToArray();

        for (var index = ordered.Length - 1; index >= 0; index--)
        {
            var next = pipeline;
            var current = ordered[index];
            pipeline = () => current.Handle(request, next, cancellationToken);
        }

        return ObserveCancellation(pipeline(), cancellationToken);
    }

    private static async IAsyncEnumerable<TItem> ObserveCancellation<TItem>(
        IAsyncEnumerable<TItem> source,
        CancellationToken cancellationToken,
        [EnumeratorCancellation] CancellationToken enumeratorCancellation = default)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, enumeratorCancellation);
        await foreach (var item in source.WithCancellation(linked.Token).ConfigureAwait(false))
            yield return item;
    }
}
