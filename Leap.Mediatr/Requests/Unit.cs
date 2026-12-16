namespace Leap.Mediatr;

/// <summary>
/// The response type for a request that does not return a value.
/// </summary>
public readonly struct Unit : IEquatable<Unit>
{
    /// <summary>The only value of <see cref="Unit"/>.</summary>
    public static readonly Unit Value;

    /// <summary>A completed task that returns <see cref="Value"/>.</summary>
    public static readonly Task<Unit> Task = System.Threading.Tasks.Task.FromResult(Value);

    /// <summary>Returns <see langword="true"/> for every <see cref="Unit"/> value.</summary>
    public bool Equals(Unit other) => true;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is Unit;

    /// <inheritdoc />
    public override int GetHashCode() => 0;

    /// <inheritdoc />
    public override string ToString() => "()";

    /// <summary>Returns <see langword="true"/>. Every <see cref="Unit"/> is equal.</summary>
    public static bool operator ==(Unit left, Unit right) => true;

    /// <summary>Returns <see langword="false"/>. Every <see cref="Unit"/> is equal.</summary>
    public static bool operator !=(Unit left, Unit right) => false;
}
