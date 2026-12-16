using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Leap.Mediatr;

/// <summary>
/// Options for <see cref="ServiceCollectionExtensions.AddLeapMediator(IServiceCollection, Action{LeapMediatorConfiguration})"/>.
/// </summary>
public sealed class LeapMediatorConfiguration
{
    private readonly List<AssemblyRegistration> _assemblies = [];
    private readonly List<Type> _openBehaviors = [];
    private readonly List<Type> _openStreamBehaviors = [];
    private readonly List<Type> _openPreProcessors = [];
    private readonly List<Type> _openPostProcessors = [];
    private readonly List<Type> _openExceptionHandlers = [];
    private bool _locked;

    /// <summary>
    /// Lifetime of the mediator, handlers, processors, and open pipeline behaviors discovered or added here.
    /// </summary>
    public ServiceLifetime Lifetime { get; set; } = ServiceLifetime.Transient;

    /// <summary>
    /// Publisher used for notifications. Ignored when <see cref="INotificationPublisher"/> is already registered.
    /// </summary>
    public Type NotificationPublisherType { get; set; } = typeof(SequentialNotificationPublisher);

    internal IReadOnlyList<AssemblyRegistration> Assemblies => _assemblies;

    internal IReadOnlyList<Type> OpenBehaviors => _openBehaviors;

    internal IReadOnlyList<Type> OpenStreamBehaviors => _openStreamBehaviors;

    internal IReadOnlyList<Type> OpenPreProcessors => _openPreProcessors;

    internal IReadOnlyList<Type> OpenPostProcessors => _openPostProcessors;

    internal IReadOnlyList<Type> OpenExceptionHandlers => _openExceptionHandlers;

    /// <summary>Scans <paramref name="assembly"/> for handlers, processors, and closed pipeline behaviors.</summary>
    public LeapMediatorConfiguration RegisterServicesFromAssembly(Assembly assembly)
        => RegisterServicesFromAssembly(assembly, include: null);

    /// <summary>
    /// Scans <paramref name="assembly"/> and registers types for which <paramref name="include"/> returns <see langword="true"/>.
    /// </summary>
    public LeapMediatorConfiguration RegisterServicesFromAssembly(Assembly assembly, Func<Type, bool>? include)
    {
        EnsureMutable();
        ArgumentNullException.ThrowIfNull(assembly);

        var registration = new AssemblyRegistration(assembly, include);
        if (!_assemblies.Contains(registration))
            _assemblies.Add(registration);

        return this;
    }

    /// <summary>Scans each assembly for handlers, processors, and closed pipeline behaviors.</summary>
    public LeapMediatorConfiguration RegisterServicesFromAssemblies(params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(assemblies);

        foreach (var assembly in assemblies)
            RegisterServicesFromAssembly(assembly);

        return this;
    }

    /// <summary>Scans the assembly that contains <typeparamref name="T"/>.</summary>
    public LeapMediatorConfiguration RegisterServicesFromAssemblyContaining<T>()
        => RegisterServicesFromAssemblyContaining(typeof(T));

    /// <summary>Scans the assembly that contains <paramref name="type"/>.</summary>
    public LeapMediatorConfiguration RegisterServicesFromAssemblyContaining(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return RegisterServicesFromAssembly(type.Assembly);
    }

    /// <summary>
    /// Registers an open generic <see cref="IPipelineBehavior{TRequest, TResponse}"/>.
    /// The first behavior added is the outermost.
    /// </summary>
    public LeapMediatorConfiguration AddOpenBehavior(Type behaviorType)
    {
        EnsureMutable();
        OpenGeneric.Ensure(behaviorType, typeof(IPipelineBehavior<,>), nameof(behaviorType));
        AddUnique(_openBehaviors, behaviorType);
        return this;
    }

    /// <summary>
    /// Registers an open generic <see cref="IStreamPipelineBehavior{TRequest, TResponse}"/>.
    /// The first behavior added is the outermost.
    /// </summary>
    public LeapMediatorConfiguration AddOpenStreamBehavior(Type behaviorType)
    {
        EnsureMutable();
        OpenGeneric.Ensure(behaviorType, typeof(IStreamPipelineBehavior<,>), nameof(behaviorType));
        AddUnique(_openStreamBehaviors, behaviorType);
        return this;
    }

    /// <summary>Registers an open generic <see cref="IRequestPreProcessor{TRequest}"/> for every request.</summary>
    public LeapMediatorConfiguration AddOpenRequestPreProcessor(Type processorType)
    {
        EnsureMutable();
        OpenGeneric.Ensure(processorType, typeof(IRequestPreProcessor<>), nameof(processorType));
        AddUnique(_openPreProcessors, processorType);
        return this;
    }

    /// <summary>Registers an open generic <see cref="IRequestPostProcessor{TRequest, TResponse}"/> for every request.</summary>
    public LeapMediatorConfiguration AddOpenRequestPostProcessor(Type processorType)
    {
        EnsureMutable();
        OpenGeneric.Ensure(processorType, typeof(IRequestPostProcessor<,>), nameof(processorType));
        AddUnique(_openPostProcessors, processorType);
        return this;
    }

    /// <summary>Registers an open generic <see cref="IRequestExceptionHandler{TRequest, TResponse}"/> for every request.</summary>
    public LeapMediatorConfiguration AddOpenRequestExceptionHandler(Type handlerType)
    {
        EnsureMutable();
        OpenGeneric.Ensure(handlerType, typeof(IRequestExceptionHandler<,>), nameof(handlerType));
        AddUnique(_openExceptionHandlers, handlerType);
        return this;
    }

    /// <summary>Uses <typeparamref name="TPublisher"/> when no <see cref="INotificationPublisher"/> is already registered.</summary>
    public LeapMediatorConfiguration UseNotificationPublisher<TPublisher>()
        where TPublisher : class, INotificationPublisher
    {
        EnsureMutable();
        NotificationPublisherType = typeof(TPublisher);
        return this;
    }

    internal void Lock() => _locked = true;

    internal readonly record struct AssemblyRegistration(Assembly Assembly, Func<Type, bool>? Include);

    private void EnsureMutable()
    {
        if (_locked)
        {
            throw new InvalidOperationException(
                "Mediator configuration cannot be changed after AddLeapMediator has registered services.");
        }
    }

    private static void AddUnique(List<Type> types, Type type)
    {
        if (types.Contains(type))
            throw new ArgumentException($"{type} is already registered.", nameof(type));

        types.Add(type);
    }
}
