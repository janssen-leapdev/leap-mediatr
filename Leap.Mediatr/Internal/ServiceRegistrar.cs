using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;

namespace Leap.Mediatr;

internal static class ServiceRegistrar
{
    private static readonly Type[] SingleHandlerInterfaces =
    [
        typeof(IRequestHandler<,>),
        typeof(IStreamRequestHandler<,>)
    ];

    private static readonly Type[] HandlerInterfaces =
    [
        typeof(IRequestHandler<,>),
        typeof(IStreamRequestHandler<,>),
        typeof(INotificationHandler<>),
        typeof(IRequestPreProcessor<>),
        typeof(IRequestPostProcessor<,>),
        typeof(IRequestExceptionHandler<,>),
        typeof(IPipelineBehavior<,>),
        typeof(IStreamPipelineBehavior<,>)
    ];

    public static void Register(IServiceCollection services, LeapMediatorConfiguration configuration)
    {
        ValidatePublisher(configuration.NotificationPublisherType);

        var registrations = Scan(configuration);
        EnsureSingleHandler(registrations);

        var lifetime = configuration.Lifetime;

        // Open registrations are outermost. Scanned closed behaviors follow them.
        // Built-in processor behaviors are registered last so they sit closest to the handler.
        RegisterOpen(services, typeof(IPipelineBehavior<,>), configuration.OpenBehaviors, lifetime);
        RegisterOpen(services, typeof(IStreamPipelineBehavior<,>), configuration.OpenStreamBehaviors, lifetime);
        RegisterOpen(services, typeof(IRequestPreProcessor<>), configuration.OpenPreProcessors, lifetime);
        RegisterOpen(services, typeof(IRequestPostProcessor<,>), configuration.OpenPostProcessors, lifetime);
        RegisterOpen(services, typeof(IRequestExceptionHandler<,>), configuration.OpenExceptionHandlers, lifetime);

        foreach (var registration in registrations)
            services.Add(new ServiceDescriptor(registration.ServiceType, registration.ImplementationType, lifetime));

        services.Add(new ServiceDescriptor(typeof(IPipelineBehavior<,>), typeof(RequestPreProcessorBehavior<,>), lifetime));
        services.Add(new ServiceDescriptor(typeof(IPipelineBehavior<,>), typeof(RequestPostProcessorBehavior<,>), lifetime));
        services.Add(new ServiceDescriptor(typeof(IPipelineBehavior<,>), typeof(RequestExceptionHandlerBehavior<,>), lifetime));

        TryAdd(services, new ServiceDescriptor(typeof(INotificationPublisher), configuration.NotificationPublisherType, ServiceLifetime.Singleton));
        services.Add(new ServiceDescriptor(typeof(IMediator), typeof(Mediator), lifetime));
        TryAdd(services, new ServiceDescriptor(typeof(ISender), static provider => provider.GetRequiredService<IMediator>(), lifetime));
        TryAdd(services, new ServiceDescriptor(typeof(IPublisher), static provider => provider.GetRequiredService<IMediator>(), lifetime));
    }

    private static void TryAdd(IServiceCollection services, ServiceDescriptor descriptor)
    {
        foreach (var existing in services)
        {
            if (existing.ServiceType == descriptor.ServiceType)
                return;
        }

        services.Add(descriptor);
    }

    private static void RegisterOpen(IServiceCollection services, Type serviceType, IReadOnlyList<Type> implementations, ServiceLifetime lifetime)
    {
        foreach (var implementation in implementations)
            services.Add(new ServiceDescriptor(serviceType, implementation, lifetime));
    }

    private static List<Registration> Scan(LeapMediatorConfiguration configuration)
    {
        var registrations = new List<Registration>();
        var seen = new HashSet<(Type ServiceType, Type ImplementationType)>();

        foreach (var assemblyRegistration in configuration.Assemblies)
        {
            foreach (var type in GetLoadableTypes(assemblyRegistration.Assembly))
            {
                if (assemblyRegistration.Include is not null && !assemblyRegistration.Include(type))
                    continue;

                if (!IsConcrete(type) || type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
                    continue;

                var matched = false;
                foreach (var serviceType in type.GetInterfaces())
                {
                    if (!serviceType.IsGenericType || serviceType.ContainsGenericParameters)
                        continue;

                    var definition = serviceType.GetGenericTypeDefinition();
                    if (!IsHandlerInterface(definition))
                        continue;

                    matched = true;
                    if (seen.Add((serviceType, type)))
                        registrations.Add(new Registration(serviceType, type));
                }

                if (matched && type.GetConstructors().Length == 0)
                {
                    throw new InvalidOperationException(
                        $"{type} must declare a public constructor so the mediator can create it.");
                }
            }
        }

        return registrations;
    }

    private static void EnsureSingleHandler(List<Registration> registrations)
    {
        var duplicates = registrations
            .Where(registration => IsSingleHandler(registration.ServiceType))
            .GroupBy(registration => registration.ServiceType)
            .Where(group => group.Count() > 1)
            .Select(group => new DuplicateHandlerRegistrationException.DuplicateHandler(
                group.Key,
                group.Select(registration => registration.ImplementationType).ToArray()))
            .ToArray();

        if (duplicates.Length > 0)
            throw new DuplicateHandlerRegistrationException(duplicates);
    }

    private static bool IsSingleHandler(Type serviceType)
        => serviceType.IsGenericType && SingleHandlerInterfaces.Contains(serviceType.GetGenericTypeDefinition());

    private static bool IsHandlerInterface(Type definition)
        => HandlerInterfaces.Contains(definition);

    private static bool IsConcrete(Type type)
        => type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false, ContainsGenericParameters: false };

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            return exception.Types.OfType<Type>();
        }
    }

    private static void ValidatePublisher(Type publisherType)
    {
        if (publisherType is not { IsClass: true, IsAbstract: false } || publisherType.ContainsGenericParameters)
        {
            throw new InvalidOperationException(
                $"{publisherType} must be a concrete notification publisher type.");
        }

        if (!typeof(INotificationPublisher).IsAssignableFrom(publisherType))
        {
            throw new InvalidOperationException(
                $"{publisherType} must implement {nameof(INotificationPublisher)}.");
        }

        if (publisherType.GetConstructors().Length == 0)
        {
            throw new InvalidOperationException(
                $"{publisherType} must declare a public constructor.");
        }
    }

    private readonly record struct Registration(Type ServiceType, Type ImplementationType);
}
