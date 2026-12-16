using Leap.Mediatr;
using Microsoft.Extensions.DependencyInjection;

namespace Leap.Mediatr.Tests.Scanning;

#region Helpers

public sealed record ScannedPing(string Message) : IRequest<string>;

public sealed class ScannedPingHandler : IRequestHandler<ScannedPing, string>
{
    public Task<string> Handle(ScannedPing request, CancellationToken cancellationToken)
        => Task.FromResult(request.Message.ToUpperInvariant());
}

public sealed record ScannedRename(string Name) : IRequest;

public sealed class ScannedRenameHandler : IRequestHandler<ScannedRename>
{
    public Task Handle(ScannedRename request, CancellationToken cancellationToken) => Task.CompletedTask;
}

internal sealed record InternalPing(string Message) : IRequest<string>;

internal sealed class InternalPingHandler : IRequestHandler<InternalPing, string>
{
    public Task<string> Handle(InternalPing request, CancellationToken cancellationToken)
        => Task.FromResult(request.Message);
}

#endregion
