using System.Runtime.CompilerServices;
using Leap.Mediatr;
using Microsoft.Extensions.DependencyInjection;

namespace Leap.Mediatr.Tests;

public sealed class StreamTests
{
    #region Helpers

    private static async Task<List<int>> Read(IAsyncEnumerable<int> source)
    {
        var items = new List<int>();
        await foreach (var item in source)
            items.Add(item);

        return items;
    }

    private sealed record Count(int Total) : IStreamRequest<int>;

    private sealed class CountHandler : IStreamRequestHandler<Count, int>
    {
        public async IAsyncEnumerable<int> Handle(
            Count request,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            for (var value = 0; value < request.Total; value++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return value;
                await Task.Yield();
            }
        }
    }

    private sealed class EvenBehavior<TRequest, TResponse> : IStreamPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull
    {
        public async IAsyncEnumerable<TResponse> Handle(
            TRequest request,
            StreamHandlerDelegate<TResponse> next,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await foreach (var item in next().WithCancellation(cancellationToken))
            {
                if (item is int number && number % 2 == 0)
                    yield return item;
            }
        }
    }

    #endregion

    #region Tests

    [Fact]
    public async Task CreateStream_yields_handler_items()
    {
        // Arrange
        await using var provider = Host.Build(services =>
            services.AddTransient<IStreamRequestHandler<Count, int>, CountHandler>());
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var items = await Read(mediator.CreateStream(new Count(3), CancellationToken.None));

        // Assert
        Assert.Equal([0, 1, 2], items);
    }

    [Fact]
    public async Task CreateStream_object_boxes_items()
    {
        // Arrange
        await using var provider = Host.Build(services =>
            services.AddTransient<IStreamRequestHandler<Count, int>, CountHandler>());
        var sender = provider.GetRequiredService<ISender>();
        var items = new List<object?>();

        // Act
        await foreach (var item in sender.CreateStream((object)new Count(2)))
            items.Add(item);

        // Assert
        Assert.Equal(new object[] { 0, 1 }, items);
    }

    [Fact]
    public async Task Stream_behavior_can_filter_the_handler_stream()
    {
        // Arrange
        await using var provider = Host.Build(
            services => services.AddTransient<IStreamRequestHandler<Count, int>, CountHandler>(),
            configuration => configuration.AddOpenStreamBehavior(typeof(EvenBehavior<,>)));
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var items = await Read(mediator.CreateStream(new Count(5), CancellationToken.None));

        // Assert
        Assert.Equal([0, 2, 4], items);
    }

    [Fact]
    public async Task CreateStream_throws_before_enumeration_when_the_handler_is_missing()
    {
        // Arrange
        await using var provider = Host.Build();
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var create = () => mediator.CreateStream(new Count(1));

        // Assert
        var exception = Assert.Throws<HandlerNotFoundException>(create);
        Assert.Equal(typeof(Count), exception.RequestType);
    }

    [Fact]
    public async Task CreateStream_honors_a_canceled_token()
    {
        // Arrange
        await using var provider = Host.Build(services =>
            services.AddTransient<IStreamRequestHandler<Count, int>, CountHandler>());
        var mediator = provider.GetRequiredService<IMediator>();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        // Act
        var stream = mediator.CreateStream(new Count(3), cancellation.Token);

        // Assert
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await Read(stream));
    }

    [Fact]
    public async Task CreateStream_object_rejects_a_type_that_is_not_a_stream_request()
    {
        // Arrange
        await using var provider = Host.Build();
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var create = () => mediator.CreateStream(new object());

        // Assert
        var exception = Assert.Throws<ArgumentException>(create);
        Assert.Contains("IStreamRequest", exception.Message);
    }

    #endregion
}
