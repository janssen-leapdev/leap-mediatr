using Leap.Mediatr;
using Microsoft.Extensions.DependencyInjection;

namespace Leap.Mediatr.Tests.Ordering;

#region Helpers

public sealed record OrderRequest(string Message) : IRequest<string>;

public sealed class OrderHandler(Trace trace) : IRequestHandler<OrderRequest, string>
{
    public Task<string> Handle(OrderRequest request, CancellationToken cancellationToken)
    {
        trace.Entries.Add("handler");
        return Task.FromResult(request.Message);
    }
}

public sealed class ClosedBehavior(Trace trace) : IPipelineBehavior<OrderRequest, string>
{
    public async Task<string> Handle(
        OrderRequest request,
        RequestHandlerDelegate<string> next,
        CancellationToken cancellationToken)
    {
        trace.Entries.Add("closed-before");
        var response = await next();
        trace.Entries.Add("closed-after");
        return response;
    }
}

public sealed class OrderPreProcessor(Trace trace) : IRequestPreProcessor<OrderRequest>
{
    public Task Process(OrderRequest request, CancellationToken cancellationToken)
    {
        trace.Entries.Add("pre");
        return Task.CompletedTask;
    }
}

public sealed class OrderPostProcessor(Trace trace) : IRequestPostProcessor<OrderRequest, string>
{
    public Task Process(OrderRequest request, string response, CancellationToken cancellationToken)
    {
        trace.Entries.Add("post");
        return Task.CompletedTask;
    }
}

public sealed class OuterBehavior<TRequest, TResponse>(Trace trace) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        trace.Entries.Add("outer-before");
        var response = await next();
        trace.Entries.Add("outer-after");
        return response;
    }
}

public sealed class InnerBehavior<TRequest, TResponse>(Trace trace) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        trace.Entries.Add("inner-before");
        var response = await next();
        trace.Entries.Add("inner-after");
        return response;
    }
}

#endregion
