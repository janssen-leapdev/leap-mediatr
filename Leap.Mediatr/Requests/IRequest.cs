namespace Leap.Mediatr;

/// <summary>
/// A message that is handled by exactly one handler and produces a response.
/// </summary>
/// <typeparam name="TResponse">The response produced for this request.</typeparam>
public interface IRequest<out TResponse>;

/// <summary>
/// A message that is handled by exactly one handler and does not return a value.
/// </summary>
public interface IRequest : IRequest<Unit>;
