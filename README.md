# Leap.Mediatr

Leap.Mediatr is an in-process mediator for .NET 10. A component sends a request, notification, or stream through `IMediator`. The library resolves the handler from dependency injection, so the sender does not reference the handler.

Add a project reference to `Leap.Mediatr/Leap.Mediatr.csproj`, then call `AddLeapMediator` while building the service collection. A generic host already provides `IServiceCollection`.

```csharp
// One type registers every handler in that project.
builder.Services.AddLeapMediator(typeof(CreateUserHandler));
```

Add pipeline behaviors with the configuration overload:

```csharp
builder.Services.AddLeapMediator(configuration =>
{
    configuration.RegisterServicesFromAssemblyContaining<CreateUserHandler>();
    configuration.AddOpenBehavior(typeof(LoggingBehavior<,>));
});
```

Inject `IMediator` where you send messages. `ISender` and `IPublisher` are the same object when they are resolved from the same scope.

```csharp
public sealed class UserEndpoints(IMediator mediator)
{
    public Task<Guid> Create(CreateUser command) => mediator.Send(command);
}
```

`AddLeapMediator` can be called once per service collection. The configuration object cannot be changed after that call returns.

## Commands and queries

A command changes state. A query reads state. Both are requests: one handler, sent with `Send`.

A command that returns an id implements `IRequest<Guid>`. The handler implements `IRequestHandler<CreateUser, Guid>`:

```csharp
public sealed record CreateUser(string Name, string Email) : IRequest<Guid>;

public sealed class CreateUserHandler(IUserStore users) : IRequestHandler<CreateUser, Guid>
{
    public async Task<Guid> Handle(CreateUser command, CancellationToken cancellationToken)
    {
        var user = await users.AddAsync(command.Name, command.Email, cancellationToken);
        return user.Id;
    }
}
```

A query implements `IRequest<TResponse>` with the value it returns:

```csharp
public sealed record GetUser(Guid Id) : IRequest<User?>;

public sealed class GetUserHandler(IUserStore users) : IRequestHandler<GetUser, User?>
{
    public Task<User?> Handle(GetUser query, CancellationToken cancellationToken)
        => users.FindAsync(query.Id, cancellationToken);
}
```

```csharp
Guid id = await mediator.Send(new CreateUser("Ada", "ada@example.com"), cancellationToken);
User? user = await mediator.Send(new GetUser(id), cancellationToken);
```

A command with no response value implements `IRequest`. The handler implements `IRequestHandler<TRequest>` and returns `Task`. `Send` then returns `Unit`.

```csharp
public sealed record RenameUser(Guid Id, string Name) : IRequest;

public sealed class RenameUserHandler(IUserStore users) : IRequestHandler<RenameUser>
{
    public Task Handle(RenameUser command, CancellationToken cancellationToken)
        => users.RenameAsync(command.Id, command.Name, cancellationToken);
}
```

```csharp
await mediator.Send(new RenameUser(id, "Ada Lovelace"), cancellationToken);
```

`Send` passes the cancellation token to the handler and to every pipeline behavior. Register a void handler manually as either `IRequestHandler<RenameUser>` or `IRequestHandler<RenameUser, Unit>`. Assembly scanning registers `IRequestHandler<RenameUser, Unit>`.

`Send(object)` dispatches from the runtime type. That type must implement exactly one `IRequest<TResponse>`.

## Notifications

A notification is delivered to every handler registered for that type. Handlers run in registration order. The first exception stops the remaining handlers.

```csharp
public sealed record UserRenamed(Guid Id, string Name) : INotification;

public sealed class AuditRenameHandler(IAuditLog audit) : INotificationHandler<UserRenamed>
{
    public Task Handle(UserRenamed notification, CancellationToken cancellationToken)
        => audit.WriteAsync(notification, cancellationToken);
}
```

```csharp
await mediator.Publish(new UserRenamed(id, "Ada"), cancellationToken);
```

`Publish<TNotification>` selects handlers for `TNotification`. Publish a derived notification through a base-typed variable and the base handlers run:

```csharp
AppNotification notification = new UserRenamed(id, "Ada");
await mediator.Publish(notification); // INotificationHandler<AppNotification>
```

