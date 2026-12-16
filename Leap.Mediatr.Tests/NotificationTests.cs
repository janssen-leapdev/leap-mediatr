using Leap.Mediatr;
using Microsoft.Extensions.DependencyInjection;

namespace Leap.Mediatr.Tests;

public sealed class NotificationTests
{
    #region Helpers

    private sealed record Pinged(string Name) : INotification;

    private sealed class FirstHandler(Trace trace) : INotificationHandler<Pinged>
    {
        public Task Handle(Pinged notification, CancellationToken cancellationToken)
        {
            trace.Entries.Add($"first:{notification.Name}");
            return Task.CompletedTask;
        }
    }

    private sealed class SecondHandler(Trace trace) : INotificationHandler<Pinged>
    {
        public async Task Handle(Pinged notification, CancellationToken cancellationToken)
        {
            await Task.Yield();
            trace.Entries.Add($"second:{notification.Name}");
        }
    }

    private sealed class ThrowingHandler : INotificationHandler<Pinged>
    {
        public Task Handle(Pinged notification, CancellationToken cancellationToken)
            => throw new InvalidOperationException("failed");
    }

    private abstract record AppNotification : INotification;

    private sealed record UserCreated(string Name) : AppNotification;

    private sealed class BaseHandler(Trace trace) : INotificationHandler<AppNotification>
    {
        public Task Handle(AppNotification notification, CancellationToken cancellationToken)
        {
            var created = Assert.IsType<UserCreated>(notification);
            trace.Entries.Add($"base:{created.Name}");
            return Task.CompletedTask;
        }
    }

    private sealed class DerivedHandler(Trace trace) : INotificationHandler<UserCreated>
    {
        public Task Handle(UserCreated notification, CancellationToken cancellationToken)
        {
            trace.Entries.Add($"derived:{notification.Name}");
            return Task.CompletedTask;
        }
    }

    private sealed record Wave : INotification;

    private sealed class Gate
    {
        public TaskCompletionSource FirstEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource SecondEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class WaitingHandler(Gate gate) : INotificationHandler<Wave>
    {
        public async Task Handle(Wave notification, CancellationToken cancellationToken)
        {
            gate.FirstEntered.TrySetResult();
            await gate.Release.Task;
            throw new InvalidOperationException("first failed");
        }
    }

    private sealed class FailingHandler(Gate gate) : INotificationHandler<Wave>
    {
        public async Task Handle(Wave notification, CancellationToken cancellationToken)
        {
            gate.SecondEntered.TrySetResult();
            await gate.Release.Task;
            throw new InvalidOperationException("second failed");
        }
    }

    private sealed class RecordingPublisher : INotificationPublisher
    {
        public List<Type> HandlerTypes { get; } = [];

        public async Task Publish(
            IEnumerable<NotificationHandlerExecutor> handlers,
            INotification notification,
            CancellationToken cancellationToken)
        {
            foreach (var handler in handlers)
            {
                HandlerTypes.Add(handler.HandlerType);
                await handler.Handle(notification, cancellationToken);
            }
        }
    }

    #endregion

    #region Tests

    [Fact]
    public async Task Publish_invokes_every_handler_in_registration_order()
    {
        // Arrange
        var trace = new Trace();
        await using var provider = Host.Build(services =>
        {
            services.AddSingleton(trace);
            services.AddTransient<INotificationHandler<Pinged>, FirstHandler>();
            services.AddTransient<INotificationHandler<Pinged>, SecondHandler>();
        });
        var publisher = provider.GetRequiredService<IPublisher>();

        // Act
        await publisher.Publish(new Pinged("ada"));

        // Assert
        Assert.Equal(["first:ada", "second:ada"], trace.Entries);
    }

    [Fact]
    public async Task Publish_stops_when_a_handler_throws()
    {
        // Arrange
        var trace = new Trace();
        await using var provider = Host.Build(services =>
        {
            services.AddSingleton(trace);
            services.AddTransient<INotificationHandler<Pinged>, ThrowingHandler>();
            services.AddTransient<INotificationHandler<Pinged>, SecondHandler>();
        });
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var publish = () => mediator.Publish(new Pinged("ada"));

        // Assert
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(publish);
        Assert.Equal("failed", exception.Message);
        Assert.Empty(trace.Entries);
    }

    [Fact]
    public async Task Publish_with_no_handlers_completes()
    {
        // Arrange
        await using var provider = Host.Build();
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var publish = mediator.Publish(new Pinged("nobody"));

        // Assert
        await publish;
    }

    [Fact]
    public async Task Publish_uses_the_compile_time_type_and_object_publish_uses_the_runtime_type()
    {
        // Arrange
        var trace = new Trace();
        await using var provider = Host.Build(services =>
        {
            services.AddSingleton(trace);
            services.AddTransient<INotificationHandler<AppNotification>, BaseHandler>();
            services.AddTransient<INotificationHandler<UserCreated>, DerivedHandler>();
        });
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        await mediator.Publish<AppNotification>(new UserCreated("ada"));
        await mediator.Publish(new UserCreated("bea"));
        await mediator.Publish((object)new UserCreated("cy"));

        // Assert
        Assert.Equal(["base:ada", "derived:bea", "derived:cy"], trace.Entries);
    }

    [Fact]
    public async Task Publish_object_rejects_a_type_that_is_not_a_notification()
    {
        // Arrange
        await using var provider = Host.Build();
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var publish = () => mediator.Publish(new object());

        // Assert
        var exception = await Assert.ThrowsAsync<ArgumentException>(publish);
        Assert.Contains(nameof(INotification), exception.Message);
    }

    [Fact]
    public async Task Parallel_publisher_runs_handlers_concurrently_and_aggregates_failures()
    {
        // Arrange
        var gate = new Gate();
        await using var provider = Host.Build(
            services =>
            {
                services.AddSingleton(gate);
                services.AddSingleton<INotificationPublisher, ParallelNotificationPublisher>();
                services.AddTransient<INotificationHandler<Wave>, WaitingHandler>();
                services.AddTransient<INotificationHandler<Wave>, FailingHandler>();
            });
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var publish = mediator.Publish(new Wave());
        await Task.WhenAll(gate.FirstEntered.Task, gate.SecondEntered.Task).WaitAsync(TimeSpan.FromSeconds(5));
        gate.Release.TrySetResult();

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => publish);
        var failures = publish.Exception!.Flatten().InnerExceptions;
        Assert.Equal(2, failures.Count);
        Assert.Contains(failures, failure => failure.Message == "first failed");
        Assert.Contains(failures, failure => failure.Message == "second failed");
    }

    [Fact]
    public async Task Custom_publisher_receives_the_handler_type()
    {
        // Arrange
        var publisher = new RecordingPublisher();
        var trace = new Trace();
        await using var provider = Host.Build(services =>
        {
            services.AddSingleton(trace);
            services.AddSingleton<INotificationPublisher>(publisher);
            services.AddTransient<INotificationHandler<Pinged>, FirstHandler>();
        });
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        await mediator.Publish(new Pinged("ada"));

        // Assert
        Assert.Equal([typeof(FirstHandler)], publisher.HandlerTypes);
        Assert.Equal(["first:ada"], trace.Entries);
    }

    #endregion
}
