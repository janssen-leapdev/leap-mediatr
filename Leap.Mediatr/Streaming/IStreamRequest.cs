namespace Leap.Mediatr;

/// <summary>
/// A message that is handled by exactly one handler and produces a stream of responses.
/// </summary>
/// <typeparam name="TResponse">The type of each item in the stream.</typeparam>
public interface IStreamRequest<out TResponse>;