`Publish(object)` selects handlers for the runtime type:

```csharp
await mediator.Publish((object)notification); // INotificationHandler<UserRenamed>
```

Publishing to zero handlers completes successfully.

The default publisher is `SequentialNotificationPublisher`. Switch to concurrent handlers with:

```csharp
configuration.UseNotificationPublisher<ParallelNotificationPublisher>();
```

`ParallelNotificationPublisher` starts every handler and waits for all of them. The returned task then faults with an `AggregateException` that contains each failure. An `INotificationPublisher` already registered in the service collection is left in place, and `UseNotificationPublisher` does not replace it.

Implement `INotificationPublisher` to supply your own strategy. Each `NotificationHandlerExecutor` exposes `HandlerType` and `Handle`.

## Streams

A stream request has exactly one handler and returns `IAsyncEnumerable<T>`.

```csharp
public sealed record ListUsers(int PageSize) : IStreamRequest<User>;

public sealed class ListUsersHandler(IUserStore users) : IStreamRequestHandler<ListUsers, User>
{
    public async IAsyncEnumerable<User> Handle(
        ListUsers request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var user in users.ListAsync(request.PageSize, cancellationToken))
            yield return user;
    }
}
```

```csharp
await foreach (var user in mediator.CreateStream(new ListUsers(50), cancellationToken))
{
    // ...
}
```

The token passed to `CreateStream` is linked with the token used while enumerating. `CreateStream(object)` does the same for a runtime type that implements exactly one `IStreamRequest<TResponse>`. A missing handler throws `HandlerNotFoundException` before the first item is pulled.

Wrap a stream with `IStreamPipelineBehavior<TRequest, TResponse>`. Register an open behavior with `AddOpenStreamBehavior`. The first behavior added is the outermost.

## Pipeline

`IPipelineBehavior<TRequest, TResponse>` wraps a request handler. Call `next` to continue. Return without calling `next` to short-circuit.

```csharp
public sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        logger.LogInformation("Handling {Request}", typeof(TRequest).Name);
        var response = await next();
        logger.LogInformation("Handled {Request}", typeof(TRequest).Name);
        return response;
    }
}
```

```csharp
configuration.AddOpenBehavior(typeof(LoggingBehavior<,>));
```

Behaviors run outside-in. The first one added is the outermost:

1. Open behaviors added with `AddOpenBehavior`, in the order they were added.
2. Closed behaviors found by assembly scanning, in discovery order.
3. Pre-processors, then the handler, then post-processors.
4. Exception handlers sit immediately around the handler, inside the post-processors. A recovered response is visible to post-processors.

A behavior registered on `IServiceCollection` before `AddLeapMediator` runs further outside this list. A behavior registered after `AddLeapMediator` runs closer to the handler than the built-in processor behaviors.

An open behavior whose generic constraints do not match the request is skipped. Constrain a behavior to a marker interface when it should run for some requests only:

```csharp
public interface IValidated;

public sealed class ValidationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull, IValidated
{
    public Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        // validate, then continue
        return next();
    }
}
```

Open generic behaviors are not discovered by scanning. Add them with `AddOpenBehavior` so their order is explicit. A closed behavior such as `IPipelineBehavior<GetUser, User>` is discovered when its assembly is scanned.

## Pre-processors and post-processors

Use a processor when you do not need to replace the response or skip the handler.

```csharp
public sealed class AuditPreProcessor<TRequest>(IAuditLog audit) : IRequestPreProcessor<TRequest>
    where TRequest : notnull
{
    public Task Process(TRequest request, CancellationToken cancellationToken)
        => audit.RecordAsync(request, cancellationToken);
}
```

```csharp
configuration.AddOpenRequestPreProcessor(typeof(AuditPreProcessor<>));
```

`IRequestPostProcessor<TRequest, TResponse>` runs after the handler returns. A closed processor in a scanned assembly is registered automatically. Open processors are added with `AddOpenRequestPreProcessor` and `AddOpenRequestPostProcessor`.

## Exception handlers

`IRequestExceptionHandler<TRequest, TResponse>` can turn a handler exception into a response. Handlers run in registration order. The first result that is handled stops the chain. Return `ExceptionHandlerResult<TResponse>.Unhandled` to let the next handler try. If none handle it, the exception continues.

