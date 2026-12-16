using Leap.Mediatr;

namespace Leap.Mediatr.Tests.InvalidHandlers;

#region Helpers

public sealed record PrivateRequest : IRequest<string>;

public sealed class PrivateCtorHandler : IRequestHandler<PrivateRequest, string>
{
    private PrivateCtorHandler()
    {
    }

    public Task<string> Handle(PrivateRequest request, CancellationToken cancellationToken) => Task.FromResult("hidden");
}

public sealed record AbstractRequest : IRequest<string>;

public abstract class AbstractHandler : IRequestHandler<AbstractRequest, string>
{
    public abstract Task<string> Handle(AbstractRequest request, CancellationToken cancellationToken);
}

#endregion
