namespace Leap.Mediatr;

/// <summary>
/// Thrown when a request or stream request is bound to more than one handler.
/// </summary>
public sealed class DuplicateHandlerRegistrationException : InvalidOperationException
{
    /// <summary>Creates an exception that lists every duplicated registration.</summary>
    public DuplicateHandlerRegistrationException(IReadOnlyList<DuplicateHandler> duplicates)
        : base(BuildMessage(duplicates))
    {
        ArgumentNullException.ThrowIfNull(duplicates);
        Duplicates = duplicates;
    }

    /// <summary>The registrations that have more than one handler.</summary>
    public IReadOnlyList<DuplicateHandler> Duplicates { get; }

    /// <summary>A handler service implemented by more than one class.</summary>
    /// <param name="ServiceType">The handler service that was registered more than once.</param>
    /// <param name="Implementations">The classes bound to that service.</param>
    public sealed record DuplicateHandler(Type ServiceType, IReadOnlyList<Type> Implementations);

    internal static DuplicateHandlerRegistrationException For(Type serviceType, IReadOnlyList<Type> implementations)
        => new([new DuplicateHandler(serviceType, implementations)]);

    private static string BuildMessage(IReadOnlyList<DuplicateHandler> duplicates)
    {
        var lines = duplicates.Select(duplicate =>
            $"{duplicate.ServiceType}: {string.Join(", ", duplicate.Implementations)}");

        return "A request or stream request must have exactly one handler."
            + Environment.NewLine
            + string.Join(Environment.NewLine, lines);
    }
}
