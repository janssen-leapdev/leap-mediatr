using System.Reflection;

namespace Leap.Mediatr;

internal static class OpenGeneric
{
    public static void Ensure(Type type, Type interfaceDefinition, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(type);

        if (!type.IsGenericTypeDefinition || type.IsAbstract)
        {
            throw new ArgumentException(
                $"{type} must be a concrete open generic type.",
                parameterName);
        }

        if (type.GetGenericArguments().Length != interfaceDefinition.GetGenericArguments().Length)
        {
            throw new ArgumentException(
                $"{type} must have {interfaceDefinition.GetGenericArguments().Length} type parameter(s) to implement {interfaceDefinition}.",
                parameterName);
        }

        var implements = type.GetInterfaces().Any(candidate =>
            candidate.IsGenericType && candidate.GetGenericTypeDefinition() == interfaceDefinition);

        if (!implements)
        {
            throw new ArgumentException(
                $"{type} must implement {interfaceDefinition}.",
                parameterName);
        }

        if (type.GetConstructors().Length == 0)
        {
            throw new ArgumentException(
                $"{type} must declare a public constructor.",
                parameterName);
        }
    }
}

internal static class RequestTypeInspector
{
    public static Type GetRequestResponseType(Type requestType)
        => GetSingleResponseType(requestType, typeof(IRequest<>), "IRequest<TResponse>");

    public static Type GetStreamResponseType(Type requestType)
        => GetSingleResponseType(requestType, typeof(IStreamRequest<>), "IStreamRequest<TResponse>");

    private static Type GetSingleResponseType(Type requestType, Type openInterface, string displayName)
    {
        var responses = requestType.GetInterfaces()
            .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == openInterface)
            .Select(type => type.GetGenericArguments()[0])
            .Distinct()
            .ToArray();

        return responses.Length switch
        {
            1 => responses[0],
            0 => throw new ArgumentException($"Type '{requestType}' does not implement {displayName}."),
            _ => throw new ArgumentException(
                $"Type '{requestType}' implements more than one {displayName}. Call the generic method so the response type is explicit.")
        };
    }
}