`RequestExceptionHandler<TRequest, TResponse, TException>` runs only for one exception type:

```csharp
public sealed class MissingUserHandler : RequestExceptionHandler<GetUser, User, UserNotFoundException>
{
    protected override Task<ExceptionHandlerResult<User>> HandleException(
        GetUser request,
        UserNotFoundException exception,
        CancellationToken cancellationToken)
        => Task.FromResult(Handled(User.Empty));
}
```

A cancellation that was actually requested is not passed to exception handlers. Register an open handler with `AddOpenRequestExceptionHandler`.

## Registration

Pass one type from a project. Every handler, notification handler, stream handler, closed behavior, and processor in that assembly is registered:

```csharp
services.AddLeapMediator(typeof(CreateUserHandler));
```

Handlers that live in more than one project need one marker type from each assembly:

```csharp
services.AddLeapMediator(typeof(CreateUserHandler), typeof(PlaceOrderHandler));
```

The same scan is available from an assembly, or from the configuration overload when you also add behaviors:

```csharp
services.AddLeapMediator(typeof(CreateUserHandler).Assembly);

services.AddLeapMediator(configuration =>
{
    configuration.RegisterServicesFromAssemblyContaining<CreateUserHandler>();
    configuration.RegisterServicesFromAssembly(
        typeof(CreateUserHandler).Assembly,
        type => type.Namespace?.StartsWith("MyApp.Users") == true);
    configuration.AddOpenBehavior(typeof(LoggingBehavior<,>));
});
```

Scanning registers concrete classes that implement:

| Interface | How many |
| --- | --- |
| `IRequestHandler<TRequest, TResponse>` | One |
| `IStreamRequestHandler<TRequest, TResponse>` | One |
| `INotificationHandler<TNotification>` | Many |
| `IPipelineBehavior<TRequest, TResponse>` | Many, closed types only |
| `IStreamPipelineBehavior<TRequest, TResponse>` | Many, closed types only |
| `IRequestPreProcessor<TRequest>` | Many |
| `IRequestPostProcessor<TRequest, TResponse>` | Many |
| `IRequestExceptionHandler<TRequest, TResponse>` | Many |

The class needs a public constructor. Abstract classes are ignored. Internal handlers in the scanned assembly are included. Two handlers for the same request or stream throw `DuplicateHandlerRegistrationException` during `AddLeapMediator`. The same condition throws again at `Send` or `CreateStream` if the duplicates were registered by hand.

You can register handlers yourself and skip scanning:

```csharp
services.AddTransient<IRequestHandler<GetUser, User>, GetUserHandler>();
services.AddTransient<INotificationHandler<UserRenamed>, AuditRenameHandler>();
services.AddLeapMediator();
```

`Send` uses the runtime type of the request object. A handler registered for a base request type is not selected when the object is a derived type. Register the handler for the type you send.

## Lifetime

`Lifetime` applies to the mediator, scanned handlers, processors, and open behaviors. It defaults to `ServiceLifetime.Transient`.

Set `ServiceLifetime.Scoped` when a handler depends on a scoped service such as a database context, and resolve `IMediator` from that scope:

```csharp
services.AddLeapMediator(configuration =>
{
    configuration.Lifetime = ServiceLifetime.Scoped;
    configuration.RegisterServicesFromAssemblyContaining<CreateUserHandler>();
});
```

```csharp
await using var scope = provider.CreateAsyncScope();
var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
await mediator.Send(new RenameUser(id, "Ada"));
```

The notification publisher is a singleton. Register your own `INotificationPublisher` before `AddLeapMediator` when that publisher needs a different lifetime.

## Failures

| Situation | Exception |
| --- | --- |
| No handler for a request or stream | `HandlerNotFoundException` |
| Two handlers for one request or stream | `DuplicateHandlerRegistrationException` |
| `Send(object)` or `CreateStream(object)` for a type that implements the message interface more than once, or not at all | `ArgumentException` |
| `Publish(object)` for a type that does not implement `INotification` | `ArgumentException` |
| `AddLeapMediator` called twice | `InvalidOperationException` |
| Scanned handler has no public constructor | `InvalidOperationException` |
