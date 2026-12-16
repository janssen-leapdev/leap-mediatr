using Leap.Mediatr;

namespace Leap.Mediatr.Tests.Duplicates;

#region Helpers

public sealed record DuplicatePing : IRequest<string>;

public sealed class FirstDuplicateHandler : IRequestHandler<DuplicatePing, string>
{
    public Task<string> Handle(DuplicatePing request, CancellationToken cancellationToken) => Task.FromResult("first");
}

public sealed class SecondDuplicateHandler : IRequestHandler<DuplicatePing, string>
{
    public Task<string> Handle(DuplicatePing request, CancellationToken cancellationToken) => Task.FromResult("second");
}

#endregion
