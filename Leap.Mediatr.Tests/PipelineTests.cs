using Leap.Mediatr;
using Leap.Mediatr.Tests.Ordering;
using Microsoft.Extensions.DependencyInjection;

namespace Leap.Mediatr.Tests;

public sealed class PipelineTests
{
    #region Helpers

    private sealed record Ping(string Message) : IRequest<string>;

    private sealed class PingHandler : IRequestHandler<Ping, string>
    {
        public Task<string> Handle(Ping request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(request.Message);
        }
    }

    private sealed class TracingPingHandler(Trace trace) : IRequestHandler<Ping, string>
    {
        public Task<string> Handle(Ping request, CancellationToken cancellationToken)
        {
            trace.Entries.Add("handler");
            return Task.FromResult(request.Message);
        }
    }

    private sealed class StopBehavior : IPipelineBehavior<Ping, string>
    {
        public Task<string> Handle(Ping request, RequestHandlerDelegate<string> next, CancellationToken cancellationToken)
        {
            if (request.Message == "stop")
                return Task.FromResult("stopped");

            return next();
        }
    }

    private interface IValidated;

    private sealed record PlainPing : IRequest<string>;

    private sealed record ValidatedPing : IRequest<string>, IValidated;

    private sealed class PlainHandler(Trace trace) : IRequestHandler<PlainPing, string>
    {
        public Task<string> Handle(PlainPing request, CancellationToken cancellationToken)
        {
            trace.Entries.Add("plain");
            return Task.FromResult("plain");
        }
    }

    private sealed class ValidatedHandler(Trace trace) : IRequestHandler<ValidatedPing, string>
    {
        public Task<string> Handle(ValidatedPing request, CancellationToken cancellationToken)
        {
            trace.Entries.Add("checked");
            return Task.FromResult("checked");
        }
    }

