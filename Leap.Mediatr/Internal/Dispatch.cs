using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;

namespace Leap.Mediatr;

internal static class RequestDispatcher<TRequest, TResponse>
    where TRequest : notnull, IRequest<TResponse>
{
    private static readonly Func<IServiceProvider, IEnumerable<object>>? UnitHandlers = CreateUnitLookup();

    public static Task<TResponse> Send(
        IRequest<TResponse> request,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
    {
        var handler = Resolve(serviceProvider);
        var behaviors = serviceProvider.GetServices<IPipelineBehavior<TRequest, TResponse>>();
        return RequestPipeline.Execute((TRequest)request, handler, behaviors, cancellationToken);
    }

    private static IRequestHandler<TRequest, TResponse> Resolve(IServiceProvider serviceProvider)
    {
        var handlers = serviceProvider.GetServices<IRequestHandler<TRequest, TResponse>>().ToList();
        if (handlers.Count == 0 && UnitHandlers is not null)
        {
            foreach (var handler in UnitHandlers(serviceProvider))
                handlers.Add((IRequestHandler<TRequest, TResponse>)handler);
        }

        return handlers.Count switch
        {
            0 => throw new HandlerNotFoundException(typeof(TRequest)),
            1 => handlers[0],
            _ => throw DuplicateHandlerRegistrationException.For(
                typeof(IRequestHandler<TRequest, TResponse>),
                handlers.Select(static handler => handler.GetType()).ToArray())
        };
    }

    private static Func<IServiceProvider, IEnumerable<object>>? CreateUnitLookup()
    {
        if (typeof(TResponse) != typeof(Unit))
            return null;

        var method = typeof(UnitHandlerLookup)
            .GetMethod(nameof(UnitHandlerLookup.Resolve), BindingFlags.Public | BindingFlags.Static)!
            .MakeGenericMethod(typeof(TRequest));

        return method.CreateDelegate<Func<IServiceProvider, IEnumerable<object>>>();
    }
}

internal static class UnitHandlerLookup
{
    public static IEnumerable<object> Resolve<TRequest>(IServiceProvider serviceProvider)
        where TRequest : notnull, IRequest<Unit>
        => serviceProvider.GetServices<IRequestHandler<TRequest>>().Cast<object>();
}

internal static class RequestDispatcherCache<TResponse>
{
    private static readonly ConcurrentDictionary<Type, Func<IRequest<TResponse>, IServiceProvider, CancellationToken, Task<TResponse>>> Cache = new();

    public static Task<TResponse> Send(
        IRequest<TResponse> request,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
    {
        var send = Cache.GetOrAdd(request.GetType(), static requestType => Create(requestType));
        return send(request, serviceProvider, cancellationToken);
    }

    private static Func<IRequest<TResponse>, IServiceProvider, CancellationToken, Task<TResponse>> Create(Type requestType)
    {
        var dispatcher = CreateDispatcher(requestType);
        var method = dispatcher.GetMethod(
            "Send",
            BindingFlags.Public | BindingFlags.Static,
            binder: null,
            types: [typeof(IRequest<TResponse>), typeof(IServiceProvider), typeof(CancellationToken)],
            modifiers: null) ?? throw new InvalidOperationException($"Could not bind a request dispatcher for '{requestType}'.");

        return method.CreateDelegate<Func<IRequest<TResponse>, IServiceProvider, CancellationToken, Task<TResponse>>>();
    }

    private static Type CreateDispatcher(Type requestType)
    {
        try
        {
            return typeof(RequestDispatcher<,>).MakeGenericType(requestType, typeof(TResponse));
        }
        catch (ArgumentException exception)
        {
            throw new ArgumentException(
                $"Request type '{requestType}' cannot be dispatched as {typeof(IRequest<TResponse>)}.",
                exception);
        }
    }
}

internal static class ObjectRequestDispatcher
{
    private static readonly ConcurrentDictionary<Type, Func<object, IServiceProvider, CancellationToken, Task<object?>>> Cache = new();

    public static Task<object?> Send(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        var send = Cache.GetOrAdd(request.GetType(), static requestType => Create(requestType));
        return send(request, serviceProvider, cancellationToken);
    }

    private static Func<object, IServiceProvider, CancellationToken, Task<object?>> Create(Type requestType)
    {
        var responseType = RequestTypeInspector.GetRequestResponseType(requestType);
        var adapter = typeof(ObjectRequestAdapter<>).MakeGenericType(responseType);
        var method = adapter.GetMethod(nameof(ObjectRequestAdapter<int>.Send), BindingFlags.Public | BindingFlags.Static)!;
        return method.CreateDelegate<Func<object, IServiceProvider, CancellationToken, Task<object?>>>();
    }
}

internal static class ObjectRequestAdapter<TResponse>
{
    public static Task<object?> Send(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken)
        => Adapt((IRequest<TResponse>)request, serviceProvider, cancellationToken);

    private static async Task<object?> Adapt(
        IRequest<TResponse> request,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
    {
        var response = await RequestDispatcherCache<TResponse>.Send(request, serviceProvider, cancellationToken).ConfigureAwait(false);
        return response;
    }
}

internal static class StreamDispatcher<TRequest, TResponse>
    where TRequest : notnull, IStreamRequest<TResponse>
{
    public static IAsyncEnumerable<TResponse> Create(
        IStreamRequest<TResponse> request,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
    {
        var handler = SingleHandler.Resolve<IStreamRequestHandler<TRequest, TResponse>>(serviceProvider, typeof(TRequest));
        var behaviors = serviceProvider.GetServices<IStreamPipelineBehavior<TRequest, TResponse>>();
        return StreamPipeline.Execute((TRequest)request, handler, behaviors, cancellationToken);
    }
}

internal static class StreamDispatcherCache<TResponse>
{
    private static readonly ConcurrentDictionary<Type, Func<IStreamRequest<TResponse>, IServiceProvider, CancellationToken, IAsyncEnumerable<TResponse>>> Cache = new();

    public static IAsyncEnumerable<TResponse> Create(
        IStreamRequest<TResponse> request,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
    {
        var create = Cache.GetOrAdd(request.GetType(), static requestType => CreateDispatcher(requestType));
        return create(request, serviceProvider, cancellationToken);
    }

    private static Func<IStreamRequest<TResponse>, IServiceProvider, CancellationToken, IAsyncEnumerable<TResponse>> CreateDispatcher(Type requestType)
    {
        Type dispatcher;
        try
        {
            dispatcher = typeof(StreamDispatcher<,>).MakeGenericType(requestType, typeof(TResponse));
        }
        catch (ArgumentException exception)
        {
            throw new ArgumentException(
                $"Stream request type '{requestType}' cannot be dispatched as {typeof(IStreamRequest<TResponse>)}.",
                exception);
        }

        var method = dispatcher.GetMethod(
            "Create",
            BindingFlags.Public | BindingFlags.Static,
            binder: null,
            types: [typeof(IStreamRequest<TResponse>), typeof(IServiceProvider), typeof(CancellationToken)],
            modifiers: null) ?? throw new InvalidOperationException($"Could not bind a stream dispatcher for '{requestType}'.");

        return method.CreateDelegate<Func<IStreamRequest<TResponse>, IServiceProvider, CancellationToken, IAsyncEnumerable<TResponse>>>();
    }
}

internal static class ObjectStreamDispatcher
{
    private static readonly ConcurrentDictionary<Type, Func<object, IServiceProvider, CancellationToken, IAsyncEnumerable<object?>>> Cache = new();

    public static IAsyncEnumerable<object?> Create(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        var create = Cache.GetOrAdd(request.GetType(), static requestType => CreateDispatcher(requestType));
        return create(request, serviceProvider, cancellationToken);
    }

    private static Func<object, IServiceProvider, CancellationToken, IAsyncEnumerable<object?>> CreateDispatcher(Type requestType)
    {
        var responseType = RequestTypeInspector.GetStreamResponseType(requestType);
        var adapter = typeof(ObjectStreamAdapter<>).MakeGenericType(responseType);
        var method = adapter.GetMethod(nameof(ObjectStreamAdapter<int>.Create), BindingFlags.Public | BindingFlags.Static)!;
        return method.CreateDelegate<Func<object, IServiceProvider, CancellationToken, IAsyncEnumerable<object?>>>();
    }
}

internal static class ObjectStreamAdapter<TResponse>
{
    public static IAsyncEnumerable<object?> Create(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        var stream = StreamDispatcherCache<TResponse>.Create(
            (IStreamRequest<TResponse>)request,
            serviceProvider,
            cancellationToken);

        return Wrap(stream, cancellationToken);
    }

    private static async IAsyncEnumerable<object?> Wrap(
        IAsyncEnumerable<TResponse> source,
        CancellationToken cancellationToken,
        [EnumeratorCancellation] CancellationToken enumeratorCancellation = default)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, enumeratorCancellation);
        await foreach (var item in source.WithCancellation(linked.Token).ConfigureAwait(false))
            yield return item;
    }
}

internal static class NotificationDispatcher<TNotification>
    where TNotification : INotification
{
    public static Task Publish(
        TNotification notification,
        IServiceProvider serviceProvider,
        INotificationPublisher publisher,
        CancellationToken cancellationToken)
    {
        var executors = new List<NotificationHandlerExecutor>();
        foreach (var handler in serviceProvider.GetServices<INotificationHandler<TNotification>>())
        {
            var current = handler;
            executors.Add(new NotificationHandlerExecutor(
                current.GetType(),
                (message, token) => current.Handle((TNotification)message, token)));
        }

        return publisher.Publish(executors, notification, cancellationToken);
    }
}

internal static class ObjectNotificationDispatcher
{
    private static readonly ConcurrentDictionary<Type, Func<object, IServiceProvider, INotificationPublisher, CancellationToken, Task>> Cache = new();

    public static Task Publish(
        object notification,
        IServiceProvider serviceProvider,
        INotificationPublisher publisher,
        CancellationToken cancellationToken)
    {
        if (notification is not INotification)
        {
            throw new ArgumentException(
                $"Type '{notification.GetType()}' does not implement {nameof(INotification)}.",
                nameof(notification));
        }

        var publish = Cache.GetOrAdd(notification.GetType(), static notificationType => Create(notificationType));
        return publish(notification, serviceProvider, publisher, cancellationToken);
    }

    private static Func<object, IServiceProvider, INotificationPublisher, CancellationToken, Task> Create(Type notificationType)
    {
        var adapter = typeof(ObjectNotificationAdapter<>).MakeGenericType(notificationType);
        var method = adapter.GetMethod(nameof(ObjectNotificationAdapter<INotification>.Publish), BindingFlags.Public | BindingFlags.Static)!;
        return method.CreateDelegate<Func<object, IServiceProvider, INotificationPublisher, CancellationToken, Task>>();
    }
}

internal static class ObjectNotificationAdapter<TNotification>
    where TNotification : INotification
{
    public static Task Publish(
        object notification,
        IServiceProvider serviceProvider,
        INotificationPublisher publisher,
        CancellationToken cancellationToken)
        => NotificationDispatcher<TNotification>.Publish(
            (TNotification)notification,
            serviceProvider,
            publisher,
            cancellationToken);
}
