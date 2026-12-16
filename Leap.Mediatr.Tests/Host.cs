using Leap.Mediatr;
using Microsoft.Extensions.DependencyInjection;

namespace Leap.Mediatr.Tests;

#region Helpers

internal static class Host
{
    public static ServiceProvider Build(
        Action<IServiceCollection>? configureServices = null,
        Action<LeapMediatorConfiguration>? configureMediator = null)
    {
        var services = new ServiceCollection();
        configureServices?.Invoke(services);
        services.AddLeapMediator(configureMediator ?? (_ => { }));
        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });
    }
}

public sealed class Trace
{
    public List<string> Entries { get; } = [];
}

#endregion
