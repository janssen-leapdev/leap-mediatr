using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Leap.Mediatr;

/// <summary>Registers <see cref="IMediator"/> and the handlers it routes to.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the mediator and scans <paramref name="assemblies"/> for handlers, processors, and closed pipeline behaviors.
    /// </summary>
    public static IServiceCollection AddLeapMediator(this IServiceCollection services, params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(assemblies);
        return services.AddLeapMediator(configuration => configuration.RegisterServicesFromAssemblies(assemblies));
    }

    /// <summary>
    /// Registers the mediator and scans the whole assembly that contains <paramref name="markerType"/>.
    /// Pass one type from each project whose handlers should be included.
    /// </summary>
    public static IServiceCollection AddLeapMediator(
        this IServiceCollection services,
        Type markerType,
        params Type[] additionalMarkerTypes)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(markerType);
        ArgumentNullException.ThrowIfNull(additionalMarkerTypes);

        var assemblies = new Assembly[additionalMarkerTypes.Length + 1];
        assemblies[0] = markerType.Assembly;
        for (var index = 0; index < additionalMarkerTypes.Length; index++)
        {
            var marker = additionalMarkerTypes[index];
            ArgumentNullException.ThrowIfNull(marker);
            assemblies[index + 1] = marker.Assembly;
        }

        return services.AddLeapMediator(assemblies);
    }

    /// <summary>
    /// Registers the mediator. Pipeline behaviors run in registration order: open behaviors added to
    /// <paramref name="configure"/>, then closed behaviors discovered by scanning, then the built-in
    /// pre-processor, post-processor, and exception-handler behaviors closest to the handler.
    /// The first registered behavior is the outermost.
    /// </summary>
    public static IServiceCollection AddLeapMediator(
        this IServiceCollection services,
        Action<LeapMediatorConfiguration> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        if (services.Any(descriptor => descriptor.ServiceType == typeof(IMediator)))
        {
            throw new InvalidOperationException(
                "IMediator is already registered. Call AddLeapMediator once for a service collection.");
        }

        var configuration = new LeapMediatorConfiguration();
        configure(configuration);
        ServiceRegistrar.Register(services, configuration);
        configuration.Lock();
        return services;
    }
}
