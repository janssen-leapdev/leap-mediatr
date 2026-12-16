namespace Leap.Mediatr;

/// <summary>Thrown when a request or stream request has no registered handler.</summary>
public sealed class HandlerNotFoundException : InvalidOperationException
{
    /// <summary>Creates an exception for <paramref name="requestType"/>.</summary>
    public HandlerNotFoundException(Type requestType)
        : base($"No handler is registered for request type '{requestType}'.")
    {
        ArgumentNullException.ThrowIfNull(requestType);
        RequestType = requestType;
    }

    /// <summary>The request type that has no handler.</summary>
    public Type RequestType { get; }
}
