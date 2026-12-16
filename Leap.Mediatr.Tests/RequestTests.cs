using Leap.Mediatr;
using Microsoft.Extensions.DependencyInjection;

namespace Leap.Mediatr.Tests;

public sealed class RequestTests
{
    #region Helpers

    private sealed record Ping(string Message) : IRequest<string>;

    private sealed class PingHandler : IRequestHandler<Ping, string>
    {
        public Task<string> Handle(Ping request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(request.Message.ToUpperInvariant());
        }
    }

    private sealed class OtherPingHandler : IRequestHandler<Ping, string>
    {
        public Task<string> Handle(Ping request, CancellationToken cancellationToken) => Task.FromResult("other");
    }

    private readonly record struct Increment(int Amount) : IRequest<int>;

    private sealed class IncrementHandler : IRequestHandler<Increment, int>
    {
        public Task<int> Handle(Increment request, CancellationToken cancellationToken) => Task.FromResult(request.Amount + 1);
    }

    private sealed record Rename(string Name) : IRequest;

    private sealed class RenameHandler : IRequestHandler<Rename>
    {
        public Task Handle(Rename request, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class Ambiguous : IRequest<string>, IRequest<int>;

    private sealed class ScopeMarker
    {
        public Guid Id { get; } = Guid.NewGuid();
    }

    private sealed record ScopeProbe : IRequest<Guid>;

    private sealed class ScopeHandler(ScopeMarker marker) : IRequestHandler<ScopeProbe, Guid>
    {
        public Task<Guid> Handle(ScopeProbe request, CancellationToken cancellationToken) => Task.FromResult(marker.Id);
    }

    #endregion

    #region Tests

    [Fact]
    public async Task Send_returns_the_handler_response()
    {
        // Arrange
        await using var provider = Host.Build(services =>
            services.AddTransient<IRequestHandler<Ping, string>, PingHandler>());
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var response = await mediator.Send(new Ping("hello"));

        // Assert
        Assert.Equal("HELLO", response);
    }

    [Fact]
    public async Task Send_accepts_a_request_struct()
    {
        // Arrange
        await using var provider = Host.Build(services =>
            services.AddTransient<IRequestHandler<Increment, int>, IncrementHandler>());
        var sender = provider.GetRequiredService<ISender>();

        // Act
        var response = await sender.Send(new Increment(41));

        // Assert
        Assert.Equal(42, response);
    }

    [Fact]
    public async Task Send_command_registered_by_its_void_handler_interface_returns_unit()
    {
        // Arrange
        await using var provider = Host.Build(services =>
            services.AddTransient<IRequestHandler<Rename>, RenameHandler>());
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var response = await mediator.Send(new Rename("ada"));

        // Assert
        Assert.Equal(Unit.Value, response);
    }

    [Fact]
    public async Task Send_object_uses_the_runtime_request_type()
    {
        // Arrange
        await using var provider = Host.Build(services =>
            services.AddTransient<IRequestHandler<Ping, string>, PingHandler>());
        var mediator = provider.GetRequiredService<IMediator>();
        object request = new Ping("runtime");

        // Act
        var response = await mediator.Send(request);

        // Assert
        Assert.Equal("RUNTIME", response);
    }

    [Fact]
    public async Task Send_object_boxes_unit_for_a_command()
    {
        // Arrange
        await using var provider = Host.Build(services =>
            services.AddTransient<IRequestHandler<Rename, Unit>, RenameHandler>());
        var mediator = provider.GetRequiredService<IMediator>();
        object request = new Rename("ada");

        // Act
        var response = await mediator.Send(request);

        // Assert
        Assert.Equal(Unit.Value, response);
    }

    [Fact]
    public async Task Send_passes_the_cancellation_token_to_the_handler()
    {
        // Arrange
        await using var provider = Host.Build(services =>
            services.AddTransient<IRequestHandler<Ping, string>, PingHandler>());
        var mediator = provider.GetRequiredService<IMediator>();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        // Act
        var send = () => mediator.Send(new Ping("hello"), cancellation.Token);

        // Assert
        await Assert.ThrowsAsync<OperationCanceledException>(send);
    }

    [Fact]
    public async Task Send_throws_when_no_handler_is_registered()
    {
        // Arrange
        await using var provider = Host.Build();
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var send = () => mediator.Send(new Ping("hello"));

        // Assert
        var exception = await Assert.ThrowsAsync<HandlerNotFoundException>(send);
        Assert.Equal(typeof(Ping), exception.RequestType);
    }

    [Fact]
    public async Task Send_throws_when_two_handlers_are_registered()
    {
        // Arrange
        await using var provider = Host.Build(services =>
        {
            services.AddTransient<IRequestHandler<Ping, string>, PingHandler>();
            services.AddTransient<IRequestHandler<Ping, string>, OtherPingHandler>();
        });
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var send = () => mediator.Send(new Ping("hello"));

        // Assert
        var exception = await Assert.ThrowsAsync<DuplicateHandlerRegistrationException>(send);
        Assert.Contains(typeof(PingHandler), exception.Duplicates[0].Implementations);
        Assert.Contains(typeof(OtherPingHandler), exception.Duplicates[0].Implementations);
    }

    [Fact]
    public async Task Send_object_rejects_a_type_that_is_not_a_request()
    {
        // Arrange
        await using var provider = Host.Build();
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var send = () => mediator.Send(new object());

        // Assert
        var exception = await Assert.ThrowsAsync<ArgumentException>(send);
        Assert.Contains(nameof(IRequest), exception.Message);
    }

    [Fact]
    public async Task Send_object_rejects_a_request_with_multiple_response_types()
    {
        // Arrange
        await using var provider = Host.Build();
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var send = () => mediator.Send(new Ambiguous());

        // Assert
        var exception = await Assert.ThrowsAsync<ArgumentException>(send);
        Assert.Contains("more than one", exception.Message);
    }

    [Fact]
    public async Task Send_rejects_null()
    {
        // Arrange
        await using var provider = Host.Build();
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var sendRequest = () => mediator.Send<string>(null!);
        var sendObject = () => mediator.Send((object)null!);

        // Assert
        await Assert.ThrowsAsync<ArgumentNullException>(sendRequest);
        await Assert.ThrowsAsync<ArgumentNullException>(sendObject);
    }

    [Fact]
    public async Task Scoped_handler_uses_the_scope_it_was_resolved_from()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddScoped<ScopeMarker>();
        services.AddScoped<IRequestHandler<ScopeProbe, Guid>, ScopeHandler>();
        services.AddLeapMediator(configuration => configuration.Lifetime = ServiceLifetime.Scoped);
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var first = provider.CreateAsyncScope();
        await using var second = provider.CreateAsyncScope();
        var firstMediator = first.ServiceProvider.GetRequiredService<IMediator>();
        var again = first.ServiceProvider.GetRequiredService<ISender>();
        var secondMediator = second.ServiceProvider.GetRequiredService<IMediator>();

        // Act
        var firstId = await firstMediator.Send(new ScopeProbe());
        var sameScope = await again.Send(new ScopeProbe());
        var otherScope = await secondMediator.Send(new ScopeProbe());

        // Assert
        Assert.Same(firstMediator, again);
        Assert.Same(firstMediator, first.ServiceProvider.GetRequiredService<IPublisher>());
        Assert.Equal(firstId, sameScope);
        Assert.NotEqual(firstId, otherScope);
        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IMediator>());
    }

    #endregion
}