    private sealed class ValidationBehavior<TRequest, TResponse>(Trace trace) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull, IValidated
    {
        public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            trace.Entries.Add("validated");
            return next();
        }
    }

    private sealed class AuditProcessor<TRequest>(Trace trace) : IRequestPreProcessor<TRequest>
        where TRequest : notnull
    {
        public Task Process(TRequest request, CancellationToken cancellationToken)
        {
            trace.Entries.Add("audit");
            return Task.CompletedTask;
        }
    }

    private sealed record Failing : IRequest<string>;

    private sealed class Boom : Exception
    {
        public Boom() : base("boom") { }
    }

    private sealed class FailingHandler : IRequestHandler<Failing, string>
    {
        public Task<string> Handle(Failing request, CancellationToken cancellationToken) => throw new Boom();
    }

    private sealed class MarkPreProcessor(Trace trace) : IRequestPreProcessor<Failing>
    {
        public Task Process(Failing request, CancellationToken cancellationToken)
        {
            trace.Entries.Add("pre");
            return Task.CompletedTask;
        }
    }

    private sealed class CapturePostProcessor(Trace trace) : IRequestPostProcessor<Failing, string>
    {
        public Task Process(Failing request, string response, CancellationToken cancellationToken)
        {
            trace.Entries.Add(response);
            return Task.CompletedTask;
        }
    }

    private sealed class SkipHandler(Trace trace) : IRequestExceptionHandler<Failing, string>
    {
        public Task<ExceptionHandlerResult<string>> Handle(Failing request, Exception exception, CancellationToken cancellationToken)
        {
            trace.Entries.Add("first");
            return Task.FromResult(ExceptionHandlerResult<string>.Unhandled);
        }
    }

    private sealed class RecoverHandler(Trace trace) : IRequestExceptionHandler<Failing, string>
    {
        public Task<ExceptionHandlerResult<string>> Handle(Failing request, Exception exception, CancellationToken cancellationToken)
        {
            trace.Entries.Add("second");
            return Task.FromResult(ExceptionHandlerResult<string>.For("safe"));
        }
    }

    private sealed class UnusedHandler(Trace trace) : IRequestExceptionHandler<Failing, string>
    {
        public Task<ExceptionHandlerResult<string>> Handle(Failing request, Exception exception, CancellationToken cancellationToken)
        {
            trace.Entries.Add("third");
            return Task.FromResult(ExceptionHandlerResult<string>.For("unused"));
        }
    }

    private sealed class SwallowHandler : IRequestExceptionHandler<Ping, string>
    {
        public Task<ExceptionHandlerResult<string>> Handle(Ping request, Exception exception, CancellationToken cancellationToken)
            => Task.FromResult(ExceptionHandlerResult<string>.For("swallowed"));
    }

    private sealed class BoomHandler : RequestExceptionHandler<Failing, string, Boom>
    {
        protected override Task<ExceptionHandlerResult<string>> HandleException(
            Failing request,
            Boom exception,
            CancellationToken cancellationToken)
            => Task.FromResult(Handled("recovered"));
    }

    #endregion

    #region Tests

    [Fact]
    public async Task Behaviors_run_outside_in_and_processors_sit_next_to_the_handler()
    {
        // Arrange
        var trace = new Trace();
        await using var provider = Host.Build(
            services => services.AddSingleton(trace),
            configuration =>
            {
                configuration.AddOpenBehavior(typeof(OuterBehavior<,>));
                configuration.AddOpenBehavior(typeof(InnerBehavior<,>));
                configuration.RegisterServicesFromAssembly(
                    typeof(OrderHandler).Assembly,
                    type => type.Namespace == typeof(OrderHandler).Namespace);
            });
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var response = await mediator.Send(new OrderRequest("ok"));

        // Assert
        Assert.Equal("ok", response);
        Assert.Equal(
            ["outer-before", "inner-before", "closed-before", "pre", "handler", "post", "closed-after", "inner-after", "outer-after"],
            trace.Entries);
    }

    [Fact]
    public async Task Behavior_can_replace_the_response_and_skip_the_handler()
    {
        // Arrange
        var trace = new Trace();
        await using var provider = Host.Build(services =>
        {
            services.AddSingleton(trace);
            services.AddTransient<IRequestHandler<Ping, string>, TracingPingHandler>();
            services.AddTransient<IPipelineBehavior<Ping, string>, StopBehavior>();
        });
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var response = await mediator.Send(new Ping("stop"));

        // Assert
        Assert.Equal("stopped", response);
        Assert.Empty(trace.Entries);
    }

    [Fact]
    public async Task Constrained_behavior_runs_only_for_matching_requests()
    {
        // Arrange
        var trace = new Trace();
        await using var provider = Host.Build(
            services =>
            {
                services.AddSingleton(trace);
                services.AddTransient<IRequestHandler<PlainPing, string>, PlainHandler>();
                services.AddTransient<IRequestHandler<ValidatedPing, string>, ValidatedHandler>();
            },
            configuration => configuration.AddOpenBehavior(typeof(ValidationBehavior<,>)));
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        await mediator.Send(new PlainPing());
        await mediator.Send(new ValidatedPing());

        // Assert
        Assert.Equal(["plain", "validated", "checked"], trace.Entries);
    }

    [Fact]
    public async Task Open_pre_processor_runs_for_every_request()
    {
        // Arrange
        var trace = new Trace();
        await using var provider = Host.Build(
            services =>
            {
                services.AddSingleton(trace);
                services.AddTransient<IRequestHandler<Ping, string>, TracingPingHandler>();
            },
            configuration => configuration.AddOpenRequestPreProcessor(typeof(AuditProcessor<>)));
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        await mediator.Send(new Ping("go"));

        // Assert
        Assert.Equal(["audit", "handler"], trace.Entries);
    }

    [Fact]
    public async Task Exception_handler_can_recover_and_post_processors_see_the_response()
    {
        // Arrange
        var trace = new Trace();
        await using var provider = Host.Build(services =>
        {
            services.AddSingleton(trace);
            services.AddTransient<IRequestHandler<Failing, string>, FailingHandler>();
            services.AddTransient<IRequestPreProcessor<Failing>, MarkPreProcessor>();
            services.AddTransient<IRequestExceptionHandler<Failing, string>, SkipHandler>();
            services.AddTransient<IRequestExceptionHandler<Failing, string>, RecoverHandler>();
            services.AddTransient<IRequestExceptionHandler<Failing, string>, UnusedHandler>();
            services.AddTransient<IRequestPostProcessor<Failing, string>, CapturePostProcessor>();
        });
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var response = await mediator.Send(new Failing());

        // Assert
        Assert.Equal("safe", response);
        Assert.Equal(["pre", "first", "second", "safe"], trace.Entries);
    }

    [Fact]
    public async Task Unhandled_exception_skips_post_processors()
    {
        // Arrange
        var trace = new Trace();
        await using var provider = Host.Build(services =>
        {
            services.AddSingleton(trace);
            services.AddTransient<IRequestHandler<Failing, string>, FailingHandler>();
            services.AddTransient<IRequestPreProcessor<Failing>, MarkPreProcessor>();
            services.AddTransient<IRequestPostProcessor<Failing, string>, CapturePostProcessor>();
        });
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var send = () => mediator.Send(new Failing());

        // Assert
        var exception = await Assert.ThrowsAsync<Boom>(send);
        Assert.Equal("boom", exception.Message);
        Assert.Equal(["pre"], trace.Entries);
    }

    [Fact]
    public async Task Cancellation_is_not_recovered_by_an_exception_handler()
    {
        // Arrange
        await using var provider = Host.Build(services =>
        {
            services.AddTransient<IRequestHandler<Ping, string>, PingHandler>();
            services.AddTransient<IRequestExceptionHandler<Ping, string>, SwallowHandler>();
        });
        var mediator = provider.GetRequiredService<IMediator>();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        // Act
        var send = () => mediator.Send(new Ping("go"), cancellation.Token);

        // Assert
        await Assert.ThrowsAsync<OperationCanceledException>(send);
    }

    [Fact]
    public async Task Typed_exception_handler_recovers_only_its_exception()
    {
        // Arrange
        await using var provider = Host.Build(services =>
        {
            services.AddTransient<IRequestHandler<Failing, string>, FailingHandler>();
            services.AddTransient<IRequestExceptionHandler<Failing, string>, BoomHandler>();
        });
        var mediator = provider.GetRequiredService<IMediator>();

        // Act
        var response = await mediator.Send(new Failing());

        // Assert
        Assert.Equal("recovered", response);
    }

    #endregion
}
